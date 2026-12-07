namespace Data.CommonData
{
    /// <summary>
    /// 全局流程状态切换事件
    /// 状态切换完成时由流程模块派发
    /// </summary>
    public struct ProcedureStateChangedEvent
    {
        /// <summary>
        /// 切换前的旧状态
        /// </summary>
        public ProcedureType OldState;
        
        /// <summary>
        /// 切换后的新状态
        /// </summary>
        public ProcedureType NewState;
        
        /// <summary>
        /// 附带的流程上下文数据
        /// </summary>
        public IProcedureContext Context;
    }
}