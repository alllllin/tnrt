ByteBuffer 代码问题记录
【必须在开发阶段解决】线程安全问题
问题描述：ByteBuffer 内部未加锁。实际运行时，网络线程调用 WriteBytes（写 _buffer 和 _writeIndex），主线程调用 TryReadMessage（读 _buffer 和 _readIndex）。两个线程并发操作，会产生数据竞态，可能导致数据损坏或越界崩溃。

解决方案：ByteBuffer 本身不负责线程安全，由调用方（TcpTransport 或 NetworkManager）使用 lock 保护所有对其的读写操作。在 ByteBuffer 的类注释中明确标注“非线程安全，需外部同步”。

【低优先级，联调时处理】防御性校验缺失
1. bodyLength 合法性校验缺失

消息体长度可能因对端异常或数据损坏而出现负数或超大值

无校验时，new byte[bodyLength] 会直接导致崩溃或内存溢出

联调时补上：bodyLength < 0 || bodyLength > MaxBodyLength 的检查，异常时清空缓冲区并断开连接

2. 扩容容量可能溢出

若 needSize 异常大，newCapacity *= 2 循环可能超出 int.MaxValue 导致溢出

联调时补上扩容上限检查

【无需处理】低优先级优化项
1. 压缩时的空拷贝优化

当 ReadableBytes == 0 时，压缩逻辑仍会执行 Array.Copy（拷贝 0 字节），虽无副作用但多余

可加 if (readable > 0) 判断，不改也无妨


# 注
本项目是个人demo的制作项目，最初最重要的核心要求是尽快跑通完整链路，所以非核心过于边界过于特殊的问题不会立即优化，因本项目并不会作为商品上线或者被其他人攻击。
最高优先级是展示。






# dispatcher
问题 1：遍历回调列表时的集合修改风险（主要问题）
csharp
for (int i = 0; i < listenerList.Count; i++) {
    listenerList[i]?.Invoke(bodyData);
}
风险场景：如果某个回调内部调用了 RemoveListener（比如业务层在收到消息后立刻注销监听），会导致 listenerList 在遍历过程中被修改，可能引发：

跳过下一个回调

索引越界

触发概率：不低。业务模块在收到特定消息后注销监听是很常见的操作（例如登录成功后注销登录消息监听）。

修复方向：遍历前拷贝一份列表，或使用倒序遍历配合索引删除。最简单的做法：

csharp
var callbacks = listenerList.ToArray(); // 拷贝一份再遍历
for (int i = 0; i < callbacks.Length; i++) {
    callbacks[i]?.Invoke(bodyData);
}
# 不着急，小优化太密集
问题 2：Dispatch 传入的 MessageHeader 可能存在冗余依赖
Dispatch(MessageHeader header, byte[] bodyData) 实际只用到了 header.MsgId，却把整个 MessageHeader 传进来。这会让调用方（NetworkManager 或 TcpTransport）需要额外构造 MessageHeader 来填充无关字段（BodyLength），增加不必要的耦合。

建议：将参数改为 Dispatch(ushort msgId, byte[] bodyData)，只取需要的信息。MessageHeader 让它在 ByteBuffer.TryReadMessage 里作为输出产物即可，MessageDispatcher 不依赖它。

问题 3：空引用防御不一致
AddListener 和 RemoveListener 对 callback == null 做了防御，这是好的。

但 Dispatch 里用 listenerList[i]?.Invoke(bodyData) 进行了空检查，实际上 AddListener 已经阻止了 null 回调加入列表，这个空检查是多余的。但反过来想，如果有人通过其他方式（反射、序列化）修改了内部状态，这个 ? 能防崩溃。不过更重要的：它对 bodyData 没有空引用检查。虽然协议保证至少收到一个空消息体是合法的，但调用方可能传 null。

建议：Dispatch 中对 bodyData 要么加 ?? Array.Empty<byte>() 防御，要么在注释里明确约定 bodyData 绝不可能是 null。

问题 4：Contains 去重检查的性能隐患
csharp
if (!listenerList.Contains(callback)) {
    listenerList.Add(callback);
}
List<Action<byte[]>>.Contains 对委托进行引用比较，复杂度 O(n)。在 Demo 阶段完全不是问题，但如果未来某个消息 ID 注册了数百个回调（不太可能，但作为知识储备），这里会有一点点性能开销。建议改用 HashSet<Action<byte[]>> 代替 List 来管理回调，既能去重又能 O(1) 移除。

当前阶段无需修改，记录即可。

# 已解决
问题 5：缺少批量清理能力
MessageDispatcher 提供了 AddListener 和 RemoveListener，但没有 Clear() 或 ClearAll() 方法。在以下场景会需要：

网络断开时，NetworkManager 需要重置所有监听

单元测试 teardown 阶段清理状态

建议：增加一个 Clear() 方法，清空 _msgListeners 字典。

问题 6（重新确认）：线程安全？
你之前提到网络层会在主线程统一回调。如果 AddListener、RemoveListener 和 Dispatch 全部在主线程执行（Unity Update 内），则 MessageDispatcher 不存在线程安全问题，无需加锁。

如果未来 AddListener 可能在初始化时异步调用（不太可能），才需要考虑。当前阶段无需处理。


