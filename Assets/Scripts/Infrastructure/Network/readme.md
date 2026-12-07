# networkmanager
# 已解决
问题 1：线程安全缺失——数据接收与拆包并发
现状：
OnReceiveData 由传输层事件触发（很可能在后台线程），直接调用 _receiveBuffer.WriteBytes。
Update 在主线程调用 TryReadMessage 循环拆包。
ByteBuffer 内部无锁，两线程同时读写 _buffer、_readIndex、_writeIndex，必然竞态。

风险：数据损坏、拆出错误的消息长度，甚至越界崩溃。


# 已解决
问题 2：连接事件回调线程不确定
现状：
OnConnected() 和 OnDisconnected() 直接从传输层事件触发，如果底层在后台线程回调，则 OnConnectedEvent、OnDisconnectedEvent 的订阅者也在后台线程执行，Unity 下操作 UI/GameObject 会报错。

风险：跨线程调用 Unity API，导致异常。

# 已解决
问题 3：缺少 IsConnected 属性，接口契约未实现
设计文档要求提供 bool IsConnected { get; }，但代码中没有。
可以基于传输层的状态来暴露，或者在内部维护一个 _isConnected 标志，在 OnConnected/OnDisconnected 里设置。

# 已解决
问题 4：缺少 OnConnectFailed 事件
INetTransport 接口有 OnConnectFailed 事件，NetworkManager 未转发。
# 错误使用才会触发的健壮性问题，推后处理
问题 5：Init 可被多次调用，旧资源未清理
如果两次调用 Init，旧的 _receiveBuffer、_dispatcher 被丢弃但没有清理，且传输层事件会重复订阅（若未先取消旧订阅），导致内存泄漏和事件重复触发。

# 设计如此，可能有缺陷？但无感知。或许是优点？因断线重连后不需要重新订阅。
问题 6：Disconnect 未取消传输层事件订阅
主动断开后，如果底层传输层仍然存活（例如池化重用），其事件仍会触发，可能导致收到旧数据或重复的连接状态变化。

# 暂不优化
问题 7：Update 中全量消费所有消息可能造成卡帧
csharp
while (_receiveBuffer.TryReadMessage(...)) { _dispatcher.Dispatch(...); }
如果一帧内积压了大量消息（例如刚进入某个界面，服务器批量推送），While 循环会一次性触发所有回调。若回调中有重操作，会卡住主线程。

# 需实现Destroy 
销毁逻辑解决的是「资源释放、生命周期收尾」问题，不影响正常收发主流程：
Demo 阶段网络模块全局只初始化一次，和游戏进程同生命周期，不会频繁销毁重建，「多次 Init 泄漏」的前提不存在。
程序退出、Unity 编辑器停止运行时，操作系统会强制回收所有 Socket、线程、内存资源，不会出现持续性的资源泄漏。
唯一的影响是理论上存在委托引用泄漏，但 Demo 短时间运行完全感知不到，不会引发崩溃、功能异常。
它属于「工程规范与长期运行健壮性」范畴，不是「不修就跑不通」的功能性 Bug，所以优先级排在 P0 级线程安全、接口对齐之后。

# tcptransport.cs
# 已解决
问题 1：_receiveBuffer 的竞态访问（可能导致 NullReferenceException）
根因：
_receiveBuffer 在 OnConnectCallback（IOCP 线程）中被创建并用于异步接收，在 HandleDisconnect（可能由主线程调用）中被置为 null。两个线程同时访问该字段，没有保护。


# 已解决
问题 2：连接失败时 Socket 未关闭，造成资源泄漏
场景：

BeginConnect 直接抛出异常（例如 IP 格式错误）：_socket 已创建但未关闭。

OnConnectCallback 中 EndConnect 抛出异常：同样未关闭 _socket。

当前只是重置状态，_socket 对象被丢弃，最终靠 GC 回收，但底层句柄可能不会立即释放。

问题 3：Send 方法同步阻塞，可能卡住主线程
_socket.Send 是同步调用，若网络拥塞或 TCP 发送缓冲区满，会阻塞调用线程。
如果 NetworkManager.SendMessage 在主线程调用，将直接卡顿游戏。
当前定位：Demo 阶段可接受，但必须记录为已知风险，后续应改为异步发送（BeginSend）。


问题 5：HandleDisconnect 可能被递归触发
ReceiveCallback 异常时调用 HandleDisconnect，而 HandleDisconnect 内关闭 Socket 又可能触发另一个已挂起的异步回调异常，再次进入 HandleDisconnect。
虽然后续调用会因状态检查而直接返回，但期间可能产生不必要的异常日志和逻辑重复。
当前级别：低风险，但建议在 HandleDisconnect 入口加一个“是否正在断开”的标志位，避免重入