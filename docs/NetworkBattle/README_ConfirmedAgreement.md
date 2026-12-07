# 网络对战已确认约定

## 1. 项目范围

- 项目定位为求职展示用游戏 Demo。
- 一次只展示一场匹配。
- 匹配池最多包含两个客户端。
- 每场匹配启动一个独立的 `BattleServer.exe`。
- 暂不展示重连功能。
- 暂不实现多房间并发、服务器资源池和自动扩容。

## 2. 网络方案

- 使用 Photon Fusion 2.0。
- 使用 Unity Headless Dedicated Server。
- `GameServer` 继续使用现有的独立 `.NET 8 + TCP` 服务。
- `GameServer` 不引用 Fusion，也不运行战斗模拟。
- Fusion 负责实时战斗连接、房间、输入传输和状态同步。
- 现有 TCP 不用于传输实时战斗 Tick、位置、受击或攻击数据。

## 3. 进程职责

### GameServer

- 负责登录和匹配。
- 匹配成功后生成本场战斗的标识和临时凭证。
- 启动 `BattleServer.exe`。
- 接收 BattleServer 的生命周期通知。
- 将战斗加入信息分别发送给两个客户端。
- 管理匹配、战斗启动失败和战斗结束后的生命周期。

### BattleServer.exe

- 作为 Unity Headless Dedicated Server 运行。
- 创建 Fusion 房间。
- 作为唯一的战斗权威运行 `BattleSession`。
- 接收双方的玩家输入。
- 按服务器 Tick 驱动 `BattleSession`。
- 计算位置、伤害、状态、胜负和最终战斗结果。
- 向客户端同步服务器计算出的最终状态。
- 向 GameServer 发送房间创建和战斗结束通知。

### Client.exe

- 负责登录和参与匹配。
- 收集玩家输入并通过 Fusion 上传。
- 使用 GameServer 下发的信息加入 Fusion 房间。
- 接收服务器状态和战斗结果。
- 根据服务器状态驱动表现层。
- 不独立运行正式的 `BattleSession`。
- 不根据 `BattleHitEvent` 自行计算击退、位置或伤害结果。

## 4. 战斗模拟边界

- `BattleSession`、`BattleState`、`CharacterBattleLogic` 和 `CharacterReactionLogic` 保持纯业务逻辑。
- 战斗核心不依赖 Unity、Fusion、Photon、Socket 或 `MonoBehaviour`。
- BattleServer 通过适配层驱动 `BattleSession`。
- 第一阶段客户端只消费 BattleServer 返回的状态快照和最终结果。
- `BattleTickResult` 的一次性表现事件传输作为后续扩展，不阻塞第一阶段成功路径。
- `BattleHitEvent` 是服务器内部的战斗结算产物，不作为客户端重新计算击退和位置的依据。
- `BattleState` 是业务层可变运行状态。
- 对外同步时转换为不可变的 `BattleStateSnapshot`。
- `BattleStateSnapshot` 描述某个 Tick 结束时的权威角色状态。
- `BattleTickResult` 描述某个 Tick 内发生的一次性结果和事件。
- 后续可以在 `BattleTickResult` 中扩展飘字、音效和特效事件，但表现层暂不要求全部消费。

## 5. 标识和凭证

### `matchId`

- 标识一场匹配和对应的战斗。
- 由 GameServer 生成。
- 属于项目自定义的应用层业务字段，不是 TCP 协议字段。
- 用于关联 GameServer、BattleServer、客户端和战斗结束消息。

### `roomId`

- 标识 Fusion 房间。
- 由 GameServer 为本场战斗分配并传给 BattleServer 和客户端。
- 客户端使用它加入对应的 Fusion 房间。

### `joinToken`

- 每个玩家拥有一个独立的一次性 Token。
- GameServer 为 Player A 和 Player B 分别生成。
- 每个客户端只能收到自己的 Token。
- BattleServer 根据 Token 将客户端绑定到 Player A 或 Player B。
- 不根据 Fusion 客户端加入顺序判断玩家身份。

### `controlToken`

- 用于验证 BattleServer 是由对应 GameServer 启动的合法实例。
- 由 GameServer 生成并传给 BattleServer。
- BattleServer 连接 GameServer 的控制端口时携带该 Token。
- `controlToken` 与玩家的 `joinToken` 作用不同。

## 6. GameServer 与 BattleServer 控制通道

- 使用独立的内部 TCP 控制端口，例如 `8890`。
- 客户端登录和匹配使用现有客户端 TCP 通道，例如 `8888`。
- 内部控制 TCP 不承载实时战斗数据。
- BattleServer 主动连接 GameServer 的控制端口。
- 控制消息使用统一的应用层消息信封：

```text
messageType
protocolVersion
matchId
payload
```

### GameServer 启动 BattleServer

启动参数或初始化消息至少包含：

