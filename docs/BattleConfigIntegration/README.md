# 战斗配置模块接入设计

## 1. 文档目的

本文记录战斗模块接入现有配置模块时的架构约定、实际调用链和待修正问题。

本文解决的是“配置如何进入战斗运行时”的问题，不负责定义具体的 Unity Inspector 操作，也不把配置表对象直接当作战斗状态使用。

当前阶段仍然可以使用 `TemporaryCharacterDefinitionFactory` 进行隔离测试。本设计完成后，再把临时工厂替换为正式的配置组装器。

## 2. 已确定的架构原则

### 2.1 依赖方向

```text
Unity / Addressables
        |
        v
Data.Config.ConfigManager
        |
        v
BattleConfigAssembler       <- 读取配置并转换为运行时定义
        |
        v
Applications.Battle.BattleSession
        |
        v
Business.Battle.CharacterBattleLogic
        |
        v
Business.Battle.BattleState
        |
        v
Presentation.BattlePresentation.CharacterView
```

约定如下：

- `Business.Battle` 不引用 `UnityEngine`、`Animator`、`ScriptableObject` 或 `ConfigManager`。
- `ConfigManager` 只负责配置表的注册、加载、缓存、重载和查询，不负责战斗规则。
- `BattleConfigAssembler` 是配置数据到战斗运行时定义的适配器，不参与战斗 Tick。
- `BattleSession` 持有本场战斗使用的运行时定义和 `BattleState`，负责驱动战斗逻辑。
- `BattleState` 保存运行时状态，不保存配置表资源，也不保存 `ScriptableObject` 引用。
- 表现层只读取 `BattleState`，不反向修改配置或战斗逻辑。

### 2.2 配置、定义、状态的区别

```text
原始配置表对象
    -> BattleConfigAssembler 深拷贝并校验
    -> CharacterDefinition / AttackDefinition
    -> BattleSession 本场战斗实例
    -> BattleState 实时状态
```

三者不能混用：

| 数据 | 所属 | 生命周期 | 是否可被战斗运行时修改 |
| --- | --- | --- | --- |
| 配置表记录 | `Data.Config` | 全局配置模块生命周期 | 不应修改 |
| `CharacterDefinition`、`AttackDefinition` | 战斗组装/会话 | 当前战斗生命周期 | 原则上只读 |
| `BattleState` | `Business.Battle` / `BattleSession` | 当前角色实例生命周期 | 由逻辑入口受控修改 |

战斗开始时必须把配置转换为新的运行时对象。不能把 `ConfigManager` 返回的对象直接塞进 `BattleSession`，否则热更、重载或外部误修改都可能影响正在进行的战斗。

## 3. 当前实际启动链路

### 3.1 全局初始化链路

```text
Launch 场景 GameRoot
    -> GameRoot.Start
    -> ProcedureManager.Init
    -> ProcedureManager.StartProcedure(Launch)
    -> ProcedureLaunch.OnEnter
    -> GameInitializer.BeginLaunch
    -> HotUpdateManager 完成或失败
    -> GameInitializer.ExecutePostInitSteps
    -> ConfigManager.Init
    -> ConfigManager.LoadManifestSync
    -> ConfigManager.ReloadIncremental
    -> GameInitializer.OnCompleted
```

因此，正式战斗入口不能假设“直接打开 BattleScene 就已经初始化了配置模块”。直接打开场景会绕过 `GameRoot` 和 `GameInitializer`，也就可能没有可用的 `ConfigManager`。

战斗调试应当从保留 `GameRoot` 的启动流程进入。可以让 `ProcedureLaunch` 在调试开关打开时直接请求 `ProcedureType.Battle`，这样仍然经过全局初始化，只是跳过主大厅。

### 3.2 当前流程切换链路

```text
ProcedureManager.ChangeState(Battle, BattleContext)
    -> SceneLoader.LoadSceneAsync("Battle", Single)
    -> 场景加载成功
    -> 退出旧 Procedure
    -> ProcedureBattle.OnEnter(BattleContext)
    -> 发布流程状态变更事件
```

