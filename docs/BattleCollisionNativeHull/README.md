# Battle Collision NativeHull

## 1. 文档状态

本文档记录将 `SAT-forsel` 接入本项目服务器战斗模拟的确定方案。

当前只完成设计和链路验证，尚未修改本项目战斗代码。

核心决定：

- Unity Mesh 只作为碰撞形状的制作和数据来源。
- Mesh 在初始化阶段转换为 `NativeHull` 并缓存。
- `NativeHull` 保存局部形状，不负责保存角色当前世界位置。
- 每个服务器 Tick 根据服务器已有的逻辑状态计算碰撞形状的世界位置和旋转。
- SAT 每次检测接收缓存的 `NativeHull` 和当前 `RigidTransform`。
- 客户端只提交输入意图，不逐帧上传碰撞 Mesh 或碰撞形状位姿。
- 命中结果仍接入现有的 `BattleHitEvent` 和受击逻辑。

## 2. 服务器权威链路

当前服务器入口和 Tick 链路为：

```text
BattleFusionServerSimulation.FixedUpdateNetwork
    -> BattleSession.Tick
    -> CharacterBattleLogic.Tick
    -> CharacterBattleHfsm
    -> 攻击状态和逻辑时间推进
    -> BattleHitDetectionLogic
    -> BattleHitEvent
    -> 受击、伤害、硬直和击飞逻辑
```

相关文件：

- `Assets/Scripts/Server/Battle/BattleServerBootstrap.cs`
- `Assets/Scripts/Server/Battle/BattleFusionServerSimulation.cs`
- `Assets/Scripts/Applications/Battle/BattleSession.cs`
- `Assets/Scripts/Business/Battle/BattleHitDetectionLogic.cs`
- `Assets/Scripts/Business/Battle/CharacterBattleHfsm.AttackStates.cs`
- `Assets/Scripts/Business/Battle/CharacterDefinition.cs`

当前命中检测使用配置中的局部偏移和半尺寸生成世界 AABB。接入后，服务器仍按照相同的逻辑 Tick 推进状态，只替换“生成 AABB 并调用 `Overlaps`”这一步。

## 3. SAT-forsel 的实际工作方式

### 3.1 Mesh 只用于构建 Hull

`HullFactory.CreateFromMesh(Mesh mesh)` 读取 Mesh 的顶点和三角形，生成包含顶点、面、平面和半边数据的 `NativeHull`。

`HullTester` 会缓存每个测试对象的 `NativeHull`。对象只是移动或旋转时，不会重新读取 Mesh，也不会重新构建 Hull。

```text
Mesh
    -> HullFactory.CreateFromMesh
    -> NativeHull
    -> 缓存
```

### 3.2 位置和旋转由 RigidTransform 提供

`HullTester` 每次检测都会读取对象当前的：

```text
Transform.position
Transform.rotation
```

并构造：

```text
RigidTransform(rotation, position)
```

然后把它和缓存的 `NativeHull` 一起传给 SAT。SAT 内部根据两个 `RigidTransform` 计算相对变换，再检测两个 Hull 是否相交。

因此，SAT-forsel 的数据关系是：

```text
NativeHull       = 不随物体移动的局部形状
RigidTransform   = 当前检测时的世界位置和旋转
```

### 3.3 Scale 的处理约束

当前 SAT-forsel 的 `RigidTransform` 只传递位置和旋转，不传递 Scale。

因此碰撞 Mesh 的最终尺寸必须写入 Mesh 顶点。例如，尺寸为 `1 x 1 x 2` 的长方体应当让 Mesh 本身就是这个尺寸，并在运行时保持：

```text
localScale = (1, 1, 1)
```

不能依赖 GameObject 的 Scale 自动进入 `NativeHull`。

## 4. 碰撞 Mesh 的制作方式

### 4.1 使用 Unity 内部资源

不需要角色视觉模型，也不需要外部建模软件。碰撞形状可以在 Unity 中使用：

- Unity 自带 Cube 等基础 Mesh；
- ProBuilder 创建和编辑的简单多面体；
- 独立的碰撞 Mesh 资源。

例如制作 `1 x 1 x 2` 长方体：

1. 创建 Unity Cube。
2. 设置 Scale 为 `(1, 1, 2)`。
3. 使用 ProBuilderize 转换为 ProBuilder 对象。
4. 使用 ProBuilder 的 `Freeze Transform`，把变换应用到 Mesh 顶点。
5. 确认 Transform 恢复为单位变换，但外观尺寸仍为 `1 x 1 x 2`。
6. 保存为碰撞资源。