```text
matchId
roomId
controlToken
GameServer 控制连接地址
```

### BattleServerReady

BattleServer 创建 Fusion 房间成功后发送：

```text
messageType = BattleServerReady
protocolVersion
matchId
roomId
serverInstanceId
controlToken
```

### BattleServerFailed（后续扩展）

第一阶段不实现 `BattleServerFailed` 消息。BattleServer 启动或创建房间失败时只记录日志。

```text
messageType = BattleServerFailed
protocolVersion
matchId
errorCode
errorMessage
```

以上消息格式仅作为后续异常通知扩展预留。

### BattleFinished

战斗结束后由 BattleServer 发送：

```text
messageType = BattleFinished
protocolVersion
matchId
result
```

## 7. 客户端进入战斗

GameServer 只有在收到 `BattleServerReady` 后，才分别向两个客户端发送 `BattleReady`。

每个客户端收到的 `BattleReady` 包含：

```text
messageType = BattleReady
protocolVersion
matchId
roomId
playerSlot
joinToken
```

规则如下：

- `playerSlot` 由 GameServer 分配。
- `playerSlot` 用于明确客户端是 Player A 还是 Player B。
- 客户端只有收到 `BattleReady` 后才启动加入 Fusion 房间的流程。
- BattleServer 校验 `joinToken` 后，才能接受并绑定客户端身份。
- 两个客户端完成合法加入和准备后，才正式开始战斗。

### 7.1 Fusion 连接请求校验

BattleServer 在 Fusion 连接请求回调中读取客户端提交的 `joinToken`。

校验内容如下：

- Token 是否属于当前 `matchId`。
- Token 是否已经被使用。
- 对应的 PlayerSlot 是否已经被占用。
- 当前房间是否已经达到两个玩家。
- 客户端声明的 `playerSlot` 是否与 Token 的服务端绑定关系一致。

校验失败时拒绝连接。客户端不能以默认身份加入，也不能自行决定 Player A 或 Player B。

Token 校验通过后，BattleServer 先预占对应 Token 和槽位；Fusion `PlayerJoined` 成功后，再正式建立以下映射：

```text
joinToken -> PlayerSlot
PlayerSlot -> Fusion PlayerRef
```

连接失败或超时的预占释放作为后续异常处理扩展；第一阶段只记录日志。

### 7.2 等待第二个客户端

第一个客户端可以进入战斗场景，但必须冻结输入：

- 不显示额外的等待提示。
- 角色保持初始状态和初始位置。
- 不能移动、攻击或使用替身。
- 不开始 `BattleSession` 的正式战斗模拟。
- 等待双方完成 Ready。

### 7.3 BattleStart

`BattleStart` 是战斗开始的逻辑概念，不作为单独的一次性消息传输。BattleServer 在以下条件全部满足后更新权威状态：

- Player A 已通过 Token 校验并完成绑定。
- Player B 已通过 Token 校验并完成绑定。
- `BattleSession` 已创建并初始化。
- 两个客户端已完成战斗场景加载。
- 两个客户端都已发送 Ready。

服务器在当前权威 Tick 上确认双方 Ready，并设置：

```text
StartTick = 当前服务器 Tick + 1
```

正式战斗从 `StartTick` 开始。`BattleStart` 之前不处理正式战斗输入，也不推进攻击、移动和受击逻辑。

BattleStart 后，客户端表现层可以根据 `StartTick` 显示开始战斗的 UI 图标；第一阶段不强制接入该表现。

战斗阶段如下。这里的阶段属于网络战斗生命周期，由 `BattleNetworkPhase` 表达：

```text
BattleWaiting
    等待合法客户端加入

BattlePreparing
    两个客户端已加入
    等待双方 Ready
    输入冻结

BattleRunning
    Phase = BattleRunning，StartTick 已设置
    BattleSession 按服务器 Tick 正式运行
```

### 7.4 客户端 Ready

客户端完成以下初始化后发送一次 `ClientReady`：

- 已通过 Fusion 身份绑定。
- 已加载战斗场景。
- 已初始化角色表现对象和初始状态。
- 已应用服务器的初始状态快照。

发送 Ready 后，客户端仍然不能移动、攻击或使用替身。Ready 只表示客户端已经准备好接收战斗开始指令。

BattleServer 为 Player A 和 Player B 分别记录 Ready 状态：

```text
Player A -> IsReady
Player B -> IsReady
```

重复 Ready 不产生额外效果。只有已经完成合法身份绑定的客户端才能发送 Ready。

两个客户端都 Ready 后，BattleServer 在当前权威 Tick 设置：

```text
StartTick = 当前服务器 Tick + 1
```

BattleServer 更新 `Phase` 和 `StartTick`，正式战斗从 `StartTick` 开始。

## 8. 启动和加入超时

