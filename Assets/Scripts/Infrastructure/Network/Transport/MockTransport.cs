using System;
using System.Threading.Tasks;

namespace Infrastructure.Network.Transport {
/// <summary>
/// 本地模拟传输实现
/// 纯内存模拟网络通信，不连接真实服务端，行为与真实TCP完全对齐
/// </summary>
///
///
/// 当前总是成功，未来可以加入随机失败或按配置失败，便于测试重连逻辑。
internal class MockTransport : INetTransport {
    // 状态锁（轻量，仅保护状态变更）
    private readonly object _stateLock = new object();
    // 标记状态，保证内存可见性
    private volatile bool _isConnected;
    private volatile bool _isConnecting;

    // 服务器配置缓存
    private string _serverIp;
    private int _serverPort;

    // 模拟网络延迟（毫秒），对齐真实网络的异步耗时
    private const int SimulateDelayMs = 200;
    #region 接口契约事件
    /// <summary>
    /// 连接成功建立时触发
    /// </summary>

    public bool IsConnected => _isConnected;
    public event Action OnConnected;

    /// <summary>
    /// 连接建立失败时触发，携带失败原因
    /// </summary>
    public event Action<string> OnConnectFailed;

    /// <summary>
    /// 连接断开时触发（主动/被动断开均触发），携带断开原因
    /// </summary>
    public event Action<string> OnDisconnected;

    /// <summary>
    /// 收到原始字节数据时触发
    /// </summary>
    public event Action<byte[]> OnDataReceived;
    #endregion
    #region 生命周期方法
/// <summary>
/// 初始化传输层，保存服务器配置
/// </summary>
/// <param name="serverIp">服务器IP地址</param>
/// <param name="serverPort">服务器端口号</param>
    public void Init(string serverIp, int serverPort) {
        _serverIp = serverIp;
        _serverPort = serverPort;
    }

/// <summary>
/// 主动断开连接，重置内部状态
/// </summary>
    public void Disconnect() {
        lock (_stateLock) {
            if (!_isConnected && !_isConnecting)
                return;

            // 重置所有状态，直接打断正在进行的连接
            _isConnected = false;
            _isConnecting = false;
        }

        OnDisconnected?.Invoke("主动断开连接");
    }
    #endregion
/// <summary>
/// 异步发起模拟连接
/// 连接结果通过事件通知，默认模拟连接成功
/// </summary>
    public void Connect() {
        lock (_stateLock) {
            // 重复连接防御，锁内原子判断
            if (_isConnected || _isConnecting)
                return;

            _isConnecting = true;
        }

        // 子线程模拟异步IO
        Task.Run(async () => {
            await Task.Delay(SimulateDelayMs);

            lock (_stateLock) {
                // 二次校验：延迟期间可能已经断开了，状态变了就直接终止
                if (!_isConnecting)
                    return;

                _isConnecting = false;
                _isConnected = true;
            }

            OnConnected?.Invoke();
        });
    }
    #region 数据收发方法
/// <summary>
/// 发送原始字节数据
/// 模拟网络延迟后原样回显，用于验证收发链路
/// </summary>
/// <param name="data">待发送字节数组</param>
    public void Send(byte[] data) {
        // 快速前置校验，volatile 保证读到最新状态
        if (!_isConnected || data == null || data.Length == 0)
            return;

        Task.Run(async () => {
            await Task.Delay(SimulateDelayMs);

            // 二次校验：延迟期间可能断开了，就不再触发数据事件
            if (!_isConnected)
                return;

            OnDataReceived?.Invoke(data);
        });
    }
    #endregion
/// <summary>
/// 手动模拟服务端下行推送
/// 专供测试调试使用，模拟服务端主动向客户端推送数据
/// </summary>
/// <param name="data">待推送的原始字节数据</param>
    public void MockReceive(byte[] data) {
        if (!_isConnected || data == null || data.Length == 0)
            return;

        Task.Run(() => {
            if (!_isConnected) return;
            OnDataReceived?.Invoke(data);
        });
    }
}
}