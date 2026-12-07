namespace Data.CommonData
{
    /// <summary>
    /// 全局流程状态枚举
    /// 对应游戏宏观大状态流转
    /// </summary>
    public enum ProcedureType
    {
        /// <summary>
        /// 未初始化
        /// </summary>
        None = 0,
        
        /// <summary>
        /// 启动页/热更新状态
        /// </summary>
        Launch = 1,
        
        /// <summary>
        /// 登录注册状态
        /// </summary>
        Login = 2,
        
        /// <summary>
        /// 主大厅状态
        /// </summary>
        MainHall = 3,
        
        /// <summary>
        /// 匹配中状态
        /// 预留扩展
        /// </summary>
        Match = 4,
        
        /// <summary>
        /// 战斗中状态
        /// </summary>
        Battle = 5,
        
        /// <summary>
        /// 战斗结算状态
        /// </summary>
        Settlement = 6
    }
}