`Freeze Transform` 会同时清除位置和旋转，因此制作碰撞资源时应先将对象放在原点并使用单位旋转。

### 4.2 MeshRenderer 不是数据来源

SAT-forsel 的读取顺序是：

1. 如果存在 `MeshCollider`，读取 `MeshCollider.sharedMesh`。
2. 否则读取 `MeshFilter.sharedMesh`。

`MeshRenderer` 只负责显示，不是 Hull 数据来源。碰撞资源可以禁用 `MeshRenderer`，但必须保留 `MeshFilter` 或其他实际提供 Mesh 的资源引用。

为了避免 `MeshCollider.sharedMesh` 和 `MeshFilter.sharedMesh` 不一致，碰撞资源默认不需要添加 MeshCollider。

### 4.3 碰撞形状的设计规则

碰撞 Mesh 不需要贴合序列帧图片的每个像素。应优先使用稳定、易维护的简单凸形状：

- 头部：一个简单凸多面体；
- 身体：一个长方体或简单凸体；
- 四肢：细长凸体；
- 攻击范围：一个或多个凸 Hull。

非凸形状拆分为多个凸 Hull。多个 Hull 可以组成一个逻辑 `ShapeGroup`，服务器对组内 Hull 分别检测，并由现有命中去重逻辑决定最终生成几个命中事件。

每个碰撞 Mesh 必须统一：

- 局部原点含义；
- X、Y、Z 的方向含义；
- 角色根节点与 Mesh 原点的关系；
- Mesh 单位与战斗逻辑单位的换算关系；
- 三角形绕序、法线和封闭拓扑。

## 5. 资源和 ShapeId

碰撞 Mesh 不放入角色视觉序列帧，也不需要因为客户端 Battle 场景运行而临时创建。

推荐制作独立的碰撞 Mesh 或碰撞 Prefab，并为每个资源分配稳定的 `ShapeId`：

```text
character_a_hurt_body
character_a_hurt_head
character_a_attack_1
character_a_attack_2
```

JSON 和战斗配置只保存逻辑标识，不直接保存 Unity `Mesh`、`Prefab` 或 `GameObject` 引用：

```text
ShapeId -> 碰撞资源 -> Mesh -> NativeHull
```

服务器构建必须包含这些碰撞资源。资源可以通过服务器场景、Prefab 或 Addressables 依赖进入服务器构建；服务器运行时只需要通过稳定的 `ShapeId` 找到资源并构建 Hull，不需要渲染或实例化碰撞对象。

## 6. NativeHull 生命周期

推荐的资源生命周期：

```text
BattleServer 初始化
    -> 根据本场角色收集 ShapeId
    -> 加载碰撞 Mesh
    -> 每个 Mesh 构建一次 NativeHull
    -> 注册到 CollisionRegistry
    -> 创建 BattleSession
    -> 开始网络 Tick
```

`CollisionRegistry` 负责：

```text
ShapeId -> NativeHull
```

同一个 `ShapeId` 被多次使用时复用同一个 Hull。攻击动作和角色移动不会触发 Hull 重建，只会改变检测时使用的 `RigidTransform`。

对局结束或服务器关闭时，由注册表统一释放所有 `NativeHull`。Hull 的所有权应集中管理，避免同一份 Native 内存被多个调用方重复释放。

不在战斗 Tick 中从 Mesh 构建 Hull。Hull 构建包含顶点读取、拓扑处理和 Native 内存分配，应在服务器初始化或对局初始化阶段完成。

## 7. 服务器如何计算碰撞形状位姿

服务器不需要知道客户端当前序列帧画面中的 Mesh 位置。服务器根据自己的逻辑状态计算碰撞形状的位姿。

### 7.1 角色根位姿

服务器维护或计算角色的逻辑根位姿：

```text
RootPosition
RootRotation 或 FacingDirection
```

### 7.2 碰撞形状局部位姿

每个攻击或受击形状保存相对于角色根节点的逻辑数据：

```text
ShapeId
LocalPosition
LocalRotation
```

攻击形状还需要保存激活的逻辑 Tick 范围或时间窗口。

### 7.3 局部位姿转换为世界位姿

服务器每个 Tick 根据角色根位姿和形状局部位姿计算：

```text
WorldPosition = RootPosition + RootRotation * LocalPosition
WorldRotation = RootRotation * LocalRotation
```

然后把以下数据传给 SAT：

```text
NativeHull
WorldPosition
WorldRotation
```

不会传输 Mesh，也不会在每个 Tick 重建 Hull。

## 8. 攻击和受击形状的逻辑选择

### 8.1 攻击形状