- BattleServer 启动后 `10 秒`内没有发送 `BattleServerReady`，记录启动失败日志。
- BattleServerReady 后 `30 秒`内没有两个合法客户端加入，记录加入超时日志。
- 两个合法客户端都加入后，等待双方 `ClientReady`，准备超时为 `15 秒`。
- 准备阶段任一客户端断线，记录断线日志，不判定胜负。
- 第一阶段启动失败、加入超时、准备超时和准备阶段断线只记录日志，不实现额外的客户端通知、重连、恢复或异常清理流程。

第一阶段展示版只实现两个客户端正常加入、正常 Ready 和正常开始战斗的成功路径。连接失败、准备超时、准备阶段断线等异常情况触发时输出日志即可。

## 9. 战斗 Tick 与表现时间

- 不使用 `0.2` 秒作为战斗 Tick 间隔。
- 战斗 Tick 的优先目标为 `50Hz`，对应 `0.02` 秒一个 Tick。
- 如果当前 Fusion 2.0 不提供 `50Hz`，使用 Fusion 实际配置的可用 Tick Rate。
- `BattleSession` 使用服务器 Fusion Tick 对应的实际时间步长。
- 服务器 Fusion Tick 是唯一的权威战斗时间，负责驱动 `BattleSession`。
- 客户端网络 Tick 和客户端渲染帧不要求与服务器 Tick 相同。
- 客户端表现层根据服务器快照更新画面，后续可以增加表现插值。

## 10. 世界位置、朝向和本地视角

战斗中区分以下概念：

```text
PlayerSlot
    Player A / Player B，服务器权威身份

LocalRelation
    LocalPlayer / RemotePlayer，本地客户端视角关系

WorldSide
    LeftSide / RightSide，战斗世界中的固定位置
```

世界位置和初始朝向固定为：

```text
Player A -> 左侧出生点，初始面朝右
Player B -> 右侧出生点，初始面朝左
```

- 两个客户端使用同一套世界坐标和朝向。
- 客户端不因为本地玩家身份而镜像整个战斗场景。
- 本地玩家不再固定显示在左侧。
- 本地玩家是 Player A 时位于左侧。
- 本地玩家是 Player B 时位于右侧。
- 相机根据本地 PlayerSlot 绑定本地控制角色，无论该角色位于左侧还是右侧。
- 表现层的 `Self` 和 `Opponent` 只是本地关系，不决定世界位置和朝向。

```text
客户端输入
    -> Fusion
    -> BattleServer
    -> BattleSession.Tick()
    -> BattleStateSnapshot
    -> Fusion
    -> 双方客户端表现层
```

`BattleTickResult` 的一次性表现事件传输作为后续扩展，不阻塞第一阶段成功路径。

- BattleServer 是战斗状态和战斗结果的唯一权威来源。
- 客户端上传输入意图，不上传位置、血量、状态或命中结论作为权威数据。
- 客户端接收服务器计算出的最终位置、速度、血量、状态和战斗结果。
- 第一阶段不实现客户端预测和回滚。
- 不为实时战斗数据另写一套自定义 TCP 可靠消息协议。

## 11. 战斗状态同步

网络状态阶段和业务会话阶段分开定义：

```text
BattleNetworkPhase
    Waiting
    Preparing
    Running
    Resolving
    Finished

BattleSessionPhase
    Running
    Resolving
    Finished
```

- `BattleNetworkPhase` 用于 `BattleFusionStateObject`、`BattleStateSnapshot` 和客户端输入冻结判断。
- `BattleSessionPhase` 只属于 BattleSession 内部业务状态，不直接作为网络阶段字段使用。
- `BattlePreparing` 阶段对应 `BattleNetworkPhase.Preparing`，不推进 BattleSession 正式模拟。
- `StartTick` 到达后，网络阶段变为 `Running`，BattleServer 开始推进 BattleSession。
- BattleSession 进入收尾时，网络阶段变为 `Resolving`。
- BattleSession 完成收尾后，网络阶段变为 `Finished`。

`BattleFusionStateObject` 的 `Phase` 和 `BattleStateSnapshot` 的 `Phase` 统一使用 `BattleNetworkPhase`。客户端根据 `Phase` 和 `StartTick` 判断是否冻结输入，不根据本地消息到达时间自行开始战斗。

## 12. 断线和战斗结束

- 第一阶段检测到客户端断线时记录断线日志，不实现重连、断线胜负判定或其他异常恢复流程。
- 暂不提供可展示的重连入口。
- 双方同时断线且战斗结果尚未确定时，第一阶段记录日志，不判定胜负，也不实现额外的异常结束流程。
- BattleServer 同步最终状态后，等待客户端确认，随后结束 Fusion 战斗会话。
- 战斗结算页面属于战斗流程的一部分。
- 客户端在结算页面任意位置点击后，向流程层请求返回主菜单。
- `ProcedureBattle` 负责接收返回请求并切换到主菜单。
- Battle 模块负责战斗结束和结果产生，不直接切换 `ProcedureManager`。

