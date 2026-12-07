# 玩家资产、背包与角色模块设计

## 1. 文档目的

本文记录玩家资产、背包、角色、抽卡和后续选角之间的统一设计，以及推荐的实现顺序。

当前项目还没有实现玩家资产系统。本文中的数据表、协议和类名是设计约定，不代表已经存在于代码中。

服务端项目位置：

```text
D:\game explore\server\GameServer
```

客户端项目位置：

```text
D:\game explore\Tnaruto
```

## 2. 核心结论

玩家的金币、碎片和已解锁角色属于同一个“玩家资产”领域，不应该分别维护三套互不关联的状态。

表现层仍然可以拆成多个全屏页面：

```text
PlayerAssetStore
├── Gold
├── Inventory
├── OwnedCharacters

BagUI
CharacterUI
GachaUI
FriendUI
```

背包和角色是不同的 UI 入口，但它们读取同一个玩家资产模型。合成角色时，服务端需要在一个事务中同时扣除碎片并解锁角色。

服务端始终是金币、碎片、角色拥有状态和抽卡结果的最终权威。客户端只保存当前会话的运行时副本，并负责展示。

## 3. 当前代码状态

### 3.1 客户端已有能力

- `ConfigManager` 和 `ConfigTable<T>` 支持配置表注册、加载、按 ID 查询和缓存。
- `BaseConfig.Id` 已经规定了配置表记录使用整数 ID。
- `BattleCharacterConfig` 已经使用角色 ID 组装战斗配置。
- `UIManager` 已经支持全屏 UI 栈、弹窗栈和统一返回。
- `NetworkManager` 已经把网络线程收到的数据放入队列，再由 Unity 主线程 `Update()` 分发。
- `MainHallUI` 已经有好友、角色、背包和抽卡按钮，但目前这些按钮仍然只显示开发中提示。

相关位置：

```text
Assets/Scripts/data/CommonData/BaseConfig.cs
Assets/Scripts/data/Config/ConfigTable.cs
Assets/Scripts/Presentation/UI/Core/UIManager.cs
Assets/Scripts/Presentation/UI/Panels/MainHallUI.cs
Assets/Scripts/Infrastructure/Network/NetworkManager.cs
```

### 3.2 客户端尚未具备的能力

- 登录成功后请求玩家资产。
- 当前登录玩家的运行时资产模型。
- 金币、背包物品和角色拥有状态的数据协议。
- 背包和角色配置表。
- 合成角色请求及结果处理。
- 资产版本号和请求幂等处理。

当前 `GameInitializer` 会调用 `SaveManager.Initialize("")`，使用 `default` 初始化本地存档。`SaveManager` 当前适合设置和本地演示数据，不应作为正式玩家资产的权威来源。

### 3.3 服务端已有能力

- SQLite 用户表。
- 登录成功后把账号写入 `ClientSession.CurrentAccount`。
- `MessageDispatcher` 根据消息 ID 分发请求。
- 当前匹配服务从 `ClientSession.CurrentAccount` 获取玩家账号。

相关位置：

```text
ConsoleApp1/Program.cs
ConsoleApp1/Data/SqliteUserRepository.cs
ConsoleApp1/Network/ClientSession.cs
ConsoleApp1/Network/MessageDispatcher.cs
```

服务端当前只有用户认证和匹配相关数据，没有玩家资产表。

## 4. 数据边界

玩家资产系统必须区分静态配置和玩家动态数据。

### 4.1 静态配置

静态配置描述游戏中有哪些物品和角色，通常随客户端资源或服务端版本发布。

推荐至少有以下配置：

```text
ItemConfig
- itemId
- itemType
- name
- description
- iconAddress
- displayOrder
- enabled

CharacterCollectionConfig
- characterId
- shardItemId
- synthesizeRequired
- displayOrder
- enabled
```

`CharacterCollectionConfig` 描述收集和合成规则，`BattleCharacterConfig` 描述战斗属性、攻击和动画。两者通过 `characterId` 关联，不把背包字段直接塞入战斗配置。

客户端静态配置可以提供：

- 碎片名称和描述。
- 图标地址。
- 角色头像和展示资源。
- 合成需要的碎片数量。
- 显示顺序和分类。

服务器也必须拥有对应的规则配置，至少能够校验：

- `itemId` 是否存在。
- `characterId` 是否存在。
- 碎片是否属于该角色。
- 合成需要多少碎片。
- 物品和角色当前是否启用。