服务器根据以下已有或可由服务器推进的逻辑状态选择攻击形状：

- `AttackIndex`；
- `AttackInstanceId`；
- `ActionElapsedTime`；
- `FacingDirection`；
- 当前伤害窗口或逻辑 Tick。

攻击配置应表达：

```text
攻击动作
    -> 逻辑时间窗口
    -> ShapeId
    -> LocalPosition
    -> LocalRotation
```

如果攻击过程中形状位置或旋转会变化，则为不同逻辑时间提供不同的局部位姿；如果几何形状本身变化，则切换到另一个 `ShapeId`。

### 8.2 受击形状

受击形状根据服务器当前的角色状态选择：

```text
角色状态 / 受击阶段
    -> HurtProfileId
    -> 一个或多个 ShapeId
    -> 局部位姿
```

例如可以分别定义站立、蹲下、空中、倒地和不同受击状态的受击形状。序列帧动画只负责表现，服务器使用状态和逻辑 Tick 决定当前形状。

### 8.3 朝向

运行时不依赖负 Scale 镜像 Hull。

对左右方向完全对称的形状，可以通过角色朝向和局部偏移计算得到对应位姿。对左右方向不对称的形状，制作左右两套 `ShapeId`，由服务器根据 `FacingDirection` 选择，避免将反射变换错误地当成普通旋转。

## 9. 完整运行时链路

```text
客户端提交 attackPressed 等输入意图
    -> BattleServer 接收输入
    -> BattleSession 推进角色逻辑状态
    -> 根据攻击状态和逻辑 Tick 选择攻击 ShapeId
    -> CollisionRegistry 找到攻击 NativeHull
    -> 根据角色根位姿和局部位姿计算攻击 RigidTransform
    -> 根据目标状态选择受击 ShapeId
    -> CollisionRegistry 找到受击 NativeHull
    -> 根据目标根位姿和局部位姿计算受击 RigidTransform
    -> 可选的粗筛
    -> SAT 精确检测
    -> 得到命中或未命中
    -> 生成现有 BattleHitEvent
    -> 执行受击、伤害、硬直和击飞逻辑
```

以角色 A 使用平A1为例：

1. 客户端只发送攻击意图，不发送 Mesh 或碰撞位姿。
2. 服务器推进角色 A 的攻击状态。
3. 当前逻辑 Tick 进入平A1的伤害窗口。
4. 服务器根据窗口取得 `ShapeId`、局部位置和局部旋转。
5. 服务器从 `CollisionRegistry` 取得缓存的攻击 `NativeHull`。
6. 服务器计算攻击 Hull 的世界 `RigidTransform`。
7. 服务器根据目标当前状态取得受击 Hull 和世界 `RigidTransform`。
8. SAT 返回碰撞结果。
9. 命中结果进入现有 `BattleHitEvent` 流程。

## 10. 代码边界

`BattleSession` 和业务战斗逻辑继续保持与 Unity 场景对象解耦。

```text
BattleServerBootstrap / 服务器资源层
    -> 加载碰撞资源
    -> 构建和释放 NativeHull

CollisionRegistry / CollisionWorld
    -> ShapeId -> NativeHull
    -> 管理碰撞资源生命周期

BattleSession / BattleHitDetectionLogic
    -> 根据逻辑状态选择 ShapeId
    -> 计算世界 RigidTransform
    -> 执行碰撞检测
    -> 生成 BattleHitEvent
```

可以使用服务器侧 MonoBehaviour 完成资源初始化，但 SAT 碰撞计算不需要挂载在角色 Prefab 上，也不依赖客户端 Battle 场景中的表现对象。

## 11. 推荐实施顺序

1. 在 Unity 中制作一个碰撞 Mesh，并验证其顶点尺寸和局部原点。
2. 让服务器资源层加载该 Mesh 并构建一个 `NativeHull`。
3. 使用两个服务器逻辑位姿调用 SAT，验证只改变 `RigidTransform` 时 Hull 能正确移动和旋转。
4. 建立 `ShapeId -> NativeHull` 注册表。
5. 将一个受击形状接入服务器角色状态。
6. 将一个平A攻击形状接入攻击时间窗口。
7. 用服务器角色根位姿和局部位姿生成攻击、受击 `RigidTransform`。
8. 将 SAT 的布尔结果接入现有 `BattleHitDetectionLogic` 和 `BattleHitEvent`。
9. 再扩展多种受击状态、复合 Hull 和多个攻击动作。

第一阶段只需要验证：一个角色、一个身体受击 Hull 和一个平A攻击 Hull。验证通过后再扩展资源数量和形状复杂度。