## 13. 第一阶段目标

```text
GameServer 匹配两个客户端
    -> 启动 BattleServer.exe
    -> BattleServer 创建 Fusion 房间
    -> GameServer 收到 BattleServerReady
    -> 两个客户端收到各自的 BattleReady
    -> 两个客户端使用各自 joinToken 加入房间
    -> BattleServer 绑定 Player A / Player B
    -> BattleServer 运行唯一 BattleSession
    -> 双方输入驱动服务器 Tick
    -> 服务器同步最终 BattleStateSnapshot
    -> 服务器同步战斗状态和最终结果
    -> 客户端显示战斗和结算页面
    -> 客户端自动确认最终状态
    -> GameServer 收到 BattleFinished
    -> BattleServer 关闭 Fusion 并退出
    -> 用户点击结算页面后返回主菜单
```

## 14. BattleStateSnapshot 同步约定

每场战斗创建一个战斗级 Fusion 状态对象：

```text
BattleFusionStateObject
    SimulationTick
    StartTick
    Phase
    Outcome
    PlayerA
    PlayerB
```

- BattleServer 拥有唯一写权限。
- 客户端只有读取权限。
- `BattleSession` 生成 `BattleStateSnapshot`。
- BattleServer 将快照写入 `BattleFusionStateObject`。
- 客户端从网络状态对象读取快照并交给表现层。
- 客户端不能修改权威位置、血量或状态。

网络快照使用稳定的服务器身份：

```text
PlayerA
PlayerB
```

网络快照不使用 `Self` 和 `Opponent` 作为角色字段。客户端根据自己的 `PlayerSlot` 进行映射：

```text
本地是 Player A：Player A -> Self，Player B -> Remote
本地是 Player B：Player B -> Self，Player A -> Remote
```

`SimulationTick` 使用服务器权威 Fusion Tick：

- 服务器不维护与 Fusion 分离的权威 Tick。
- 客户端只接受大于已应用 Tick 的快照。
- 重复或更旧的快照直接丢弃。
- 客户端不根据遗漏的快照重新运行 `BattleSession`。

## 15. 快照与一次性事件

`BattleStateSnapshot` 负责同步持续状态：

```text
位置
速度
血量
动作状态
空间状态
受击状态
生命状态
计时器
攻击实例
受击实例
Phase
Outcome
```

`BattleTickResult` 负责描述当前 Tick 内的一次性结果：

```text
命中
死亡
胜负确定
未来的飘字事件
未来的音效事件
未来的特效事件
```

- `BattleHitEvent` 不用于客户端重新计算击退或位置。
- `BattleTickResult` 不直接作为持续状态写入快照。
- 最终 `Phase` 和 `Outcome` 作为持续状态同步。
- 后续接入表现事件时，事件至少包含 `EventId`、`SimulationTick`、`EventType` 和 `TargetPlayerSlot`。
- 客户端根据 `EventId` 去重，避免同一事件重复播放。

## 16. 快照消费规则

客户端不运行正式战斗逻辑：

```text
读取 BattleFusionStateObject
    -> 转换为 BattleStateSnapshot
    -> 根据本地 PlayerSlot 映射 Self / Remote
    -> 更新表现代理状态
    -> 播放对应动作和状态表现
```

- `ActionInstanceId` 用于识别新的攻击动作。
- `ReactionInstanceId` 用于识别新的受击动作。
- `ActionState`、`ReactionState` 和 `LifeState` 用于判断角色表现状态。
- `Position` 和 `Velocity` 用于更新空间表现。
- `FacingDirection` 用于更新角色朝向。
- 相机跟随本地 `PlayerSlot` 对应的角色。
- 第一阶段可以直接应用最新快照。
- 后续可以增加表现层位置插值，但不能改变服务器状态。

## 17. 战斗开始时的快照规则

两个客户端合法加入后，BattleServer：

1. 创建并初始化 `BattleSession`。
2. 生成并同步初始 `BattleStateSnapshot`。
3. 等待双方 `ClientReady`。
4. 设置 `StartTick = 当前服务器 Tick + 1`。
5. 更新 `Phase = BattleRunning` 和 `StartTick`，表达 `BattleStart`。
6. 从 `StartTick` 开始驱动正式战斗模拟。

在 `StartTick` 之前：

- 客户端可以读取初始状态。
- 客户端输入被冻结。
- 不处理正式战斗输入。
- 不推进攻击、移动、受击和替身逻辑。

## 18. Fusion 输入约定

联网模式下，业务层继续按战斗 Tick 接收 `BattleInput`：

```text
Fusion Server Tick
    -> 读取 Player A / Player B 输入
    -> 转换为 BattleInput
    -> BattleSession.Tick()
```

