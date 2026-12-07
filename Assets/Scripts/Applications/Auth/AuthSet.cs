namespace Applications.Auth
{
    /// <summary>
    /// 登录模块协议消息ID
    /// 遵守网络层约定：占用 100-199 区间
    /// </summary>
    internal static class LoginMsgIds
    {
        public const ushort LoginReq = 101;
        public const ushort LoginRsp = 102;
        public const ushort RegisterReq = 103;
        public const ushort RegisterRsp = 104;
    }
}