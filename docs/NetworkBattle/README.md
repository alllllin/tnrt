# 网络对战设计

## 1. 文档定位

本文档记录当前项目从本地战斗闭环进入网络对战阶段时已经确定的规则、模块边界和待讨论问题。

当前只设计第一阶段的服务器权威状态同步，不实现客户端预测、回滚和复杂的网络补偿。

## 2. 已确定的核心模型

### 2.1 服务器权威

服务器负责运行本场战斗唯一有效的 `BattleSession`，并决定所有战斗结果：

```text
客户端发送 BattleInput
    -> 服务器按固定 Tick 调用 BattleSession.Tick()
    -> 服务器计算命中、伤害、位移、状态和胜负
    -> 服务器向双方返回权威状态和本 Tick 结果
    -> 客户端表现层读取服务器结果
```

客户端不能把自己的位置、血量、命中结果或状态直接作为权威数据发送给服务器。
客户端只发送玩家输入意图。

### 2.2 BattleSession 的归属

第一阶段由服务器运行 `BattleSession`：

```text
服务器：BattleSession.Tick()
客户端：发送输入并消费服务器快照
```

`BattleSession`、`CharacterBattleLogic` 和 `CharacterReactionLogic` 不引用 Fusion、Photon、Socket 或 `MonoBehaviour`。

网络层通过适配器调用 `BattleSession`，不能把网络逻辑写入战斗业务层。

### 2.3 客户端职责

客户端负责：

- 收集并发送本地输入；
- 接收服务器状态；
- 更新 `CharacterView`、`BattleHUD` 和其他表现；
- 显示 `BattleResultPanel`；
- 在玩家确认后离开战斗并返回主菜单。

联网模式下，客户端不再独立调用 `BattleSession.Tick()`，避免客户端和服务器重复模拟。

## 3. 网络传输契约

### 3.1 客户端到服务器：BattleInputPacket

每个输入包至少需要表达以下信息：

```text
MatchId
PlayerId
ClientInputTick
PacketSequence
BattleInput
```

其中：

- `ClientInputTick` 表示该输入准备作用于哪个战斗 Tick；
- `PacketSequence` 表示网络包顺序，用于识别重复包和调试网络问题；
- `BattleInput` 只包含输入意图，不包含位置、血量和命中结果。

### 3.2 服务器到客户端：BattleTickPacket

服务器每个模拟 Tick 返回：

```text
ServerTickId
PlayerStateSnapshot
OpponentStateSnapshot
HitEvents
Outcome
Phase
```

第一阶段可以直接返回双方完整状态快照。对于当前只有两个角色的战斗，完整快照的实现和调试成本较低。

### 3.3 BattleState 与 BattleStateSnapshot

当前 `BattleState` 是战斗业务层的可变运行时状态，不直接作为网络对象使用。

网络层增加一个快照边界：

```text
BattleState
    -> BattleStateSnapshot
    -> 序列化
    -> 客户端反序列化
    -> 表现层读取
```

快照应包含位置、速度、生命值、动作状态、空间状态、受击状态、生命状态、攻击索引、空中受击阶段和无敌剩余时间等表现所需数据。

### 3.4 BattleTickResult 的作用

`BattleStateSnapshot` 表示某个 Tick 结束时的状态。

`BattleTickResult` 表示这个 Tick 发生的结果和一次性事件，例如：

- 命中事件；
- 当前 `Outcome`；
- 当前 `Phase`；
- 后续扩展的飘字、音效和特效事件。

因此服务器消息应同时包含快照和 Tick 结果，而不是只发送其中一个。

### 3.5 本轮讨论确认的传输原则

本轮讨论进一步确认以下原则，后续网络实现以此为前提：

```text
客户端采集本地输入
    -> 上传 BattleInput
服务器按服务器 Tick 收集双方输入
    -> 驱动唯一的 BattleSession
服务器生成 BattleStateSnapshot 和 BattleTickResult
    -> 下发给双方客户端
客户端只根据服务器结果更新表现
```

- 客户端发送的是输入意图，不发送自己的位置、血量、状态或命中结论。
- 服务器是战斗结果的唯一权威来源，负责伤害、位移、状态转换和胜负判定。
- `BattleSession` 不与 Photon、Fusion、Socket 或 Unity 类型耦合，网络层通过适配器驱动它。
- `BattleState` 是业务层可变运行时状态，不能直接作为网络传输对象暴露；应转换成不可变的 `BattleStateSnapshot`。
- `BattleTickResult` 和状态快照承担不同职责：前者描述本 Tick 发生了什么，后者描述本 Tick 结束时角色是什么状态。
- Photon Fusion 可以替换连接、房间和传输实现，但不能因此让 Fusion 的模拟循环和项目自己的 `BattleSession` 同时成为权威模拟器。只能保留一个服务器模拟入口。

