# 已理解三种网络数据通道

用户能够正确描述当前项目中 `INetworkInput`、`OnInput`、服务器 `TryGetInputForPlayer`、`WriteSnapshot`、客户端 `ReadSnapshot`、`[Networked]` 和 RPC 的关系，并指出“投降”这类请求可以按输入或离散 RPC 设计，但最终结果必须成为权威状态。下一步应把 Fusion 原生概念与 Tnaruto 自定义适配层明确分离。

## Evidence

用户主动复述了完整数据流，并质疑项目代码与 Fusion 概念的边界，说明已达到从代码识别概念的水平。
