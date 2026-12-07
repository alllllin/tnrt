# 已理解 Fusion 基础骨架与 Session 边界

用户能够描述 NetworkRunner 负责启动、加入会话并推进 tick，NetworkObject 是可被 Fusion 识别的网络对象容器，NetworkBehaviour 挂载在 NetworkObject 上参与网络模拟，服务器权威端写入网络状态。用户同时明确指出目前只达到“知道概念”的水平，尚未掌握内部逻辑和常用 API，因此后续教学需要从核心 API 和可运行的小型模式开始，而不是继续停留在项目数据流复述。

## Evidence

用户完成第二课复述，并主动提出 Session 不是基类但不理解其意义，以及希望学习具体方法、字段和 API。

## Implications

下一阶段先学习 StartGame、Spawn、NetworkBehaviour、FixedUpdateNetwork、权限属性和状态字段；之后再分别深入输入、状态和 RPC。