`SceneLoader` 只负责场景加载和卸载，不应知道 `BattleSession`、角色配置或战斗规则。

`ProcedureBattle` 只负责战斗流程状态和本场战斗上下文，例如：

```text
BattleContext
    PlayerCharacterId
    OpponentCharacterId
    PlayerSpawnPosition
    OpponentSpawnPosition
    BattleMode
```

它不应把五段攻击写死，也不应直接承载 `CharacterDefinition`。

### 3.3 当前战斗场景链路

当前 `BattleSceneController` 的实际职责仍然包括：

```text
Awake
    -> 创建两个 BattleState
    -> 创建两个 CharacterBattleLogic
    -> 使用 TemporaryCharacterDefinitionFactory
    -> 创建 BattleSession

Start
    -> StartBattle
    -> 将 BattleState 绑定到 View、CursorView、Camera

FixedUpdate
    -> 读取两个 PlayerInputController
    -> BattleSession.Tick
```

这条链路可以用于临时测试，但它还没有正式接入 `ProcedureBattle`，也没有从 `ConfigManager` 查询角色配置。

正式接入后，`BattleSceneController` 不应在 `Awake` 无条件创建临时战斗。它应等待明确的战斗上下文和初始化握手，再完成场景对象的组合。

## 4. 三个模块的正式分工

### 4.1 `ProcedureBattle`

负责：

- 进入和退出 Battle 流程状态；
- 保存和校验 `BattleContext`；
- 决定本场战斗使用哪些角色 ID；
- 监听战斗结束并请求下一个宏观流程；
- 发出“本场战斗已进入、上下文可用”的通知。

不负责：

- 读取 Unity 场景对象；
- 播放 Animator；
- 推进角色 Tick；
- 编写攻击位移、连招窗口或伤害规则；
- 直接保存配置表对象。

### 4.2 `BattleConfigAssembler`

推荐位置：

```text
Assets/Scripts/Presentation/BattlePresentation/Composition/BattleConfigAssembler.cs
```

它处于组合层，是连接 `ConfigManager` 和 `Business.Battle` 的适配器。放在纯业务层会让业务层依赖配置模块，放在 `Data.Config` 又会让配置模块反过来知道战斗规则。

负责：

- 根据角色 ID 查询配置；
- 校验角色是否存在、攻击段数是否合法、攻击编号是否连续或可定位；
- 将原始配置复制为 `CharacterDefinition`；
- 将攻击窗口、位移关键点转换为 `AttackDefinition`；
- 在组装失败时返回明确错误，而不是静默创建临时配置。

不负责：

- 创建 `BattleState`；
- 推进攻击时间；
- 修改角色位置；
- 读取 Animator 当前帧；
- 决定流程跳转。

如果后续把配置组装从 Unity 场景组合中独立出来，也可以将它移动到：

```text
Assets/Scripts/Applications/Battle/Configuration/BattleConfigAssembler.cs
```

但当前项目已经把 `TemporaryCharacterDefinitionFactory` 放在表现组合层，先在同一组合层替换它，改动最小且不破坏现有依赖方向。

### 4.3 `BattleSceneController`

负责 Unity 场景组合：

- 接收或等待 `BattleContext`；
- 获取场景中的 View、输入和边界参数；
- 调用 `BattleConfigAssembler`；
- 创建 `BattleSession` 并绑定表现对象；
- 在 `FixedUpdate` 中驱动会话；
- 在销毁时结束会话。

它是场景组合根，但不是战斗规则的拥有者。它不能把五段攻击的具体时间和位移重新写一份。

## 5. 推荐的正式接入链路