服务器不能只依赖客户端提交的配置或消耗数量。

### 4.2 玩家动态数据

推荐的数据库关系如下：

```text
users
- id
- username
- password_hash

player_assets
- player_id
- gold
- asset_revision

player_inventory
- player_id
- item_id
- quantity

player_characters
- player_id
- character_id
- unlocked_at
```

建议使用 `users.id` 作为 `player_id`。账号名当前可以作为原型阶段的身份键，但正式数据关系应该使用稳定的自增用户 ID。

玩家没有拥有的碎片不需要保存为一条 `quantity = 0` 的记录。没有对应记录即表示数量为零：

```text
ItemConfig 中存在 itemId 2001001
player_inventory 中没有 playerId=7, itemId=2001001
=> 玩家数量为 0
```

未解锁角色也不需要保存一条“未解锁”记录。角色配置存在但 `player_characters` 中没有对应关系，即表示角色存在但玩家未解锁。

因此：

> 服务端需要完整的静态物品和角色目录，但不需要为每个玩家保存所有未拥有物品。

## 5. 客户端运行时存储

### 5.1 PlayerAssetStore

登录后，客户端将服务器返回的数据放入一个当前会话专用的内存模型，例如：

```text
PlayerAssetStore
- PlayerId
- Gold
- Inventory: Dictionary<int, int>
- OwnedCharacters: HashSet<int>
- AssetRevision
```

这个对象应该由玩家会话或应用层持有，不应该由 `BagUI` 或 `CharacterUI` 持有。UI 关闭后，资产仍然存在；退出登录时，资产模型必须清空。

### 5.2 不使用 SaveManager 作为权威资产

当前 `SaveManager` 是本地 JSON 存档，且启动时加载 `default` 账号。它不能保证多端一致，也不能防止客户端修改，因此不能用来保存正式金币、碎片或角色状态。

如果未来需要本地缓存，可以缓存最近一次 `PlayerSnapshot`，但它只能用于加快界面初始显示，不能直接作为合成、抽卡或匹配选角的依据。登录成功和重新连接后必须以服务器数据覆盖缓存。

### 5.3 异步边界

玩家资产加载包含三个不同过程：

```text
网络请求：异步
反序列化并写入 PlayerAssetStore：通常在主线程同步完成
Addressables 加载图标或 UI prefab：异步
```

当前 `NetworkManager` 已经保证网络接收数据由主线程 `Update()` 分发，因此收到资产响应后可以安全地更新运行时模型和 UI。

如果资产数量非常大，再考虑后台线程解析；第一版不需要为普通金币、碎片和角色列表引入复杂的线程模型。

## 6. 登录到主菜单流程

当前启动加载页主要负责热更、配置和网络初始化，登录成功后还没有资产加载阶段。推荐改成以下流程：

```text
启动客户端
    -> 加载热更、配置、网络模块
    -> 显示登录界面

提交登录
    -> GameServer 验证账号
    -> GameServer 将 playerId 绑定到当前 ClientSession
    -> 客户端收到登录成功

加载玩家资产
    -> 客户端发送 GetPlayerSnapshotRequest
    -> 服务端从当前会话确定 playerId
    -> 服务端读取金币、背包、已解锁角色和当前选角
    -> 返回 PlayerSnapshot
    -> 客户端写入 PlayerAssetStore
    -> 资产加载完成后进入 MainHall
```

资产加载可以显示在加载页面或一个加载遮罩中，但不能在 `PlayerSnapshot` 未完成时允许进入主大厅并操作资产功能。

第一版也可以把 `PlayerSnapshot` 直接包含在登录成功响应中，减少一次请求。长期更推荐独立的快照请求，因为重连、切换账号和主动刷新都可以复用同一个接口。

## 7. 背包 UI 设计

### 7.1 页面层级

```text
MainHallUI
    -> BagUI 全屏页面
        -> ItemDetailUI 弹窗
```

背包、角色、好友和抽卡都可以是全屏 UI。匹配等待仍然适合保留为轻量弹窗。

`UIManager` 已经支持全屏 UI 压栈，因此返回行为为：

```text
先关闭 ItemDetailUI
再关闭 BagUI
最后回到 MainHallUI
```

页面自身应优先调用 `UIManager.GoBack()`，不要直接操作主流程状态。

### 7.2 生成背包数据列表

