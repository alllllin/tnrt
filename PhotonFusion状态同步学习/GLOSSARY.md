# Tnaruto Photon Fusion 状态同步 Glossary

本表只记录已经通过练习确认掌握的术语。

## Fusion 核心

**Session**：
由 Fusion 管理的网络会话和共享网络世界，通常通过 `SessionName` 创建或加入；在本学习空间中，它不是需要继承的脚本基类。

**NetworkRunner**：
本地 Fusion 网络运行时，负责启动会话、推进模拟 tick、生成网络对象、处理连接并关闭网络。

**NetworkObject**：
具有 Fusion 网络身份的对象容器，通常作为 Prefab 组件存在，并由 `NetworkRunner.Spawn` 生成到网络世界。

**NetworkBehaviour**：
挂载在 `NetworkObject` 上的网络行为脚本基类；可声明 `[Networked]` 状态、RPC 并参与 `FixedUpdateNetwork`。

**SimulationBehaviour**：
参与 `NetworkRunner` 模拟生命周期的行为基类，但不要求自身代表一个可复制的 `NetworkObject`。

**网络输入（Network Input）**：
客户端按网络 tick 提交的玩家意图数据；它不是服务器已经确认的最终状态。

**网络状态（Networked State）**：
由拥有 State Authority 的模拟写入、并由 Fusion 复制给其他端的当前权威事实。

**RPC**：
通过 Fusion 发送的一次性方法调用，用于请求或通知；接收端仍必须验证请求，RPC 本身不是持久状态。

**State Authority**：
对某个 `NetworkObject` 的最终网络状态拥有写入和决定权的一方；本项目的 Server 模式下通常是服务器。

**Input Authority**：
被指定为某个 `NetworkObject` 输入来源的一方；它可以提交输入，但不因此获得修改最终状态的权力。

## Tnaruto 项目术语

**BattleFusionInput**：
Tnaruto 把 `BattleInput` 适配为 Fusion `INetworkInput` 的项目结构体，不是 Fusion 自带类型。

**BattleFusionStateObject**：
Tnaruto 自定义的 `NetworkBehaviour`，用 Fusion 的 `[Networked]` 和 RPC API 承载战斗快照与准备/结算确认。
