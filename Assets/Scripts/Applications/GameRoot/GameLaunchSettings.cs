namespace Applications.GameRoot
{
    /// <summary>
    /// 游戏启动阶段硬编码常量集合
    /// 所有启动流程的工程级参数统一在此维护，禁止散落在启动逻辑代码中
    /// 仅存放启动阶段参数，不包含任何业务玩法数值
    /// 后续出现多个模块需要订阅热更模块后改回调为eventbus订阅
    /// </summary>
    public static class GameLaunchSettings
    {
        #region 热更新参数
        /// <summary> CDN根地址，当前版本未参与逻辑，传空即可 </summary>
        public const string CdnRootUrl = "";
        
        /// <summary> 本地版本号，当前版本未参与逻辑，传空即可 </summary>
        public const string LocalVersion = "";
        
        /// <summary> 热更DLL对应的资源Key，对应RemoteHotfixGroup配置 </summary>
        public const string HotfixDllKey = "HotfixDll";
        
        /// <summary> AOT元数据资源Key，暂未使用传null </summary>
        public const string AotMetadataKey = null;
        
        /// <summary> 热更代码入口类名，为空则只加载DLL不调用入口方法 </summary>
        public const string HotfixEntryTypeName = "";
        
        /// <summary> 热更代码入口方法名，为空则只加载DLL不调用入口方法 </summary>
        public const string HotfixEntryMethodName = "";
        #endregion

        #region 网络参数
        /// <summary> 是否使用Mock传输层，Demo默认开启，无需真实服务器 </summary>
        public const bool UseMockTransport = false;
        
        /// <summary> 服务器IP，Mock模式下不生效 </summary>
        public const string ServerIp = "127.0.0.1";
        
        /// <summary> 服务器端口，Mock模式下不生效 </summary>
        public const int ServerPort = 8888;
        #endregion

        #region 场景参数
        /// <summary> 主菜单场景名称 </summary>
        public const string MainMenuSceneName = "MainMenu";
        #endregion
    }
}