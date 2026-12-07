using System;
using System.Net;
using System.Net.Sockets;
using Infrastructure.Common;
namespace Infrastructure.Network.Transport {
/// <summary>
/// 原生Socket TCP长连接传输实现
/// 严格遵循INetTransport接口契约，提供真实网络环境的字节流收发能力
/// </summary>
internal class TcpTransport : INetTransport {
    #region 连接状态枚举
    /// <summary>
    /// 连接状态枚举
    /// </summary>
    private enum ConnectState {
        Disconnected,  // 未连接/已断开
        Connecting,    // 连接中
        Connected,     // 已连接
        Disconnecting  // 断开中
    }
    #endregion

    #region 内部核心字段
    // 底层Socket实例
    private Socket _socket;
    // 服务器地址
    private string _serverIp;
    // 服务器端口
    private int _serverPort;
    // 当前连接状态
    private ConnectState _state = ConnectState.Disconnected;
    // 状态锁，保证连接操作原子性
    private readonly object _stateLock = new object();
    // 单次接收临时缓冲区
    private byte[] _receiveBuffer;
    // 默认接收缓冲区大小
    private const int DefaultReceiveBufferSize = 4096;
    #endregion

    #region 接口事件声明
    public event Action OnConnected;
    public event Action<string> OnConnectFailed;
    public event Action<string> OnDisconnected;
    public event Action<byte[]> OnDataReceived;
    #endregion
    #region 初始化与状态查询
/// <summary>
/// 初始化传输层，配置服务器地址与端口
/// </summary>
/// <param name="serverIp">服务器IP地址</param>
/// <param name="serverPort">服务器端口号</param>
    public void Init(string serverIp, int serverPort) {
        _serverIp = serverIp;
        _serverPort = serverPort;
    }

/// <summary>
/// 当前是否处于已连接状态
/// </summary>
    public bool IsConnected {
        get {
            lock (_stateLock) {
                return _state == ConnectState.Connected && _socket != null && _socket.Connected;
            }
        }
    }//这是一个读操作，为什么要加锁？防写操作吗？
    #endregion
    #region 连接逻辑
/// <summary>
/// 异步发起与服务器的连接
/// </summary>
    public void Connect() {
        lock (_stateLock) {
            // 非未连接状态，拒绝重复连接
            if (_state != ConnectState.Disconnected)
                return;

            _state = ConnectState.Connecting;
        }

        try {
            // 创建TCP Socket
            _socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream,
                                 ProtocolType.Tcp);
            // 解析服务器地址
            IPAddress ip = IPAddress.Parse(_serverIp);
            IPEndPoint endPoint = new IPEndPoint(ip, _serverPort);

            // 异步发起连接
            _socket.BeginConnect(endPoint, OnConnectCallback, null);
        } catch (Exception e) {
            lock (_stateLock) {
                CleanupSocketInLock();
                _state = ConnectState.Disconnected;
            }
            OnConnectFailed?.Invoke($"连接发起失败：{e.Message}");
        }
    }

/// <summary>
/// 异步连接结果回调
/// </summary>
    private void OnConnectCallback(IAsyncResult ar) {
        try {
            _socket.EndConnect(ar);

            lock (_stateLock) {
                _state = ConnectState.Connected;
            }

            // 初始化接收缓冲区
            _receiveBuffer = new byte[DefaultReceiveBufferSize];
            // 启动异步接收
            StartReceive();
            // 触发连接成功事件
            OnConnected?.Invoke();
        } catch (Exception e) {
            lock (_stateLock) {
                CleanupSocketInLock();
                _state = ConnectState.Disconnected;
            }
            OnConnectFailed?.Invoke($"连接失败：{e.Message}");
        }
    }
    #endregion
    #region 接收逻辑
/// <summary>
/// 启动一次异步接收
/// </summary>
    private void StartReceive() {
        Socket socketRef;
        byte[] bufferRef;
        // 锁内原子校验状态 + 缓存本地引用
        lock (_stateLock) {
            if (_state != ConnectState.Connected || _socket == null ||
                    _receiveBuffer == null)
                return;

            socketRef = _socket;
            bufferRef = _receiveBuffer;
        }

        try {
            socketRef.BeginReceive(
                bufferRef,
                0,
                bufferRef.Length,
                SocketFlags.None,
                ReceiveCallback,
                null
            );
        } catch (Exception e) {
            HandleDisconnect($"接收异常：{e.Message}");
        }
    }

/// <summary>
/// 异步接收数据回调
/// </summary>
    private void ReceiveCallback(IAsyncResult ar) {
        Socket socketRef;
        byte[] bufferRef;

        // 锁内原子校验状态 + 缓存本地引用
        lock (_stateLock) {
            if (_state != ConnectState.Connected || _socket == null ||
                    _receiveBuffer == null)
                return;

            socketRef = _socket;
            bufferRef = _receiveBuffer;
        }

        try {
            int receivedLength = socketRef.EndReceive(ar);

            // 收到0字节 = 对端正常关闭连接
            if (receivedLength == 0) {
                HandleDisconnect("服务器主动断开连接");
                return;
            }

            // 拷贝有效数据，触发接收事件
            byte[] data = new byte[receivedLength];
            Array.Copy(bufferRef, 0, data, 0, receivedLength);
            LogUtils.Info($"[NetTrace] TCP收到 {receivedLength} 字节: {BitConverter.ToString(data)}");
            OnDataReceived?.Invoke(data);

            // 继续下一次接收
            StartReceive();
        } catch (Exception e) {
            HandleDisconnect($"接收异常断开：{e.Message}");
        }
    }
    #endregion
    #region 发送逻辑
/// <summary>
/// 向服务器发送原始字节数据
/// </summary>
/// <param name="data">完整待发送的字节数组</param>
    public void Send(byte[] data) {
        if (!IsConnected || data == null ||
                data.Length ==
                0)//不应该在连接的时候才能尝试send吗？这里只！isconnected，那万一是在断开连接的状态呢？
            return;

        try {
            LogUtils.Info($"真发了吗？{IsConnected}");
            _socket.Send(data, 0, data.Length, SocketFlags.None);
        } catch (Exception e) {
            HandleDisconnect($"发送异常断开：{e.Message}");
        }
    }
    #endregion
    #region 断开与资源清理
/// <summary>
/// 主动断开当前连接
/// </summary>
    public void Disconnect() {
        HandleDisconnect("主动断开连接");
    }

/// <summary>
/// 统一断开处理方法
/// 所有断开场景（主动/被动/异常）都走此方法收敛
/// </summary>
/// <param name="reason">断开原因</param>
    private void HandleDisconnect(string reason) {
        lock (_stateLock) {
            if (_state == ConnectState.Disconnected)
                return;

            _state = ConnectState.Disconnecting;

            // 关闭并释放Socket
            CleanupSocketInLock();
            _receiveBuffer = null;
            _state = ConnectState.Disconnected;
        }

        // 触发断开事件
        OnDisconnected?.Invoke(reason);
    }
    #endregion
    /// <summary>
/// 锁内清理 Socket 资源（必须在 _stateLock 保护下调用）
/// </summary>
    private void CleanupSocketInLock() {
        if (_socket == null)
            return;

        try {
            if (_socket.Connected) {
                _socket.Shutdown(SocketShutdown.Both);
            }
            _socket.Close();
        } catch {
            // 关闭异常忽略，保证流程不中断
        } finally {
            _socket = null;
        }
    }
}
}
