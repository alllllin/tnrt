using System;

namespace Data.CommonData
{
    /// <summary>
    /// 场景开始加载事件
    /// 加载任务正式进入执行流程时派发
    /// </summary>
    public struct SceneLoadStartEvent
    {
        /// <summary>
        /// 场景唯一标识（Addressables Key）
        /// </summary>
        public string SceneKey;
    }

    /// <summary>
    /// 场景加载进度更新事件
    /// 加载过程中按固定间隔持续派发
    /// </summary>
    public struct SceneLoadProgressEvent
    {
        /// <summary>
        /// 场景唯一标识
        /// </summary>
        public string SceneKey;
        
        /// <summary>
        /// 归一化加载进度（0-1）
        /// </summary>
        public float Progress;
    }

    /// <summary>
    /// 场景加载完成事件
    /// 场景资源加载完毕并激活后派发
    /// </summary>
    public struct SceneLoadCompleteEvent
    {
        /// <summary>
        /// 场景唯一标识
        /// </summary>
        public string SceneKey;
    }

    /// <summary>
    /// 场景加载失败事件
    /// 加载出错、超时、主动取消时派发
    /// </summary>
    public struct SceneLoadFailedEvent
    {
        /// <summary>
        /// 场景唯一标识
        /// </summary>
        public string SceneKey;
        
        /// <summary>
        /// 错误描述信息
        /// </summary>
        public string ErrorMsg;
    }

    /// <summary>
    /// 场景卸载完成事件
    /// 场景完全卸载、关联资源释放后派发
    /// </summary>
    public struct SceneUnloadCompleteEvent
    {
        /// <summary>
        /// 场景唯一标识
        /// </summary>
        public string SceneKey;
    }
}