背包 UI 不应该直接遍历服务器响应，也不应该把服务器响应顺序当成显示顺序。应先生成独立的视图数据列表：

```text
PlayerAssetStore.Inventory
    + ItemConfig
    -> List<ItemViewData>
    -> 过滤
    -> 稳定排序
    -> 交给虚拟列表
```

建议第一版背包只显示数量大于零的物品。角色页面可以显示所有角色，并显示未解锁角色的碎片进度。

显示顺序应由客户端配置确定，例如：

```text
分类顺序
    -> displayOrder
    -> itemId 作为最终稳定排序条件
```

服务器返回顺序、对象池分配顺序和图片加载完成顺序都不能影响列表顺序。

### 7.3 通用格子和对象池

所有碎片使用同一个通用格子 prefab：

```text
ItemSlotUI.prefab
- Icon
- NameText
- QuantityText
- SelectedState
```

不同碎片只替换图标、名称和数量，不为每种碎片制作独立 prefab。

如果当前可视区域能够显示 12 个格子，可以预留约 12 个可视格子和 4 到 8 个缓冲格子。滑动时：

```text
根据 ScrollRect 位置计算起始索引
    -> 找到新的可视数据范围
    -> 回收离开范围的 ItemSlotUI
    -> 重新绑定新的 ItemViewData
    -> 更新格子位置
```

回收的是 UI GameObject，不是玩家数据。数据列表始终保留在内存中。

这属于“UI 对象池加列表虚拟化”，可以减少 GameObject 创建、销毁和 Canvas 重建。当物品数量很少时可以先用普通列表，但 `ItemSlotUI` 的结构仍然应该按可复用方式设计。

图标使用 Addressables 异步加载时，需要确认异步结果仍然对应当前绑定的 `itemId`，避免旧图标加载完成后覆盖新格子内容。

## 8. 碎片详情和合成

### 8.1 详情弹窗

只需要一个通用的 `ItemDetailUI`，打开时传入 `itemId`：

```text
ItemDetailUI
- itemId
- icon
- name
- description
- currentQuantity
- targetCharacter
- synthesizeRequired
- SynthesizeButton
- CloseButton
```

静态文字、图标和合成规则从配置读取，当前数量从 `PlayerAssetStore` 读取。

详情页应该保存 `itemId`，不应该长期持有某个格子对象或配置对象引用。这样背包刷新后详情仍然可以重新读取正确状态。

### 8.2 合成请求

客户端提交的是玩家意图，不提交客户端计算出的消耗结果：

```text
SynthesizeCharacterRequest
- requestId
- characterId
- clientAssetRevision
```

服务器从当前连接获取 playerId，然后执行：

```text
检查角色配置是否存在
    -> 检查角色是否已经解锁
    -> 查找对应碎片 itemId
    -> 检查碎片数量是否足够
    -> 扣除碎片
    -> 添加已解锁角色
    -> assetRevision 加一
    -> 提交数据库事务
```

扣除碎片和解锁角色必须在同一个事务中完成，不能出现碎片扣了但角色没有解锁，或角色解锁但碎片没有扣除的中间状态。

### 8.3 合成响应和本地更新

不能只返回 `success = true` 后让客户端自行扣数量。客户端可能重复发送、使用过期数据，或者在服务器已经成功但响应丢失后重试。

推荐响应至少包含：

```text
SynthesizeCharacterResponse
- requestId
- success
- errorCode
- characterId
- consumedItemId
- remainingQuantity
- unlockedCharacterId
- newAssetRevision
```

第一版也可以在成功响应中直接返回完整 `PlayerSnapshot`，实现更简单；后续再改为增量响应。

收到成功响应后，客户端才更新本地资产：

```text
PlayerAssetStore.Inventory[itemId] = remainingQuantity
PlayerAssetStore.OwnedCharacters.Add(characterId)
PlayerAssetStore.AssetRevision = newAssetRevision
```

然后通知背包和角色页面刷新。

因此不需要额外再发一次“同步背包”请求，但合成响应必须携带服务器确认后的权威变化。

合成按钮在请求期间必须禁用。服务端应通过 `requestId` 实现幂等：同一个请求重复到达时，返回第一次处理结果，不能再次扣除碎片。

## 9. 错误和边界状态

第一版至少需要处理：

