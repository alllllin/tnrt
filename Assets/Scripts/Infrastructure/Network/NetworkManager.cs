using System;
using Infrastructure.Network.Core;
using Infrastructure.Network.Transport;
using Infrastructure.Common;
using System.Collections.Generic;

namespace Infrastructure.Network {
/// <summary>
/// 网络模块统一门面管理类
/// 封装底层传输、拆包、分发全流程，对外提供简洁统一的通信接口
/// </summary>
public class NetworkManager {

    // 单例实例
    public static NetworkManager Instance {
        get;
    } = new NetworkManager();

    // 传输层接口
    private INetTransport _transport;
    // 接收拆包缓冲区
    private ByteBuffer _receiveBuffer;
    // 消息分发器
    private MessageDispatcher _dispatcher;
    // 接收数据队列（子线程写入，主线程读取）
    private readonly Queue<byte[]> _receiveQueue = new Queue<byte[]>();
// 队列锁
    private readonly object _queueLock = new object();
    /// <summary>
    /// 网络事件类型
    /// </summary>
    private enum NetEventType {
        Connected,
        ConnectFailed,
        Disconnected
    }

    /// <summary>
    /// 网络事件数据
    /// </summary>
    private struct NetEvent {
        public NetEventType Type;
        public string Reason;

        public NetEvent(NetEventType type, string reason) {
            Type = type;
            Reason = reason;
        }
    }
    // 生命周期事件队列（子线程写入，主线程读取）
    private readonly Queue<NetEvent> _eventQueue = new Queue<NetEvent>();
// 事件队列锁
    private readonly object _eventQueueLock = new object();
    // 是否已销毁（状态标记，关闸门用）
    private volatile bool _isDestroyed = false;
// 销毁锁，保证 Destroy 单线程执行、幂等
    private readonly object _destroyLock = new object();
    // 私有构造，保证单例
    private NetworkManager() { }//？为什么这里单例模式用私有构造能保证？
    #region 初始化与生命周期
/// <summary>
/// 初始化网络模块，注入传输层实现
/// </summary>
/// <param name="transport">具体传输层实现</param>
    internal void Init(INetTransport transport, string serverIp, int serverPort){
        // 防御性兜底：已初始化则先销毁旧资源
        if (_transport != null) {
            Destroy();
        }

        // 重置销毁标记，开启新生命周期
        _isDestroyed = false;

        _transport = transport;
        _transport.Init(serverIp, serverPort);
        _receiveBuffer = new ByteBuffer();
        _dispatcher = new MessageDispatcher();

        // 订阅传输层事件
        _transport.OnDataReceived += OnReceiveData;
        _transport.OnConnected += OnConnected;
        _transport.OnDisconnected += OnDisconnected;
        _transport.OnConnectFailed += OnConnectFailed;
    }

/// <summary>
/// 发起连接
/// </summary>
/// <param name="ip">服务器地址</param>
/// <param name="port">服务器端口</param>
    public void Connect() {
        if (_isDestroyed || _transport == null) return;
        _transport?.Connect();
    }

/// <summary>
/// 断开连接
/// </summary>
    public void Disconnect() {
        _transport?.Disconnect();
    }

/// <summary>
/// 传输层连接成功回调（子线程触发）
/// </summary>
    private void OnConnected() {
        if (_isDestroyed) return;
        lock (_eventQueueLock) {
            _eventQueue.Enqueue(new NetEvent(NetEventType.Connected, string.Empty));
        }
    }
/// <summary>
/// 传输层连接失败回调（子线程触发）
/// </summary>
    private void OnConnectFailed(string reason) {
        if (_isDestroyed) return;
        lock (_eventQueueLock) {
            _eventQueue.Enqueue(new NetEvent(NetEventType.ConnectFailed, reason));
        }
    }
/// <summary>
/// 传输层连接断开回调（子线程触发）
/// </summary>
    private void OnDisconnected(string reason) {
        if (_isDestroyed) return;
        lock (_eventQueueLock) {
            _eventQueue.Enqueue(new NetEvent(NetEventType.Disconnected, reason));
        }
    }

/// <summary>
/// 连接成功事件
/// </summary>
    public event Action OnConnectedEvent;

/// <summary>
/// 连接断开事件
/// </summary>
    public event Action<string> OnDisconnectedEvent;
    public event Action<string> OnConnectFailedEvent;
    #endregion

