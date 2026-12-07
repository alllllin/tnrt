namespace Infrastructure.Network.Core
{
    /// <summary>
    /// 网络模块全局通信契约定义
    /// 统一消息格式、消息ID分配规则、常量标准，全模块唯一契约来源
    /// </summary>
    internal static class MessageDefine
    {
        #region 消息格式常量
/// <summary>
/// 消息ID字段长度（字节）
/// </summary>
public const int MsgIdLength = 2;
/// <summary>
/// 单条消息最大体长度（字节），超过视为非法数据
/// </summary>
public const int MaxBodySize = 1024 * 1024; // 1MB
/// <summary>
/// 消息体长度字段长度（字节）
/// </summary>
public const int BodyLengthFieldLength = 4;

/// <summary>
/// 消息头总长度（字节）
/// </summary>
public const int HeaderTotalLength = MsgIdLength + BodyLengthFieldLength;

/// <summary>
/// 消息ID字段在消息头中的起始偏移（字节）
/// </summary>
public const int MsgIdOffset = 0;

/// <summary>
/// 消息体长度字段在消息头中的起始偏移（字节）
/// </summary>
public const int BodyLengthOffset = MsgIdOffset + MsgIdLength;

/// <summary>
/// 全局统一字节序：小端序
/// </summary>
public const bool IsLittleEndian = true;
#endregion
#region 系统保留消息ID
/// <summary>
/// 心跳请求消息ID
/// </summary>
public const ushort MsgIdHeartBeatReq = 0;

/// <summary>
/// 心跳响应消息ID
/// </summary>
public const ushort MsgIdHeartBeatResp = 1;

/// <summary>
/// 服务端强制断开通知消息ID
/// </summary>
public const ushort MsgIdServerKick = 2;
#endregion
#region 消息ID分配区间
/// <summary>
/// 系统通用消息区间：0 - 99
/// </summary>
public const int SystemMsgStartId = 0;
public const int SystemMsgEndId = 99;

/// <summary>
/// 登录相关消息区间：100 - 199
/// </summary>
public const int LoginMsgStartId = 100;
public const int LoginMsgEndId = 199;

/// <summary>
/// 好友相关消息区间：200 - 299
/// </summary>
public const int FriendMsgStartId = 200;
public const int FriendMsgEndId = 299;

/// <summary>
/// 匹配相关消息区间：300 - 399
/// </summary>
public const int MatchMsgStartId = 300;
public const int MatchMsgEndId = 399;

/// <summary>
/// 战斗相关消息区间：400 - 499
/// </summary>
public const int BattleMsgStartId = 400;
public const int BattleMsgEndId = 499;
#endregion

/// <summary>
/// 网络消息头结构体
/// 对应消息头的固定字段，用于内部打包、拆包传递
/// </summary>

    }
    internal struct MessageHeader
{
    /// <summary>
    /// 消息ID
    /// </summary>
    public ushort MsgId;

    /// <summary>
    /// 消息体字节长度
    /// </summary>
    public int BodyLength;
}
}