输入字段分为两类：

```text
moveDirX / moveDirZ
    持续输入状态

attackPressed
substitutePressed
    一次性输入意图

attackDirectionX
    攻击按下瞬间记录的方向
```

- 客户端只提交移动方向、攻击意图、攻击方向和替身意图。
- 客户端不提交位置、速度、血量、状态、命中结果、击退距离或胜负结果。
- Fusion 负责输入传输和底层 Tick 对齐。
- BattleServer 根据已完成的身份绑定，将输入映射到 Player A 或 Player B。
- BattleSession 只接收业务层 `BattleInput`，不依赖 Fusion 类型。
- `BattleInputPacket` 负责 Battle 输入的通用量化格式。
- `BattleFusionInput` 负责 Fusion 输入适配。
- 攻击和替身输入在被消费后不能在后续 Tick 重复触发。

第一阶段输入规则：

- 每个服务器 Tick 读取一次双方输入。
- 当前 Tick 收到有效输入时使用该输入。
- 当前 Tick 没有有效输入时使用空输入 `default(BattleInput)`。
- 第一阶段不增加自定义的 3 Tick 输入缓冲。
- 第一阶段不使用上一 Tick 输入作为缺失输入回退。

后续输入规则：

- 后续补充长度暂定为 3 Tick 的输入缓冲或输入提前量。
- 后续可以将连续输入缺失时的回退方式改为沿用上一 Tick 的连续输入，以提高移动表现的连续性。
- 上一 Tick 回退不能重复触发攻击和替身等一次性输入。
- 3 Tick 输入缓冲和缺失输入回退都不改变 `BattleSession` 的输入接口。

## 19. GameServer 战斗服务器编排

`MatchService` 只负责匹配池和配对：

- 玩家进入匹配池。
- 玩家取消匹配。
- 选择 Player A 和 Player B。
- 产生 `MatchPair`。

`MatchService` 不负责启动 BattleServer、创建 Fusion 房间、加载 Unity 配置或判断 BattleServer Ready。

`BattleServerCoordinator` 负责一场战斗服务器的生命周期：

- 创建战斗记录。
- 生成 `matchId`、`roomId`、双方 `joinToken` 和 `controlToken`。
- 启动 `BattleServer.exe`。
- 建立内部控制 TCP 连接。
- 发送 `BattleMatchSetup`。
- 等待 `BattleServerReady`；`BattleServerFailed` 属于后续异常通知扩展。
- 向两个客户端分别发送 `BattleReady`。
- 接收 `BattleFinished`。
- 清理战斗记录和连接。

每场匹配对应一份 `BattleMatchRecord`：

```text
matchId
roomId
playerA
playerB
playerAJoinToken
playerBJoinToken
controlToken
state
```

战斗状态流转为：

```text
Created
    -> Launching
    -> ControlConnected
    -> Configuring
    -> FusionReady
    -> ClientJoining
    -> Preparing
    -> Running
    -> Finished
    -> Closed
```

## 20. BattleMatchSetup

GameServer 发送给 BattleServer 的初始化数据为：

```text
protocolVersion
matchId
roomId
battleRulesetId
battleConfigVersion

Player A:
    playerId
    characterId
    joinToken

Player B:
    playerId
    characterId
    joinToken
```

- GameServer 只传递角色 ID、规则 ID 和版本标识。
- GameServer 不传递完整 `CharacterDefinition`。
- `joinToken` 通过已鉴权的内部控制连接传递给 BattleServer。
- BattleServer 根据角色 ID 从自己的构建资源加载权威战斗配置。

BattleServer 启动参数只包含建立控制连接所需的信息：

```text
controlEndpoint
matchId
controlToken
serverInstanceId
```

## 21. BattleServer 控制消息顺序

```text
GameServer -> BattleServer
    启动参数

BattleServer -> GameServer
    ControlHello

GameServer -> BattleServer
    BattleMatchSetup

BattleServer -> GameServer
    BattleServerReady

GameServer -> Client A / Client B
    BattleReady

Client A / Client B -> BattleServer
    ClientReady

BattleServer -> Client A / Client B
    通过 BattleFusionStateObject 同步 Phase + StartTick

Client A / Client B -> BattleServer
    BattleResultConfirmed

BattleServer -> GameServer
    BattleFinished
```

BattleServer 的初始化顺序为：

```text
接收 BattleMatchSetup
    -> 初始化 Addressables
    -> 初始化 ConfigManager
    -> 预热战斗配置
    -> 组装双方 CharacterDefinition
    -> 创建 BattleParticipantSetup
    -> 创建 BattleSession
    -> 启动 Fusion Runner
    -> 创建 Fusion 房间
    -> 发送 BattleServerReady
```

