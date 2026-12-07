using UnityEngine;

/// 统一日志封装
 namespace Infrastructure.Common
{    
public static class LogUtils
{
    // 全局日志开关，发布时可关闭
    public static bool EnableLog = true;

    public static void Info(object message)
    {
        if (EnableLog)
            Debug.Log($"[Info] {message}");
    }

    public static void Warning(object message)
    {
        if (EnableLog)
            Debug.LogWarning($"[Warning] {message}");
    }

    public static void Error(object message)
    {
        // 错误日志不受开关控制，永远输出
        Debug.LogError($"[Error] {message}");
    }
}


}