```text
GameRoot
    -> GameInitializer 初始化 ConfigManager
    -> ProcedureManager 启动 Launch
    -> 调试入口或主大厅请求 Battle
    -> ProcedureManager 传入 BattleContext
    -> SceneLoader 加载 BattleScene
    -> ProcedureBattle 保存 BattleContext
    -> BattleSceneController 完成初始化握手
    -> BattleConfigAssembler 查询并复制角色配置
    -> 创建 BattleSession
    -> View 绑定 Session 暴露的只读状态
    -> FixedUpdate 驱动 Session.Tick
```

这里有一个必须明确的时序问题：当前 `ProcedureManager` 是“先加载场景，后调用 `ProcedureBattle.OnEnter`”。因此不能让 `BattleSceneController.Start` 假设 `ProcedureBattle` 已经准备好了上下文。

建议使用显式握手，满足以下条件：

1. `BattleSceneController` 不在 `Awake` 自动创建正式会话。
2. `ProcedureBattle` 进入后提供本场 `BattleContext`。
3. 场景控制器收到上下文后只初始化一次。
4. 在初始化完成前不执行 `FixedUpdate` 的战斗 Tick。
5. 初始化失败时输出错误并停用控制器，不回退到临时配置。

通知可以使用现有的 `EventBus`，也可以由 `ProcedureManager` 提供当前上下文的只读访问。无论采用哪一种，都要避免依赖 Unity `Start` 与流程回调的偶然执行顺序。

## 6. 配置模块现有约定

当前配置模块的正式约定如下：

### 6.1 配置类型

- 所有配置记录必须继承 `Data.CommonData.BaseConfig`；
- 每条记录必须拥有 `int Id`；
- 同一张配置表内 `Id` 必须唯一；
- 顶层 JSON 结构是配置记录数组；
- 配置字段需要与统一序列化规则兼容。

### 6.2 类型注册和清单

新增一张配置表需要同时完成：

```text
配置类继承 BaseConfig
    -> ConfigManager.RegisterConfigTypes 注册类型
    -> ConfigManifest.ConfigEntries 加入 ConfigId 与 AssetPath
    -> JSON 配置文件加入 Addressables
    -> AssetPath 与 Addressables Key 完全一致
```

当前 `ConfigManager` 约定配置类名必须和 `ConfigManifest.ConfigId` 一致，例如：

```text
BattleCharacterConfig
    <-> ConfigId: "BattleCharacterConfig"
```

目前 `_configTypeMap` 是显式注册的，但普通懒加载路径仍主要通过 `typeof(T).Name` 查找配置 ID。后续应统一使用显式注册映射，避免重命名类后悄悄找不到配置。

### 6.3 加载和查询

`ConfigManager` 当前支持：

- 初始化时加载清单；
- 首次查询时懒加载具体配置表；
- 批量预热配置表；
- 按 ID、ID 列表、全表或条件查询；
- 按清单版本执行增量重载；
- 卸载单表或全部配置表。

战斗正式进入时，组装器至少应检查：

```text
ConfigManager.IsInitialized == true
角色配置查询结果不为空
攻击列表不为空且每项数据完整
所有时间窗口在攻击总时长内
位移关键点时间单调递增
```

## 7. 配置结构建议

当前角色攻击已经是一个完整的角色规则集合，推荐先使用“角色表内嵌攻击数组”的结构：

```text
BattleCharacterConfig : BaseConfig
    Id
    AnimatorControllerKey
    Attacks[]
        AttackId
        AnimatorStateName
        Duration
        ComboWindow
        HitWindows[]
        MotionKeys[]
```

原因是：

- 一个角色的攻击定义需要作为一个整体读取；
- 角色选择时只需要查询一次角色配置；
- 不需要在组装器中额外处理角色表、攻击表和窗口表之间的外键连接；
- 角色有 3 段、5 段或 7 段攻击都可以由数组长度决定；
- `HitWindows[]` 可以表达 5A 的两个独立伤害窗口。

如果后续配置量很大、需要策划独立复用攻击，才考虑拆成 `CharacterConfig`、`AttackConfig`、`HitWindowConfig` 和 `MotionKeyConfig` 多张表。那时必须明确外键校验和加载顺序，不能为了“看起来通用”提前拆表。