当前项目已有通用的 `INetTransport`、`NetworkManager`、消息拆包分发和 `MockTransport`，但这些只是网络基础设施。当前还没有完成服务器战斗适配器、Battle 输入消息、快照消息和服务器运行进程，因此目前仍属于“本地战斗已跑通、联网战斗尚未跑通”的阶段。

## 4. 延迟、丢包、重复包和乱序包

### 4.1 延迟

客户端输入不会立即到达服务器。例如客户端在 Tick 100 按下攻击，服务器可能在 Tick 101 或 Tick 102 才收到。

服务器不能按照消息到达顺序直接模拟，而应该按照输入所属的 Tick 处理。

### 4.2 第一阶段推荐处理方式

第一阶段采用固定服务器 Tick，并保留少量输入缓冲：

```text
服务器固定运行 Tick
    -> 输入包带 ClientInputTick
    -> 服务器等待少量 Tick 缓冲
    -> 按 Tick 顺序消费输入
    -> 缺失输入使用 default(BattleInput)
```

服务器不能无限等待缺失输入，否则一个客户端断线可能使整场战斗永久停止。

### 4.3 丢包

第一阶段建议使用可靠、有序的输入传输方式，让底层网络负责重传。

如果达到等待上限仍未收到输入，则使用空输入继续模拟，并记录丢包或超时信息。

后续如果需要降低等待和重传带来的延迟，再考虑使用不可靠输入加最近几个 Tick 输入冗余的方式。

### 4.4 重复包

服务器按玩家记录已经处理过的 Tick 或序列号：

```text
输入 Tick 已经处理过 -> 丢弃
输入 Tick 尚未处理   -> 放入输入缓存
```

这样网络重传不会让同一次攻击被执行两次。

### 4.5 乱序包

服务器按照输入 Tick 处理：

```text
输入 Tick 早于当前处理位置 -> 丢弃或记录迟到
输入 Tick 等于当前目标 Tick -> 正常处理
输入 Tick 晚于当前目标 Tick -> 暂存
```

Fusion 可以处理底层传输和基础顺序问题，但应用层仍保留 TickId，方便战斗模拟校验和问题定位。

### 4.6 快照的延迟、重复和乱序

快照也必须带有服务器 TickId。客户端只接受比当前已应用 Tick 更新的快照，迟到或重复的快照直接丢弃，不能回退已经显示的状态。

第一阶段不做客户端预测和回滚，因此客户端看到的角色可能短暂停顿或跳变，但不会自行根据本地模拟得出另一套战斗结果。后续如果加入预测，再单独设计输入确认、回滚和重演规则。

## 5. 状态同步与不同步风险

当前本地代码实现的是单个 `BattleSession` 内部的状态一致，不是两个客户端之间的网络同步。

联网后可能出现不同步的原因包括：

- 客户端仍然独立调用 `BattleSession.Tick()`；
- 服务器和客户端使用不同的 Tick 时间；
- 双方配置版本不一致；
- 输入包丢失、重复或乱序；
- 快照乱序到达；
- 客户端错误地修改了权威状态；
- 客户端和服务器使用不同的角色或攻击配置。

服务器权威模式下，客户端不负责正式战斗计算，因此客户端的状态是服务器状态的显示副本：

```text
服务器状态 = 唯一权威状态
客户端状态 = 服务器状态的显示副本
```

客户端画面延迟或出现短暂跳动属于表现同步问题，不等同于双方战斗结果不一致。

## 6. 战斗生命周期

匹配成功后，还需要经过完整的网络战斗生命周期：

```text
Connecting
    建立网络连接

Matching
    等待匹配结果

MatchReady
    双方匹配成功，服务器分配 MatchId 和 PlayerId

BattlePreparing
    双方准备角色配置和场景
    客户端向服务器发送 Ready

BattleRunning
    客户端逐 Tick 发送输入
    服务器调用 BattleSession.Tick()
    服务器返回状态快照和 Tick 结果

BattleResolving
    胜负已经确定
    服务器继续处理已有攻击、受击、击飞、重力和落地

BattleFinished
    双方稳定
    服务器发送最终状态和最终结果

ResultShowing
    客户端显示 BattleResultPanel
    暂停发送新的战斗输入

Disconnecting
    客户端确认收到最终结果
    离开房间或断开战斗连接
    清理网络和战斗资源
```

