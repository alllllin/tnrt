# Mission: Tnaruto 的 Photon Fusion 状态同步

## Why
我要能在 Tnaruto 项目中独立理解、修改和新增与现有战斗同步同等复杂度的 Photon Fusion 状态同步代码，而不是只会照抄 API。目标是能安全地扩展服务器权威的联网战斗。

## Success looks like
- 能画出本项目从本地输入到服务器模拟、再到客户端表现的完整数据流，并解释每个环节的职责。
- 能独立新增一个战斗状态字段或一个受验证的客户端请求，并正确选择 `[Networked]`、`INetworkInput` 或 RPC。
- 能写出与 `BattleFusionStateObject` 同等级别的 NetworkBehaviour、网络结构体、服务器写入和客户端消费代码，并验证双客户端结果一致。

## Constraints
- 教学以项目当前安装的 Photon Fusion 1.1.0 和现有服务器权威战斗架构为准。
- 所有学习材料只写入 `PhotonFusion状态同步学习/`，不改动现有游戏源码或已有文档。
- 每次只学习一个可练习、可验证的小主题；示例优先映射到当前战斗代码。

## Out of scope
- 现在不学习 Photon Fusion 2 的新 API、Host 模式的完整设计、客户端预测/回滚重模拟、AOI 优化、Host Migration 或通用 Photon 服务端运维。

