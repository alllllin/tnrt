using System;

namespace Applications.SceneLoader {
/// <summary>
/// 场景加载模式
/// </summary>
public enum SceneLoadMode {
    /// <summary>
    /// 单场景替换：加载新场景前自动卸载旧场景
    /// </summary>
    Single = 0,

    /// <summary>
    /// 附加叠加加载：不卸载当前场景，额外叠加新场景
    /// 这是啥需求？
    /// </summary>
    Additive = 1
}

/// <summary>
/// 加载任务内部状态
/// </summary>
public enum LoadTaskState {
    /// <summary>
    /// 排队中：等待执行
    /// </summary>
    Pending,

    /// <summary>
    /// 加载中：正在执行加载
    /// </summary>
    Loading,

    /// <summary>
    /// 已完成：加载并激活成功
    /// </summary>
    Completed,

    /// <summary>
    /// 失败：加载出错、超时
    /// </summary>
    Failed,

    /// <summary>
    /// 已取消：主动终止加载
    /// </summary>
    Cancelled
}
/// <summary>
/// 单次加载请求数据结构
/// 加载队列的最小执行单元，封装任务全部上下文
/// </summary>
public struct LoadRequest {
    /// <summary>
    /// 场景唯一标识（Addressables Key）
    /// </summary>
    public string SceneKey;

    /// <summary>
    /// 加载模式
    /// </summary>
    public SceneLoadMode LoadMode;

    /// <summary>
    /// 加载成功回调
    /// </summary>
    public Action OnSuccess;

    /// <summary>
    /// 加载失败回调（携带错误信息）
    /// </summary>
    public Action<string> OnFailed;

    /// <summary>
    /// 任务当前状态
    /// </summary>
    public LoadTaskState State;

    /// <summary>
    /// 任务开始执行的时间戳（真实时间，秒）
    /// </summary>
    public float StartTime;
}
/// <summary>
/// 场景加载模块常量配置
/// 所有可调参数统一存放，避免硬编码
/// </summary>
internal static class SceneLoaderConst {
    /// <summary>
    /// 默认加载超时时间（秒）
    /// </summary>
    public const float DefaultTimeout = 30f;

    /// <summary>
    /// 进度更新最小间隔（秒）
    /// 控制事件派发频率，避免每帧派发造成性能损耗
    /// </summary>
    public const float ProgressUpdateInterval = 0.1f;
}
}