当前项目不重新启用 `ProcedureSettlement`。战斗结算页面仍然属于战斗流程：

```text
ProcedureBattle
    负责战斗阶段、终局阶段和离开战斗

BattleResultPanel
    负责显示结果并发出返回请求

ProcedureBattle.OnUpdate()
    在安全时机请求切换 MainHall
```

网络战斗中，服务器先向双方发送最终结果，双方收到结果后再结束战斗连接。不能由某个客户端在本地死亡瞬间直接断开，导致另一方没有收到最终结果。

### 6.1 生命周期中的职责分工

`ProcedureBattle` 只负责客户端的宏观流程和场景切换，不负责运行服务器模拟，也不负责判断胜负。

网络战斗会话负责连接状态、输入上传、快照接收、最终结果确认和断开连接。服务器战斗会话负责驱动 `BattleSession`，并在 `Resolving` 阶段继续推进空中死亡角色的落地等既有逻辑。

战斗结果页面由客户端表现层显示。玩家点击结果页面后，由流程层发起返回主菜单的流程请求；网络会话在收到最终结果并完成确认后离开房间或断开战斗连接。这样既不会让 UI 直接控制网络，也不会让网络层直接切换 `ProcedureManager`。

## 7. 网络技术选择

### 7.1 P2P

不作为最终方案。P2P 的房主或客户端容易成为权威方，存在作弊、房主断线和房主迁移问题，不适合当前战斗类型。

### 7.2 Photon Realtime

适合房间和消息转发，但不会自动替项目运行完整的 `BattleSession`。单独使用它不等于服务器权威战斗。

### 7.3 Photon Fusion

最终采用 Photon Fusion。Fusion 是集成到 Unity 项目中的网络 SDK，不是一个可以直接上传 C# 代码并替我们运行逻辑的服务器。

Fusion 负责网络连接、房间、Tick、输入同步、状态同步和 RPC。真正的战斗模拟仍由我们自己的 `BattleSession` 执行，并且服务器端只能存在一个权威模拟入口。

采用 `Server` 模式运行 Unity Headless Dedicated Server：服务器使用同一个 Unity 项目构建出无画面的服务器程序，连接 Photon/Fusion 网络服务并运行 `BattleSession`。不采用 Host 模式作为正式权威服务器，避免让某个玩家客户端成为战斗主机。

### 7.4 现有 Transport 与自建服务器

现有 `INetTransport`、`NetworkManager`、消息序列化和 `MockTransport` 保留，用于当前登录、匹配和旧的通用网络能力。它们不作为 Fusion 战斗帧同步的实现。

Fusion 战斗路径不再通过当前自定义 TCP 消息传输每个 Tick 的战斗输入和状态，而是使用 Fusion 的输入和状态同步机制。这样可以避免两套网络协议同时承担同一场战斗。

### 7.5 现有 GameServer 与 Fusion 服务器的关系

当前 `D:\game explore\server\GameServer` 是独立的 `.NET 8 + TCP` 服务，现阶段负责：

- 登录和注册；
- 匹配请求和取消匹配；
- 临时房间 ID 的分配和匹配成功通知。

它不能直接运行 Fusion 的战斗模拟，也不能直接接收当前 Unity 客户端的 Fusion 连接。客户端需要先通过现有 GameServer 完成登录和匹配，再使用匹配结果中的 Fusion Session/Room 标识加入 Fusion 战斗。

Unity Headless Dedicated Server 的 Fusion 入口属于当前 Unity 项目，建议放在 `Assets/Scripts/Infrastructure/Network/Fusion/`；其中的服务器适配器负责接收 Fusion 输入、驱动 `BattleSession` 并发布状态快照。`BattleSession` 继续留在 `Applications.Battle`，不引用 Fusion。

因此，第一阶段的关系是：

```text
现有 GameServer（.NET 8 + TCP）
    登录、匹配、分配 Fusion Session

Unity Fusion Headless Server
    加入/创建 Fusion Session
    运行唯一 BattleSession
    同步输入、状态和战斗结果

Unity Fusion Client
    登录和匹配后加入 Fusion Session
    上传输入，接收快照，更新表现
```

## 8. 模块边界