配置未准备完成时，第一阶段只记录配置失败日志，不进入成功路径；异常通知、清理和恢复作为后续扩展。

## 22. 战斗配置权威来源

- GameServer 只传递角色 ID、战斗规则 ID 和配置版本标识。
- GameServer 不解析 Unity 战斗配置，也不传递完整 `CharacterDefinition`。
- BattleServer 从自己的构建资源中加载权威战斗配置。
- BattleServer 根据双方角色 ID 组装 `CharacterDefinition` 和 `BattleParticipantSetup`。
- BattleServer 完成配置加载后，才创建 `BattleSession`。
- BattleServer 创建 `BattleSession` 后，整场战斗使用已经组装好的运行时定义。
- BattleSession 不依赖配置模块、Addressables、Fusion、Photon、Socket 或 Unity。
- 客户端只根据角色 ID 加载 `CharacterAnimationDefinition` 等表现配置。
- 客户端只消费服务器快照，不上传完整战斗配置，也不参与权威战斗计算。

BattleServer 的配置初始化顺序为：

```text
Unity 初始化 Addressables
    -> ConfigManager.Init()
    -> 预热 BattleGlobalConfig
    -> 预热 BattleCharacterConfig
    -> 校验配置可用
    -> 根据角色 ID 组装运行时定义
    -> 创建 BattleSession
    -> 启动 Fusion Runner 并创建房间
    -> 发送 BattleServerReady
```

配置未准备完成时，第一阶段只记录配置失败日志，不进入成功路径；异常通知、清理和恢复作为后续扩展。

## 23. BattleServer 配置加载风险

- 当前配置模块依赖 Addressables 同步加载和 `WaitForCompletion()`。
- Addressables 或 Unity 回调内部禁止触发配置同步加载，避免 Update 重入。
- 配置加载必须在 BattleServer 的 Unity 主线程启动阶段完成。
- 内部 TCP 后台线程不能直接调用 `ConfigManager` 或 Addressables。
- Headless Server 必须使用与目标平台匹配的 Addressables catalog 和 bundle。
- 仅存在 Addressables 分组配置不能证明服务器构建产物已经包含全部战斗配置。
- catalog、bundle、配置清单或配置版本不一致时，不得创建房间。
- 配置初始化失败时，BattleServer 不得继续发送 `BattleServerReady`。
- 第一阶段优先使用随 BattleServer 构建发布的本地配置资源。
- 配置版本标识先用于匹配和日志，完整 Hash 校验后续补充。
- 战斗开始后不再懒加载或重载战斗配置。

## 24. 战斗结束确认与生命周期收口

BattleServer 通过最终的 `BattleStateSnapshot` 向双方客户端同步：

```text
Phase = Finished
Outcome = PlayerWin / OpponentWin / Draw
```

客户端收到并应用最终快照后：

- 显示战斗结算页面。
- 自动向 BattleServer 发送一次 `BattleResultConfirmed`。
- 不要求用户点击来完成网络确认。

`BattleResultConfirmed` 表示客户端已经收到并应用最终战斗状态，不表示用户同意结果，也不表示用户请求返回主菜单。

确认消息至少包含：

```text
messageType = BattleResultConfirmed
protocolVersion
matchId
playerSlot
simulationTick
outcome
```

BattleServer 的处理规则如下：

- Player A 和 Player B 都确认后，正常结束等待阶段。
- 确认消息重复到达时直接忽略。
- `matchId`、`playerSlot` 或最终状态不匹配时记录日志并忽略。
- 等待双方确认的超时时间为 `10 秒`。
- 第一阶段双方自动确认是正常成功路径；确认超时时只记录日志，不实现额外处理。
- 后续扩展再处理未确认客户端、确认超时后的生命周期和资源清理。

战斗结束后的生命周期顺序为：

```text
BattleServer 写入最终 BattleStateSnapshot
    -> 双方客户端应用最终状态并显示结算页面
    -> 双方客户端自动发送 BattleResultConfirmed
    -> BattleServer 收到双方确认
    -> BattleServer 向 GameServer 发送 BattleFinished
    -> GameServer 清理 BattleMatchRecord
    -> BattleServer 关闭 Fusion Runner 并退出
```

`BattleFinished` 只用于通知 GameServer 战斗服务器生命周期结束，不负责向客户端展示胜负结果。

用户点击结算页面的行为与网络确认分离：

```text
用户点击结算页面任意位置
    -> 客户端发布返回主菜单请求
    -> ProcedureBattle 请求切换到 MainHall
```

用户点击不参与 `BattleResultConfirmed`，也不决定 BattleServer 是否结束。

## 25. ClientReady 与 BattleStart

`ClientReady` 是客户端向 BattleServer 发送的一次性消息，通过 Fusion 承载。

客户端完成以下初始化后发送一次 `ClientReady`：

