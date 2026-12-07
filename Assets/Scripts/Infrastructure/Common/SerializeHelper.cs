using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;


namespace Infrastructure.Common {
/// <summary>
/// 全局JSON序列化工具，全项目统一入口
/// 禁止各模块直接引用Newtonsoft.Json，统一通过该类调用
/// 纯静态无状态工具类，线程安全
/// </summary>
public static class SerializeHelper {
    // 全局统一默认序列化配置，所有接口默认使用
    private static readonly JsonSerializerSettings DefaultSettings =
        SerializeDefaultSettings.GetDefault();

    #region 序列化：对象 -> JSON字符串
    /// <summary>
    /// 基础序列化，压缩格式，默认全局规则
    /// 适用于运行时核心流程、网络传输、配置加载等常规场景
    /// </summary>
    public static string ToJson(object obj) {
        return JsonConvert.SerializeObject(obj, Formatting.None, DefaultSettings);
    }

    /// <summary>
    /// 格式化序列化，缩进换行，可读性优先
    /// 适用于本地存档、配置导出、调试日志
    /// </summary>
    public static string ToJsonFormatted(object obj) {
        return JsonConvert.SerializeObject(obj, Formatting.Indented, DefaultSettings);
    }

    /// <summary>
    /// 自定义配置序列化，特殊场景使用，不推荐常规业务调用
    /// </summary>
    /*public static string ToJson(object obj, JsonSerializerSettings settings) {
        return JsonConvert.SerializeObject(obj, Formatting.None, settings);
    }*/
    #endregion

    #region 反序列化：JSON字符串 -> 对象
    /// <summary>
/// 泛型强类型反序列化，严格模式
/// 空值、null、格式错误均直接抛出异常
/// 适用于配置表加载等必须严格校验的场景，错误强制早暴露
/// </summary>
    public static T FromJson<T>(string jsonStr) {
        if (string.IsNullOrEmpty(jsonStr))
            throw new ArgumentException("JSON字符串不能为空或null",
                                        nameof(jsonStr));

        return JsonConvert.DeserializeObject<T>(jsonStr, DefaultSettings);
    }

/// <summary>
/// 非泛型反序列化，运行时指定目标类型
/// 空值、null、格式错误均直接抛出异常
/// 适用于反射加载、动态类型等特殊场景
/// </summary>
    public static object FromJson(string jsonStr, Type targetType) {
        if (string.IsNullOrEmpty(jsonStr))
            throw new ArgumentException("JSON字符串不能为空或null",
                                        nameof(jsonStr));

        return JsonConvert.DeserializeObject(jsonStr, targetType, DefaultSettings);
    }


/// <summary>
/// 容错式反序列化，解析失败返回类型默认值并输出错误日志
/// 适用于非核心数据、网络消息、本地存档，失败不中断主流程
/// </summary>
    public static T TryFromJson<T>(string jsonStr) {
        return TryFromJson(jsonStr, default(T));
    }
    /// <summary>
    /// 容错式反序列化，解析失败返回默认值并输出错误日志
    /// 适用于非核心数据、网络消息、本地存档，失败不中断主流程
    /// </summary>
    public static T TryFromJson<T>(string jsonStr, T defaultValue) {
        if (string.IsNullOrEmpty(jsonStr))
            return defaultValue;

        try {
            return FromJson<T>(jsonStr);
        } catch (Exception ex) {
            LogUtils.Error(
                $"[SerializeHelper] JSON反序列化失败: {ex.Message}\n原始内容: {jsonStr}");
            return defaultValue;
        }
    }

    /// <summary>
    /// 布尔返回式反序列化，便于分支判断
    /// 解析成功返回true，结果通过out参数带出
    /// </summary>
    public static bool TryFromJson<T>(string jsonStr, out T result) {
        result = default;
        if (string.IsNullOrEmpty(jsonStr))
            return false;

        try {
            result = FromJson<T>(jsonStr);
            return true;
        } catch {
            return false;
        }
    }
    #endregion

    #region 通用扩展工具
    /// <summary>
    /// 基于JSON序列化实现完整深拷贝，完全隔离对象引用
    /// 适用于配置快照、运行时数据隔离等场景
    /// </summary>
    public static T DeepClone<T>(T source) {
        if (source == null)
            return default;

        string json = ToJson(source);
        return FromJson<T>(json);
    }

    /// <summary>
    /// 校验字符串是否为合法JSON格式
    /// 适用于配置前置校验、外部数据入参校验
    /// </summary>
    public static bool IsValidJson(string jsonStr) {
        if (string.IsNullOrWhiteSpace(jsonStr))
            return false;

        try {
            JToken.Parse(jsonStr);
            return true;
        } catch {
            return false;
        }
    }
    #endregion

    #region 全局配置
    /// <summary>
    /// 运行时替换全局默认序列化配置
    /// 仅允许在游戏启动阶段调用，运行期禁止修改
    /// </summary>
    /*public static void SetDefaultSettings(JsonSerializerSettings settings)
    {
        if (settings == null) return;

        FieldInfo field = typeof(SerializeHelper).GetField(
            nameof(DefaultSettings),
            BindingFlags.Static | BindingFlags.NonPublic);

        field?.SetValue(null, settings);
    }*/
    #endregion
}
}