运行时业务对象仍然使用现有的 `CharacterDefinition`、`AttackDefinition` 和 `MotionKey` 等纯业务类型。配置 DTO 不应直接替代这些类型，因为配置字段和运行时字段的职责不同。

## 8. 配置模块需要优先修正的问题

以下内容不是战斗模块绕过配置问题的理由，而是接入前应记录的配置模块改进项。

### 8.1 `CreateSnapshot` 目前不是深拷贝

当前实现相当于：

```csharp
return new List<T>(_allConfigList);
```

它只创建了新的列表，列表中的 `T` 对象仍然和全局缓存共享。若 `T` 内部包含数组、列表或嵌套对象，这些成员也仍然共享引用。

这与“只读快照”和现有测试中“修改快照不影响全局缓存”的语义不一致。

建议：

- 将快照实现改为真正的深拷贝；
- 可以复用项目已有的 `SerializeHelper.DeepClone`；
- 或为配置类型提供明确的 Clone 机制；
- 深拷贝失败时必须明确报错，不要返回一个看似成功的浅拷贝。

战斗组装器即使不等待该 API 修复，也必须自行创建新的 `CharacterDefinition`、`AttackDefinition` 和窗口/关键点对象，不能依赖浅拷贝快照获得隔离。

### 8.2 普通查询的“拷贝”注释不准确

`GetAllConfig`、`GetConfigList` 和 `GetConfigByFilter` 当前只复制列表，不复制配置记录。它们可以有两种明确的设计：

1. 查询返回内部只读数据，文档明确调用方不得修改对象；
2. 查询返回深拷贝，完全隔离调用方，但会增加分配和序列化开销。

推荐把普通查询定义为只读查询，把深拷贝语义集中在 `CreateConfigSnapshot`，并在类型层面逐步让配置记录不可变。至少应修正当前误导性的“外部修改不影响全局缓存”注释。

### 8.3 查询失败返回值不统一

部分接口在模块未初始化时返回空列表，在表创建失败时返回 `null`。调用方很容易漏掉 `null` 检查，导致战斗初始化阶段出现空引用。

建议统一为以下一种策略：

- 查询接口始终返回非空集合，另提供 `TryGet` 或错误结果表达失败；或
- 所有查询明确允许 `null`，并要求调用方统一处理。

战斗组装阶段更适合使用可区分“配置不存在”和“配置为空”的结果，而不是把错误当作空角色继续运行。

### 8.4 配置类型注册应真正参与普通查询

当前显式 `_configTypeMap` 主要用于增量重载和工具查询，而 `GetOrCreateTable<T>` 仍然直接用 `typeof(T).Name` 查清单。

建议让注册信息成为唯一来源，至少在创建表前校验：

```text
T 已注册
注册的 ConfigId 存在于 Manifest
Manifest 的 AssetPath 非空
```

这样可以让类型重命名、清单漏配和注册遗漏在初始化/组装阶段立即暴露。

### 8.5 配置数据的空记录校验不完整

`BuildCacheInternal` 访问 `config.Id` 前没有明确拒绝列表中的空记录。配置 JSON 中出现 `null` 项时，错误会以空引用形式出现，定位信息较差。

建议在构建缓存时报告：配置类型、数组下标和资源 Key，并拒绝空记录。

### 8.6 清单字段按实际能力分级

当前清单中的字段可以分为：

```text
当前必要：ConfigId、AssetPath
当前已参与版本判断：Version
未来能力：Md5、GenerateTime、TotalCount
```

`Md5` 只有在真正执行完整性校验时才有意义，`GenerateTime` 主要用于诊断，`TotalCount` 只有在加载时校验数量时才有意义。它们可以暂时保留以兼容现有清单，但不能把“字段存在”误认为“功能已经实现”。

### 8.7 同步加载的适用范围

