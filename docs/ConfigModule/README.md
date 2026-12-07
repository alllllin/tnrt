# 配置模块说明

## 1. 文档目的

本文档记录当前配置模块的职责、调用方式、加载生命周期、已知限制，以及它在战斗模块开发过程中暴露出的阻塞点。

当前配置模块可以满足 Demo 阶段的配置读取和缓存需求，但还不是完整的异步配置资源系统。后续扩展战斗、技能、角色和表现配置时，应以本文档作为改进依据。

## 2. 当前架构

```text
配置 JSON
    |
    v
Addressables catalog / resource
    |
    v
ConfigTable<T>       单张配置表的加载、解析、缓存、查询和释放
    |
    v
ConfigManager        配置表注册、清单管理、统一查询和批量预热
    |
    v
业务组装层            例如 BattleConfigAssembler
    |
    v
业务运行时对象        例如 CharacterDefinition、AttackDefinition
```

配置模块只负责把原始配置数据可靠地提供给上层，不负责战斗规则、Animator 播放、UI 显示或场景流程控制。

### 2.1 `BaseConfig`

位置：`Assets/Scripts/data/CommonData/BaseConfig.cs`

所有顶层配置记录继承 `BaseConfig`，并使用 `int Id` 作为单表内的唯一主键。

```text
BaseConfig
    Id

BattleCharacterConfig : BaseConfig
BattleGlobalConfig : BaseConfig
```

JSON 顶层结构是配置记录数组，而不是单个对象。加载时会校验空记录和重复 ID。

### 2.2 `ConfigTable<T>`

位置：`Assets/Scripts/data/Config/ConfigTable.cs`

每个配置类型对应一个 `ConfigTable<T>` 实例，负责：

- 通过 Addressables 加载 `TextAsset`；
- 反序列化 JSON；
- 构建 `Dictionary<int, T>` 和完整列表缓存；
- 根据 ID、ID 列表、条件或全表查询；
- 记录加载状态和版本；
- 重载和释放资源。

当前 `LoadSync()` 内部使用 `WaitForCompletion()`。这意味着它只能在确定不处于 Addressables 回调的生命周期阶段调用。

### 2.3 `ConfigManager`

位置：`Assets/Scripts/data/Config/ConfigManager.cs`

`ConfigManager` 是配置模块对外的统一入口，负责：

- 注册配置类型；
- 加载 `ConfigManifest`；
- 根据配置类型找到 `ConfigId`；
- 根据 `ConfigId` 找到 Addressables 资源地址；
- 创建并缓存 `ConfigTable<T>`；
- 提供查询、预热、重载和卸载接口。

业务层不应直接创建 `ConfigTable<T>`，也不应直接操作 Addressables 配置资源。

## 3. 当前配置接入约定

新增一张配置表，目前需要同步完成以下内容：

```text
1. 创建继承 BaseConfig 的配置类
2. 在 ConfigManager.RegisterConfigTypes() 中注册类型
3. 创建对应的 JSON 文件
4. 将 JSON 加入 Addressables
5. 在 ConfigManifest.json 中添加 ConfigId、AssetPath、Version
6. 在需要进入场景前的应用入口中预热配置
7. 由业务组装层校验并转换为运行时定义
```

目前通常要求以下名称保持一致：

```text
配置类型名       ConfigId                  Addressables Key
BattleGlobalConfig  BattleGlobalConfig     Configs/BattleGlobalConfig
```

类型注册表和 Manifest 是两套信息来源，Addressables catalog 又是第三套资源信息来源。三者没有自动一致性校验，这是当前容易遗漏的地方。

## 4. 当前加载生命周期

### 4.1 全局初始化

```text
GameRoot.Start
    -> ProcedureManager.StartProcedure(Launch)
    -> ProcedureLaunch.OnEnter
    -> GameInitializer.BeginLaunch
    -> ConfigManager.Init
    -> ConfigManager.LoadManifestSync
    -> ConfigManager.ReloadIncremental
    -> GameInitializer.OnCompleted
```

