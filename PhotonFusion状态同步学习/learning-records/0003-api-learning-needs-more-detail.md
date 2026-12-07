# 已完成概念 API 课，但需要逐行教学

用户能够为“服务器生成网络宝箱”选择 NetworkRunner、NetworkObject Prefab、NetworkBehaviour、[Networked] 状态和 RPC，并理解服务器最终写入状态。但用户指出上一课只列出了 API 名称和简短代码，未解释参数、调用端、执行端、返回值和权限边界；因此后续课程必须以一个完整的小功能为载体，逐行解释代码和 API，而不是继续做名词概览。

## Evidence

用户正确描述了启动 Runner、Spawn Prefab、NetworkObject、NetworkBehaviour、Networked 状态和离散请求，并主动反馈 API 参数与代码解释不足。

## Implications

下一课先深挖 StartGame、StartGameArgs、Spawn、NetworkBehaviour、RPC Attribute 和 RpcInfo；暂缓进入更复杂的 INetworkStruct 和状态压缩。