`ConfigManager` 和 `ConfigTable` 使用 `WaitForCompletion`，在初始化阶段配置量较小时可以接受，但大量配置或远程资源会阻塞主线程。

当前不需要为了战斗接入立即重写整个配置模块。后续若配置量和远程热更需求增加，再增加异步初始化接口，并让 Procedure 状态等待初始化完成。

## 9. 普攻配置的业务约定

所有普通攻击仍遵守原战斗设计：

- 逻辑时间是最终裁决，Animator 只负责播放；
- 动画帧率为 25 FPS，1 帧等于 0.04 秒；
- 攻击期间普通移动不修改位置；
- 攻击位移覆盖普通移动；
- 位移使用相对当前攻击起点的局部绝对偏移；
- 每段攻击从当前实际位置重新开始；
- 局部 X 位移按攻击朝向转换为世界 X；
- 边界优先级高于攻击位移，最终位置必须钳制；
- 攻击方向在当前攻击开始后锁定；
- 连招输入可以记录下一段方向；
- 输入缓存最多提前约 0.12 秒，一次只缓存一个攻击请求，且只对当前攻击有效；
- 攻击结束后根据结束时的移动意图恢复 Idle 或 Run；
- 攻击轨迹负责自身的 Y 轴回到地面，当前阶段不叠加重力；
- 未来受击、击飞等机制再引入独立的重力和空中运动逻辑。

最终确认的五段攻击时间如下：

| 段数 | 总帧数 | 总时长 | 伤害窗口 | 连招窗口 |
| --- | ---: | ---: | --- | --- |
| 1A | 9 | 0.36 秒 | 4~5 帧 | 6~9 帧 |
| 2A | 31 | 1.24 秒 | 5~8 帧、13~15 帧 | 16~18 帧 |
| 3A | 31 | 1.24 秒 | 8~11 帧 | 12~20 帧 |
| 4A | 30 | 1.20 秒 | 4~8 帧 | 9~11 帧 |
| 5A | 68 | 2.72 秒 | 3~9 帧、10~26 帧 | 无下一段 |

5A 的两个伤害窗口代表两次独立攻击。未来每个窗口只能造成一次伤害；命中判定属于逻辑层，不使用 Animator Event 作为唯一依据。

## 10. 逐步实现顺序

建议按以下顺序接入，避免配置、流程和表现同时变动：

1. 先修正或明确配置查询和快照语义；
2. 定义 `BattleCharacterConfig` 及其嵌套攻击 DTO；
3. 注册配置类型，更新 Manifest、JSON 和 Addressables；
4. 为配置表添加重复 ID、空记录、窗口越界和关键点顺序校验；
5. 实现 `BattleConfigAssembler`，只做查询、校验和纯业务对象复制；
6. 定义 `BattleContext`，由 `ProcedureBattle` 保存角色 ID 和出生信息；
7. 让 Battle 场景通过显式握手等待上下文；
8. 用正式组装器替换 `TemporaryCharacterDefinitionFactory`；
9. 保持 `BattleSession` 只持有本场运行时定义和状态；
10. 配置接入稳定后，再实现纯业务的攻击窗口命中判定；
11. 最后再接入受击、击飞、特效和网络输入。

## 11. 当前阶段结论

现在不应直接把五段攻击配置继续堆进 `BattleSceneController`，也不应让 `BattleSession` 直接引用 `ConfigManager`。

正确的职责链是：

```text
ProcedureBattle 决定本场使用哪个角色
    -> BattleConfigAssembler 读取并复制配置
    -> BattleSession 持有本场运行时定义
    -> CharacterBattleLogic 执行通用战斗规则
    -> BattleState 保存运行时结果
    -> 表现层读取状态并播放对应动画
```

配置模块可以继续由 `GameRoot`/`GameInitializer` 初始化，Battle 场景不需要也不应该重复初始化它。正式调试入口应保留全局启动链路，只通过 Procedure 直接进入 Battle，避免每次测试都绕过配置模块。