```text
身份已经绑定
    -> 战斗场景加载完成
    -> 角色表现对象初始化完成
    -> 初始 BattleStateSnapshot 已应用
    -> 发送 ClientReady
```

`ClientReady` 包含：

```text
messageType = ClientReady
matchId
protocolVersion
initialSnapshotTick
```

客户端提交的 `playerSlot` 不作为可信身份依据。BattleServer 根据 Fusion 消息发送者建立的映射确认身份：

```text
Fusion PlayerRef -> PlayerSlot
```

Ready 由 BattleServer 在本场战斗的运行时数据中记录：

```text
Player A -> IsReady
Player B -> IsReady
```

- 首次合法 Ready 记录对应槽位的准备状态。
- 重复 Ready 直接忽略并记录日志。
- 未完成身份绑定或不处于 `BattlePreparing` 阶段的 Ready 请求视为非法请求。

`BattleStart` 不单独作为一次性 RPC 传输，而由 `BattleFusionStateObject` 中的持续状态共同表达：

```text
Phase
StartTick
```

双方 Ready 后，BattleServer 在当前权威 Tick 设置：

```text
Phase = BattleRunning
StartTick = 当前服务器 Tick + 1
```

客户端根据同步状态处理输入：

```text
Phase != BattleRunning
    -> 输入冻结

Phase == BattleRunning 且当前 Tick < StartTick
    -> 输入继续冻结

当前 Tick >= StartTick
    -> 解冻输入
```

BattleServer 只从 `StartTick` 开始推进正式的 `BattleSession` 战斗模拟。客户端不根据本地消息到达时间自行决定战斗开始时间。

两类消息的职责如下：

```text
ClientReady
    一次性请求
    Client -> BattleServer
    表示客户端完成初始化

Phase + StartTick
    持续权威状态
    BattleServer -> 双方客户端
    表示服务器安排的正式开始时刻
```

## 26. 当前角色 ID 与未来选角计划

当前阶段项目只使用一个角色，统一使用角色 ID `1`。

当前约定如下：

- `BattleMatchSetup` 中 Player A 和 Player B 的 `characterId` 均为 `1`。
- `BattleReady` 不增加角色 ID 字段。
- 客户端收到 `BattleReady` 后，固定加载角色 ID `1` 的表现配置。
- BattleServer 从自身构建资源加载角色 ID `1` 的权威战斗配置。
- 当前不实现角色选择页面，也不实现角色选择消息。

以上规则仅适用于当前单角色阶段。

### 未来扩展：角色选择

后续接入第二个或更多角色时，在正式战斗开始前增加选角阶段：

```text
客户端加入 Fusion
    -> 进入 CharacterSelecting
    -> 客户端选择角色
    -> Client -> BattleServer：CharacterSelected(characterId)
    -> BattleServer 校验角色 ID 和当前 PlayerSlot
    -> 双方完成选角
    -> BattleServer 加载权威战斗配置
    -> 创建或组装 BattleSession
    -> 客户端加载对应表现配置
    -> 双方发送 ClientReady
    -> 设置 StartTick
    -> 开始战斗
```

未来的 `characterId` 只表示客户端的选择意图，BattleServer 必须验证角色是否存在、是否允许使用、是否属于当前玩家以及当前阶段是否允许选择。

未来接入选角后，需要重新调整当前“BattleMatchSetup 后立即创建 BattleSession”的初始化顺序；当前阶段不执行该扩展。

## 27. joinToken 传输与身份绑定

`joinToken` 是一次性、不可推导的透明凭证。客户端和通用网络层不解析 Token 的业务含义，BattleServer 负责实际校验。

Token 的传输路径为：

```text
GameServer
    -> 为 Player A / Player B 分别生成 joinToken
    -> 保存 Token 与 matchId、roomId、playerSlot 的绑定关系
    -> 通过客户端 TCP 的 BattleReady 发送给对应客户端

Client
    -> 保存自己的 joinToken
    -> 加入 Fusion 时原样携带 joinToken

BattleServer
    -> 从 Fusion 连接请求中读取 joinToken
    -> 校验 Token
    -> 建立 PlayerSlot 与 Fusion PlayerRef 的映射
```

`BattleReady` 通过现有客户端 TCP 通道发送，消息体包含：

```text
protocolVersion
matchId
roomId
playerSlot
joinToken
```

`joinToken` 使用带明确长度信息的字节数组或 Base64 字符串传输。Token 不写入普通日志，也不通过结算或其他客户端消息再次返回。

客户端提交的 `playerSlot` 用于本地身份关系和服务端一致性校验，但不作为服务端可信身份来源。服务端始终以 Token 的服务端绑定关系为准。

BattleServer 至少校验以下内容：

```text
Token 是否存在
Token 是否属于当前 matchId
Token 是否属于当前 roomId
Token 对应的 playerSlot 是否正确
Token 是否已经被占用
对应 PlayerSlot 是否已经绑定其他连接
当前房间是否已经满员
Token 是否已经过期
```