配置模块初始化成功只代表 Manifest 已经加载，不代表所有配置表都已经加载到缓存中。

### 4.2 查询流程

```text
ConfigManager.GetConfig<T>(id)
    -> 查找或创建 ConfigTable<T>
    -> 如果未加载，调用 ConfigTable.LoadSync()
    -> WaitForCompletion()
    -> 解析 JSON 并建立缓存
    -> 根据 ID 返回记录
```

因此当前 `GetConfig<T>()` 既是查询接口，也可能是隐式加载入口。

### 4.3 战斗配置流程

```text
ProcedureLaunch.OnUpdate
    -> BattleDebugEntry.TryEnterDefaultBattle
    -> ConfigManager.PreloadSync()
    -> 预热 BattleCharacterConfig 和 BattleGlobalConfig
    -> ChangeState(Battle, BattleContext)
    -> 加载 BattleScene
    -> BattleSceneController
    -> BattleConfigAssembler 查询已缓存配置
    -> 转换为 CharacterDefinition / AirborneHurtPhaseTimingDefinition
```

`BattleConfigAssembler` 负责校验和转换，不负责战斗 Tick，也不应在场景回调中承担首次资源加载职责。

## 5. 本次问题记录

### 5.1 错误表现

曾出现：

```text
Reentering the Update method is not allowed.
This can happen when calling WaitForCompletion on an operation while inside of a callback.
```

错误调用链为：

```text
BattleSceneController
    -> BattleConfigAssembler.TryCreateAirborneHurtPhaseTimingDefinition
    -> ConfigManager.GetConfig<BattleGlobalConfig>
    -> ConfigTable.LoadSync
    -> Addressables.LoadAssetAsync
    -> WaitForCompletion
```

当时角色配置已经在战斗调试入口中预热成功，问题不是角色配置没有预热，而是新增的 `BattleGlobalConfig` 没有进入同一份预热列表，导致它在场景完成回调中首次懒加载。

### 5.2 另一个关键问题：catalog 过期

日志中还出现过：

```text
InvalidKeyException: No Location found for Key=Configs/BattleGlobalConfig
```

这说明代码中的 Manifest 和 Addressables 配置数据已经声明了该地址，但运行时使用的 catalog 仍是旧版本，没有包含这个 Key。

所以新增配置后只修改 JSON、Manifest 和 Addressables Group 还不够，必须重新构建 Addressables 内容，使 catalog 和资源包同步更新。

### 5.3 当前修正

当前修正包括：

- 战斗调试入口同时预热 `BattleCharacterConfig` 和 `BattleGlobalConfig`；
- 进入战斗场景前检查两张表是否已经进入配置缓存；
- `PreloadSync()` 通过配置类型注册表解析 `ConfigId`，不再直接假设 `type.Name` 就是配置 ID；
- 配置未预热时，在切换场景前失败，而不是等到 Addressables 场景完成回调中才失败；
- Addressables catalog 已重新构建并验证运行无错误。

`IsConfigPreloaded<T>()` 只读取缓存状态，不触发加载。

## 6. 当前能力不足

### 6.1 缺少异步加载接口

当前核心加载路径是同步的：

```text
GetConfig<T>() -> LoadSync() -> WaitForCompletion()
```

调用方无法从接口层面区分“读取已缓存数据”和“触发资源加载”。这会带来两个问题：

- 在错误的回调生命周期中调用时可能触发 Addressables 重入错误；
- 大量配置或远程资源加载时会阻塞主线程。

这是目前配置模块最主要的能力缺口。

### 6.2 缺少统一的预热编排

现在由具体应用入口手动维护：

```csharp
typeof(BattleCharacterConfig),
typeof(BattleGlobalConfig)
```

新增配置时容易出现“已经注册、已经写入 JSON，但忘记预热”的情况。预热还没有形成明确的战斗配置依赖集合或加载计划。