- 玩家资产加载中。
- 玩家资产加载失败和重试。
- 背包为空。
- 配置找不到对应 itemId。
- 碎片数量不足。
- 角色已经解锁。
- 合成请求处理中。
- 合成请求超时或连接断开。
- 合成成功但客户端没有及时收到响应。
- 登录失效或服务器返回未授权。
- 退出登录后旧资产残留。

合成失败时不能修改本地资产，只显示错误并恢复按钮。响应丢失后可以使用相同 `requestId` 重试，或重新拉取 `PlayerSnapshot`。

如果未来抽卡、奖励或其他设备会同时修改资产，需要增加服务器主动推送的 `AssetChanged` 消息；第一版只有当前连接修改资产时，可以先依赖操作响应和重连快照。

## 10. 与角色和匹配的关系

角色页面不是单纯的展示页，它至少负责：

- 显示全部角色。
- 区分已解锁和未解锁。
- 显示碎片进度。
- 显示角色详情。
- 为匹配或战斗选择一个已解锁角色。

角色的战斗配置仍由 `BattleCharacterConfig` 和战斗组装器负责。收集配置和战斗配置通过 characterId 关联，不能让客户端通过修改收集数据改变战斗属性。

未来匹配流程：

```text
点击开始匹配
    -> 服务器匹配成功
    -> 进入角色选择阶段
    -> 客户端显示已解锁角色
    -> 玩家提交 characterId
    -> 服务端校验角色属于当前 playerId
    -> 创建 BattleMatchSetup
    -> BattleServer 根据 characterId 加载权威战斗配置
    -> 进入战斗
```

当前项目的 `BattleContext` 已经有 `PlayerCharacterId`，但现阶段仍按单角色和角色 ID `1` 工作。真正选角接入时，服务器必须重新校验角色拥有状态。

## 11. 完整用户流程

```text
启动客户端
    -> 加载热更、配置和网络
    -> 显示登录界面

玩家登录
    -> 服务端验证账号
    -> 服务端将 playerId 绑定到 ClientSession
    -> 客户端请求 PlayerSnapshot

加载玩家资产
    -> 显示加载状态
    -> 接收金币、背包和角色数据
    -> 写入 PlayerAssetStore
    -> 进入主菜单

点击背包
    -> 打开 BagUI 全屏页面
    -> 合并资产数据和 ItemConfig
    -> 过滤并稳定排序
    -> 创建可见格子和缓冲格子

滑动背包
    -> 根据位置计算可视索引
    -> 复用 ItemSlotUI
    -> 重新绑定新的 ItemViewData

点击碎片
    -> 打开 ItemDetailUI
    -> 填充图标、文本、数量和合成条件

点击合成
    -> 禁用按钮
    -> 发送 characterId、requestId 和版本号
    -> 服务端校验并执行事务
    -> 返回成功或失败
    -> 成功时应用服务器返回的增量
    -> 刷新背包和角色状态

关闭详情
    -> 回到背包

返回背包
    -> 关闭 BagUI
    -> 回到 MainHallUI

退出登录
    -> 清空 PlayerAssetStore
    -> 清空全屏 UI 和弹窗栈
    -> 断开或重置连接
    -> 回到登录页面
```

## 12. 推荐实现顺序

### 阶段 1：确定领域数据和配置

1. 确定 `playerId`、`itemId`、`characterId` 的 ID 规则。
2. 增加 `ItemConfig` 和 `CharacterCollectionConfig`。
3. 为配置增加图标地址、名称、描述、显示顺序和合成规则。
4. 注册配置类型，创建 JSON，加入 Addressables 和 `ConfigManifest`。
5. 为配置增加重复 ID、缺少碎片关联、非法合成数量等校验。

验收结果：客户端能根据 itemId 和 characterId 查询完整静态配置，但还没有玩家数据。

### 阶段 2：实现服务端玩家资产持久化

1. 在 `GameServer` 的 SQLite 中增加 `player_assets`、`player_inventory` 和 `player_characters` 表。
2. 增加用户资产仓储接口，不让 `Program` 直接拼 SQL。
3. 为新用户创建默认金币和默认角色数据。
4. 约束 `player_id + item_id` 和 `player_id + character_id` 唯一。
5. 为数量增加非负校验，并为合成准备事务操作。
6. 将当前会话身份逐步从账号名扩展为 `playerId`。

验收结果：服务器重启后玩家金币、碎片和角色仍然存在，且不同账号数据隔离。