    /// <summary>
    /// 当前网络是否已连接
    /// </summary>
    public bool IsConnected {
        get {
            if (_isDestroyed || _transport == null) return false;
            return _transport.IsConnected;
        }
    }
    #region 消息发送
/// <summary>
/// 发送一条网络消息
/// </summary>
/// <param name="msgId">消息ID</param>
/// <param name="bodyData">消息体字节数据</param>
    public void SendMessage(ushort msgId, byte[] bodyData) {
        if (_isDestroyed || _transport == null) 
            return;

        int bodyLength = bodyData?.Length ?? 0;
        int totalLength = MessageDefine.HeaderTotalLength + bodyLength;
        byte[] sendData = new byte[totalLength];

        // 1. 写入消息ID（2字节）
        MessageSerializer.WriteUInt16(sendData, MessageDefine.MsgIdOffset, msgId);
        MessageSerializer.WriteInt32(sendData, MessageDefine.BodyLengthOffset, bodyLength);

        // 3. 写入消息体
        if (bodyLength > 0) {
            Array.Copy(bodyData, 0, sendData, MessageDefine.HeaderTotalLength, bodyLength);
        }
        LogUtils.Info("这下真发了");
        // 4. 交给传输层发送
        _transport.Send(sendData);
    }
    #endregion
    #region 接收与拆包分发
// 传输层原始数据接收回调
// 传输层原始数据接收回调（子线程执行）
    private void OnReceiveData(byte[] data) {
        if (data == null || data.Length == 0 || _isDestroyed)
            return;

        LogUtils.Info($"[NetTrace] NetworkManager收到 {data.Length} 字节并入队");

        // 仅入队，锁持有时间极短
        lock (_queueLock) {
            _receiveQueue.Enqueue(data);
        }
    }
/// <summary>
/// 主线程驱动方法，需在Unity Update中每帧调用
/// 负责拆包与消息分发，保证所有业务回调在主线程执行
/// </summary>
    public void Update() {
        if (_receiveBuffer == null || _dispatcher == null || _isDestroyed)
            return;

        // 1. 批量取出所有生命周期事件（锁内仅操作队列）
        List<NetEvent> events = new List<NetEvent>();
        lock (_eventQueueLock) {
            while (_eventQueue.Count > 0) {
                events.Add(_eventQueue.Dequeue());
            }
        }

        // 锁外处理事件分发（全程主线程，不持有锁，不阻塞子线程）
        foreach (NetEvent evt in events) {
            switch (evt.Type) {
                case NetEventType.Connected:
                    _receiveBuffer.Clear();
                    OnConnectedEvent?.Invoke();
                    break;
                case NetEventType.ConnectFailed:
                    OnConnectFailedEvent?.Invoke(evt.Reason);
                    break;
                case NetEventType.Disconnected:
                    OnDisconnectedEvent?.Invoke(evt.Reason);
                    break;
            }
        }

        lock (_queueLock) {
            while (_receiveQueue.Count > 0) {
                byte[] data = _receiveQueue.Dequeue();
                _receiveBuffer.WriteBytes(data);
            }
        }

        // 2. 循环拆包分发（全程主线程，无任何并发）
        while (_receiveBuffer.TryReadMessage(out var header, out var bodyData)) {
            LogUtils.Info($"[NetTrace] 拆包完成 MsgId={header.MsgId}, BodyLength={header.BodyLength}");
            _dispatcher.Dispatch(header, bodyData);
        }
    }
    #endregion
    #region 消息监听
/// <summary>
/// 注册指定消息ID的监听回调
/// </summary>
/// <param name="msgId">消息ID</param>
/// <param name="callback">消息处理回调</param>
    public void AddMessageListener(ushort msgId, Action<byte[]> callback) {
        _dispatcher?.AddListener(msgId, callback);
    }

/// <summary>
/// 移除指定消息ID的监听回调
/// </summary>
/// <param name="msgId">消息ID</param>
/// <param name="callback">待移除的回调</param>
    public void RemoveMessageListener(ushort msgId, Action<byte[]> callback) {
        _dispatcher?.RemoveListener(msgId, callback);
    }
    #endregion
    /// <summary>
/// 彻底销毁网络模块，释放所有资源，销毁后必须重新Init才能使用
/// </summary>
/// <summary>
/// 彻底销毁网络模块，释放所有资源，幂等调用安全
/// 销毁后必须重新 Init 才能再次使用
/// </summary>
    public void Destroy() {
        lock (_destroyLock) {
            // 1. 幂等校验：已销毁直接返回
            if (_isDestroyed)
                return;

            // 2. 先标记销毁状态，关闸门，所有新操作立刻停止
            _isDestroyed = true;
        }

        // 3. 主动断开网络链路（关闭Socket，终止底层IO）
        _transport?.Disconnect();

        // 4. 注销所有传输层事件订阅，彻底解除委托引用
        if (_transport != null) {
            _transport.OnDataReceived -= OnReceiveData;
            _transport.OnConnected -= OnConnected;
            _transport.OnConnectFailed -= OnConnectFailed;
            _transport.OnDisconnected -= OnDisconnected;
        }

        // 5. 线程安全清理所有队列（加对应锁）
        lock (_eventQueueLock) {
            _eventQueue.Clear();
        }
        lock (_queueLock) {
            _receiveQueue.Clear();
        }

        // 6. 清理核心层资源
        _receiveBuffer?.Clear();
        _dispatcher?.ClearAllCallbacks();

        // 7. 置空所有引用，辅助 GC 回收
        _transport = null;
        _receiveBuffer = null;
        _dispatcher = null;
    }
#region 编辑器调试专用
#if UNITY_EDITOR
    /// <summary>
    /// 【编辑器调试专用】获取内部传输层实例
    /// 仅用于本地联调、协议测试，禁止业务层直接调用
    /// </summary>
    internal INetTransport GetTransport()
    {
        return _transport;
    }
#endif
#endregion
}
}