### 6.3 缺少 Manifest、catalog 和资源的启动校验

当前配置模块不会在初始化时验证：

- Manifest 中的 `AssetPath` 是否存在；
- Addressables catalog 是否包含该 Key；
- 配置资源是否可以反序列化；
- 配置记录的 ID 是否满足唯一性要求。

因此配置错误可能在真正进入某个场景时才暴露。

### 6.4 错误结果表达不够明确

当前加载失败主要通过日志、`IsLoaded` 和 `null` 反馈。上层难以区分：

- 配置类型未注册；
- Manifest 缺少条目；
- Addressables Key 不存在；
- JSON 解析失败；
- 配置 ID 不存在；
- 在不允许同步加载的回调中调用。

战斗组装层目前通过字符串错误信息处理，后续应逐步引入结构化错误结果。

### 6.5 快照目前不是完整深拷贝

`CreateConfigSnapshot<T>()` 当前主要复制列表，记录对象及其内部列表仍可能和缓存共享引用。

战斗组装层目前会重新创建 `CharacterDefinition`、`AttackDefinition` 等运行时对象，因此暂时没有依赖这个问题。但如果后续使用快照隔离热更新或战斗版本，必须实现真正的深拷贝或不可变配置对象。

## 7. 架构边界

配置模块不应承担以下职责：

- 不处理攻击、受击、击飞或血量规则；
- 不创建 `BattleState`；
- 不操作 Animator、UI 或场景对象；
- 不决定战斗状态转换；
- 不向 BattleHUD、飘字或音效系统发送表现指令。

推荐的依赖方向是：

```text
Data.Config
    <- BattleConfigAssembler
        <- BattleSceneController / 战斗应用入口
```

`Business.Battle` 使用经过组装的运行时定义，不直接依赖 `ConfigManager`。这样配置热更新不会直接改变正在运行的战斗状态。

## 8. 后续改进优先级

### P0：异步优先的加载流程

增加异步加载接口，例如：

```text
LoadAsync<T>()
PreloadAsync(configTypes)
```

战斗场景必须等待配置预热完成后再加载或初始化，禁止在场景完成回调中隐式触发同步加载。

### P1：统一战斗配置加载计划

为战斗应用提供集中声明的配置依赖集合，例如：

```text
BattleCharacterConfig
BattleGlobalConfig
角色 Animator 映射配置
攻击表现配置
```

由战斗应用入口统一预热，避免在多个脚本中零散追加类型。

### P2：启动时完整性校验

初始化阶段检查注册表、Manifest、Addressables catalog 和 JSON 数据的一致性，并一次性输出所有错误。

### P3：结构化错误和真正快照

用可区分的加载结果替代单纯的 `null`，并在需要时实现深拷贝或不可变运行时配置快照。

## 9. 新增配置检查清单

```text
[ ] 配置类继承 BaseConfig
[ ] 每条记录拥有唯一 Id
[ ] 注册到 ConfigManager.RegisterConfigTypes()
[ ] JSON 字段名称与配置类一致
[ ] JSON 已加入 Addressables
[ ] Addressables Key 与 Manifest.AssetPath 一致
[ ] Manifest 已增加 ConfigEntry
[ ] 需要配置的应用入口已加入预热集合
[ ] Addressables catalog 已重新构建
[ ] 业务组装层完成数值校验
[ ] 业务运行时没有直接持有配置对象
```

## 10. 总结

当前配置模块的核心问题不是查询、字典缓存或 JSON 解析，而是资源加载生命周期管理能力不足：同步加载可以工作，但没有通过 API 阻止调用方在错误时机触发同步加载，也没有统一编排配置依赖和验证资源构建结果。

这次问题已经通过战斗入口预热和 Addressables catalog 重建解决。短期内可以继续进行战斗模块开发；当配置数量或远程加载需求明显增加时，应优先实现异步加载、统一预热和启动完整性校验。
