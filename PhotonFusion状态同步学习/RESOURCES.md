# Tnaruto Photon Fusion 状态同步 Resources

## Knowledge

- [Photon Fusion 1 Manual](https://doc.photonengine.com/fusion/v1)
  与项目安装的 Fusion 1.x 同代的官方总入口。用于核对 `NetworkRunner`、网络对象、模拟和状态复制的语义。
- [Photon Fusion 1: Networked State](https://doc.photonengine.com/fusion/v1/manual/networked-attributes)
  官方 `[Networked]` 属性和网络化字段说明。用于决定一个状态是否应进入快照。
- [Photon Fusion 1: RPCs](https://doc.photonengine.com/fusion/v1/manual/rpc)
  官方 RPC 来源、目标与可靠通道说明。用于处理 Ready、确认等离散请求。
- [Photon Fusion 1: Input](https://doc.photonengine.com/fusion/v1/manual/network-input)
  官方 `INetworkInput`、`OnInput` 与服务器读取输入说明。用于检查输入采集和权威消费边界。
- [Photon Fusion 1 API XML（本仓库）](../Assets/Photon/Fusion/Assemblies/Fusion.Runtime.xml)
  项目实际随插件安装的 API 注释。用于在官方网页和项目版本不完全对应时，以本地 1.1.0 API 为准。

## Wisdom (Communities)

- [Photon Engine Discord](https://discord.gg/photonengine)
  官方社区。用于提交最小复现项目、确认 Fusion 1.x 特定运行时行为。
- [Photon Engine Forum](https://forum.photonengine.com/)
  官方论坛归档与问答。用于搜索已有的同步、权限和 RPC 排错案例。

## Gaps

- 尚未确认本地 Fusion 1.1.0 与当前官方文档之间的逐项 API 差异；每次落到代码时都应交叉核对本仓库 API XML 与编译结果。