Token 生命周期为：

```text
Issued
    已生成，等待客户端连接

Reserved
    连接请求校验通过，暂时预占 Token 和槽位

Bound
    Fusion PlayerJoined 成功，正式建立 PlayerSlot -> Fusion PlayerRef

Released
    后续异常处理扩展中，在连接失败、加入超时或战斗取消后释放
```

状态转换规则为：

```text
OnConnectRequest
    -> 校验 Token
    -> 标记 Reserved
    -> 接受连接

PlayerJoined
    -> 标记 Bound
    -> 建立 PlayerSlot -> Fusion PlayerRef

连接失败或加入超时
    -> 后续异常处理扩展中释放 Reserved 状态
```

同一 Token 已处于 `Reserved` 或 `Bound` 状态时，重复连接直接拒绝并记录日志。当前阶段不支持 Token 重连复用；Token 过期或进入 `Released` 状态后不可再次使用。

Token 有效期由 BattleServer 根据服务器时间判断，覆盖客户端加入阶段的 `30 秒`超时。第一阶段发生加入超时时只记录日志；关闭本场战斗和释放 Token 作为后续异常处理扩展。

`controlToken` 与 `joinToken` 的职责保持分离：

```text
controlToken
    GameServer -> BattleServer
    验证 BattleServer 实例身份

joinToken
    GameServer -> Client -> BattleServer
    验证客户端的 PlayerSlot 身份
```

`controlToken` 不发送给客户端，`joinToken` 不用于 BattleServer 控制通道。

以下 Fusion 2.0 实现细节待根据项目实际 API 核对：

- `StartGame` 中传递连接 Token 的具体参数。
- `OnConnectRequest` 中 Token 的实际字节格式。
- BattleServer 在 Fusion 房间实例中关联 `matchId` 和 `roomId` 的方式。
- Fusion 接受连接到 `PlayerJoined` 之间的预占状态释放时机。

## 28. 第一阶段成功路径实现步骤

第一阶段只实现正常成功路径，异常情况触发时记录日志即可。

1. 固定网络协议和数据结构：确定 `BattleReady`、`ClientReady`、`BattleResultConfirmed`、`BattleFinished`、`BattleStateSnapshot`、`BattleFusionStateObject` 和 `BattleNetworkPhase`。
2. 实现 GameServer 战斗编排：匹配成功后创建 `BattleMatchRecord`，生成本场标识和 Token，启动 BattleServer，建立控制连接并发送 `BattleMatchSetup`。
3. 实现 BattleServer 启动流程：接收初始化数据，加载角色 ID `1` 的权威配置，创建 `BattleSession`，启动 Fusion Server Runner，创建房间并发送 `BattleServerReady`。
4. 实现客户端进入战斗：接收 `BattleReady`，固定加载角色 ID `1` 的表现配置，进入战斗场景并冻结输入，携带 `joinToken` 加入 Fusion 房间。
5. 实现 BattleServer 身份校验：校验 `joinToken`，预占 Token 和槽位，在 `PlayerJoined` 后建立 `PlayerSlot -> Fusion PlayerRef` 映射。
6. 实现初始快照和 Ready：BattleServer 同步初始快照，客户端完成表现初始化并应用快照后发送 `ClientReady`，BattleServer 记录双方 Ready。
7. 实现 BattleStart：双方 Ready 后设置 `Phase = BattleRunning` 和 `StartTick = 当前服务器 Tick + 1`，客户端在 `StartTick` 前保持输入冻结。
8. 实现服务器权威 Tick：BattleServer 读取双方 Fusion 输入，转换为 `BattleInput`，按服务器 Tick 驱动 `BattleSession`，生成并同步 `BattleStateSnapshot`。
9. 实现客户端快照消费：客户端丢弃旧快照，根据 `PlayerSlot` 映射 Self / Remote，并使用服务器状态驱动位置、动作、受击、生命和朝向表现。
10. 实现正常终局：BattleSession 完成收尾后同步 `Phase = Finished` 和最终 `Outcome`，客户端显示结算页面并自动发送 `BattleResultConfirmed`。
11. 实现成功收口：BattleServer 收到 Player A 和 Player B 的确认后发送 `BattleFinished`，GameServer 清理 `BattleMatchRecord`，BattleServer 关闭 Fusion Runner 并退出。
12. 实现用户返回主菜单：用户点击结算页面后，客户端向 `ProcedureBattle` 发布返回请求，由流程层切换到 `MainHall`。

第一阶段不实现连接失败、启动失败、超时、断线、重连、异常清理和确认超时后的额外处理；上述情况只输出日志。`BattleTickResult` 的一次性表现事件网络传输作为后续扩展，不阻塞上述成功路径。