```text
Business.Battle
    BattleSession、BattleState、角色战斗逻辑
    不依赖网络和 Unity

Applications.Battle
    服务器或本地战斗会话驱动
    组织输入、Tick 和战斗结果

Infrastructure.Network
    连接、传输、序列化、分包和消息分发

Network Battle Adapter
    将网络输入转换为 BattleInput
    将 BattleState 和 BattleTickResult 转换为网络消息

Presentation.Battle
    客户端读取服务器快照并更新表现

ProcedureBattle
    管理战斗流程、结算页面和返回主菜单

现有 GameServer（独立目录）
    登录、匹配和控制面网络服务

Infrastructure.Network.Fusion
    Fusion Runner、客户端/服务器适配器和 Fusion 生命周期
```

网络模块不能直接修改 `CharacterBattleLogic` 的规则，也不能让 `BattleSession` 直接持有 `NetworkManager`。

## 9. 后续需要落实的实现细节

以下内容不再改变核心网络模型，但在开始实现时需要落实为具体配置、代码位置和 Fusion API 调用：

1. Fusion AppId、Photon 账号和实际 Session/Room 创建方式。
2. Headless Server 是先在本机运行，还是先部署到远程服务器。
3. 服务器 TickRate 是否固定为 50 Tick/秒。
4. `InputLeadTicks` 是否先使用 3 Tick，以及 Fusion 输入缺失时由适配器采用的补偿规则。
5. `BattleStateSnapshot` 和 `BattleTickResult` 在 Fusion Networked 状态或事件中的具体映射。
6. 现有 GameServer 如何把匹配成功结果交给客户端，使客户端加入对应 Fusion Session。
7. Fusion Dedicated Server 的启动参数、服务器实例分配和房间销毁方式。
8. 角色配置版本 Hash 的生成和校验位置。
9. Ready 超时、结果确认超时和断线判负的具体计时器实现。
10. 服务器部署、房间隔离、鉴权和高级防作弊策略。

### 9.1 已确定的第一阶段规则

进入第一阶段编码时，采用以下默认规则：

- 网络方案：Photon Fusion。
- 服务器形态：Unity Headless Dedicated Server。
- 权威模拟：服务器运行唯一 `BattleSession`。
- 输入提前量：初始使用 3 Tick，后续通过测试调整。
- 输入缺失：一次短暂沿用连续移动输入；攻击和替身等一次性输入不重复；连续缺失后使用空输入。
- 战斗输入和状态同步：使用 Fusion 的 Tick 机制，不为每个战斗 Tick 另写一套自定义 TCP 可靠消息。
- Ready：双方准备阶段默认等待 15 秒，超时取消本场战斗，不判胜负。
- 战斗中断线：服务器继续推进战斗，断线方不再产生有效输入；默认等待 10 秒，仍未恢复则断线方判负。
- 双方同时断线：如果战斗结果尚未确定，初版直接结束本场，不计胜负。
- 结果确认：服务器发送最终结果后等待客户端确认 5 秒，超时后结束网络战斗会话。
- 重连 UI 和完整重连流程：第一阶段暂不实现。

这些规则足以开始第一条联网验证链路。部署、鉴权、高级防作弊和完整重连可以在基础链路跑通后继续细化，但服务器仍必须保留最低限度的身份、房间和断线超时校验。

## 10. 第一阶段实施顺序

第一步不是单独“打开” Headless Server。Headless Server 是后续从 Unity 项目构建出来的服务器程序，必须先安装并配置 Fusion：

### 10.1 当前项目状态

- Unity 版本为 `2022.3.41f1c1`。
- 当前 `Packages/manifest.json` 尚未安装 Fusion。
- `D:\game explore\server\GameServer` 是独立的 `.NET 8 + TCP` 服务，当前负责登录和匹配。
- Unity 客户端当前使用自定义 `NetworkManager` 连接现有 GameServer，尚未接入 Fusion Runner。

1. 注册 Photon 账号并创建 Fusion AppId。
2. 将与当前 Unity 版本兼容的 Fusion SDK 安装到 Unity 项目。
3. 在项目中配置 Fusion AppId，确认客户端可以启动 Fusion Runner。
4. 先用两个 Unity 客户端验证能够创建/加入同一个 Fusion Session。
5. 再从同一个 Unity 项目构建 Headless Server，并让它以 `Server` 模式创建 Session。
6. 最后把 `BattleSession` 接到 Headless Server，把客户端输入和状态快照接入 Fusion。

第一条验证不包含完整战斗规则，目标只是：

```text
Headless Server 启动
    -> Fusion Session 创建
    -> 两个客户端加入
    -> 客户端能发送一个 Tick 的输入
    -> 服务器能收到并回传一个带 ServerTick 的状态
```

这样可以先确认 Fusion、客户端和 Headless Server 的连接关系，再接入现有战斗逻辑，避免把网络连接问题和战斗同步问题混在一起。
