namespace Data.CommonData
{
    /// <summary>
    /// 登录请求事件
    /// 承载所有登录方式的请求参数，由业务层订阅处理
    /// </summary>
    public class LoginRequestEvent
    {
        /// <summary>
        /// 登录方式
        /// </summary>
        public LoginType LoginType;
        
        /// <summary>
        /// 账号（仅账号登录有效）
        /// </summary>
        public string Account;
        
        /// <summary>
        /// 密码（仅账号登录有效）
        /// </summary>
        public string Password;
    }

    /// <summary>
    /// 注册请求事件
    /// </summary>
    public class RegisterRequestEvent
    {
        public string Account;
        public string Password;
    }

    /// <summary>
    /// 登录结果事件
    /// 业务层处理完成后发布，UI层响应表现
    /// </summary>
    public class LoginResultEvent
    {
        public bool IsSuccess;
        public string ErrorMsg;
    }

    /// <summary>
    /// 注册结果事件
    /// </summary>
    public class RegisterResultEvent
    {
        public bool IsSuccess;
        public string ErrorMsg;
    }
    public class EnterGameRequestEvent
    {
        
    }
}