### 阶段 3：实现资产协议和登录加载闭环

1. 分配玩家资产相关消息 ID。
2. 增加 `GetPlayerSnapshotRequest/Response`。
3. 登录成功后绑定 `playerId`，再请求玩家快照。
4. 在客户端增加 `PlayerAssetStore`。
5. 在登录加载状态中等待快照完成后再进入主大厅。
6. 增加加载失败、重试、未授权和断线处理。

验收结果：登录不同账号，客户端能看到各自不同的金币、碎片和角色；退出并重新登录后不会串数据。

### 阶段 4：先实现非虚拟化背包闭环

1. 增加 `BagUI` 全屏 prefab 和对应脚本。
2. 将主大厅背包按钮改为 `OpenFullScreenUI<BagUI>()`。
3. 用普通列表先验证配置和资产合并逻辑。
4. 增加 `ItemSlotUI` 和通用 `ItemDetailUI`。
5. 实现点击格子、查看详情和关闭弹窗。
6. 增加空状态、加载状态和配置缺失提示。

先完成普通列表是为了验证数据流和 UI 交互，避免对象池问题与协议问题同时排查。

验收结果：可以登录、打开背包、显示碎片、查看详情并正确返回主菜单。

### 阶段 5：加入列表虚拟化和图标加载

1. 固定格子尺寸和网格布局。
2. 根据总数据量计算 ScrollRect 内容尺寸。
3. 增加可见范围和缓冲范围计算。
4. 将 `ItemSlotUI` 改为对象池复用。
5. 滑动时按数据索引重新绑定格子。
6. 为异步图标加载增加 itemId 或绑定版本检查。

验收结果：大量碎片时，UI 对象数量保持在可视区域附近，滑动不会出现错位图标、错误数量或明显卡顿。

### 阶段 6：实现合成事务和增量刷新

1. 增加 `SynthesizeCharacterRequest/Response`。
2. 服务端实现角色、碎片和合成规则校验。
3. 使用数据库事务完成扣除碎片和解锁角色。
4. 增加 requestId 幂等处理。
5. 客户端增加请求中状态，禁止重复点击。
6. 使用服务器返回的剩余数量、解锁角色和新版本更新 `PlayerAssetStore`。
7. 刷新背包格子和角色状态。

验收结果：合成成功后重启服务器或重新登录，碎片和角色状态仍然正确；重复请求不会重复扣除。

### 阶段 7：角色页面和战斗选角准备

1. 增加角色全量列表和未解锁显示。
2. 显示角色碎片进度和解锁状态。
3. 增加进入匹配或战斗时的角色选择界面。
4. 服务端校验选择的角色已解锁。
5. 将本次选择的角色接入战斗入口，不写入常驻玩家资产。

验收结果：客户端不能选择未解锁角色，战斗入口使用服务器确认后的角色 ID。

### 阶段 8：接入匹配选角

1. 匹配成功后进入角色选择阶段。
2. 客户端只显示 `OwnedCharacters`。
3. 提交角色 ID 到 GameServer 或约定的选角通道。
4. 服务端校验角色归属和当前匹配状态。
5. 将确认后的角色 ID 写入 `BattleMatchSetup`。
6. BattleServer 和客户端按角色 ID 加载各自的权威/表现配置。

验收结果：玩家只能在匹配中使用自己已经解锁的角色，战斗角色不能由客户端任意伪造。

### 阶段 9：补齐重连和统一资产变更

1. 断线重连后重新请求 `PlayerSnapshot`。
2. 增加资产版本冲突处理。
3. 抽卡、奖励、合成统一走资产变更服务。
4. 有其他设备或服务端主动奖励时，增加 `AssetChanged` 推送。
5. 清理退出登录时的客户端资产和 UI 状态。

## 13. 第一阶段不做的功能

以下功能可以后置，不阻塞背包和合成闭环：

- 复杂排序和筛选。
- 多种背包分类。
- 批量合成。
- 碎片分解。
- 物品过期时间。
- 背包容量限制。
- 交易和赠送。
- 复杂的本地缓存和离线展示。
- 资产主动推送系统。

第一阶段只需要完成：

```text
登录
    -> 获取玩家资产
    -> 主菜单
    -> 背包全屏页面
    -> 碎片详情
    -> 合成
    -> 服务端事务确认
    -> 客户端增量刷新
    -> 返回主菜单
```
