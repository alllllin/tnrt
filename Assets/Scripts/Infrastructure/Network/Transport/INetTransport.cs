using System;

namespace Infrastructure.Network.Transport
{
    /// <summary>
    /// 网络传输层抽象接口
    /// 定义所有传输实现的统一契约，屏蔽底层传输协议差异
    /// </summary>
    internal interface INetTransport
    {
        /// <summary>
        /// 当前是否处于已连接状态
        /// </summary>
        bool IsConnected { get; }
        /// <summary>
        /// 
        /// 初始化传输层，配置服务器地址与端口
        /// </summary>
        /// <param name="serverIp">服务器IP地址</param>
        /// <param name="serverPort">服务器端口号</param>
        void Init(string serverIp, int serverPort);

        /// <summary>
        /// 异步发起与服务器的连接
        /// 连接结果通过 <see cref="OnConnected"/> 或 <see cref="OnConnectFailed"/> 事件通知
        /// </summary>
        void Connect();

        /// <summary>
        /// 主动断开当前连接，释放底层Socket与缓冲区资源
        /// 断开完成后触发 <see cref="OnDisconnected"/> 事件
        /// </summary>
        void Disconnect();

        /// <summary>
        /// 向服务器发送原始字节数据
        /// 未连接状态下调用将被忽略并输出警告日志
        /// </summary>
        /// <param name="data">完整待发送的字节数组</param>
        void Send(byte[] data);

        /// <summary>
        /// 连接成功建立时触发
        /// </summary>
        event Action OnConnected;

        /// <summary>
        /// 连接建立失败时触发
        /// </summary>
        /// <param name="reason">连接失败的原因描述</param>
        event Action<string> OnConnectFailed;

        /// <summary>
        /// 连接断开时触发（主动断开、被动掉线均会触发）
        /// </summary>
        /// <param name="reason">连接断开的原因描述</param>
        event Action<string> OnDisconnected;

        /// <summary>
        /// 收到服务器返回的原始字节数据时触发
        /// </summary>
        /// <param name="data">收到的原始字节数组</param>
        event Action<byte[]> OnDataReceived;
    }
}