using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Infrastructure.Common {
/// <summary>
/// 序列化默认配置中心
/// 内部可见，统一维护全项目序列化规则，对外屏蔽Newtonsoft.Json实现细节
/// </summary>
internal static class SerializeDefaultSettings {
    // 缓存默认配置实例，全局复用，避免重复创建
    private static JsonSerializerSettings _cachedSettings;

    /// <summary>
    /// 获取全局统一的默认序列化配置
    /// </summary>
    /// <returns>全局共享的序列化配置对象</returns>
    public static JsonSerializerSettings GetDefault() {
        if (_cachedSettings == null) {
            _cachedSettings = CreateDefaultSettings();
        }
        return _cachedSettings;
    }

    /// <summary>
    /// 创建默认序列化配置
    /// 所有规则集中在此处定义，保证全项目行为一致
    /// </summary>
    private static JsonSerializerSettings CreateDefaultSettings() {
        var settings = new JsonSerializerSettings {
            // 反序列化时忽略JSON中存在但目标类型不存在的字段
            // 兼容配置表热更增减字段、前后端版本差异，避免解析报错
            MissingMemberHandling = MissingMemberHandling.Ignore,

            // 序列化时忽略值为null的字段，减小JSON体积
            NullValueHandling = NullValueHandling.Ignore,

            // 检测到对象循环引用时抛出异常
            // 避免数据结构嵌套错误导致无限序列化、内存溢出
            ReferenceLoopHandling = ReferenceLoopHandling.Error,

            // 固定中立文化，统一数字/日期格式
            // 屏蔽系统区域差异，避免不同语言环境小数点、日期格式不一致导致解析失败
            Culture = CultureInfo.InvariantCulture,

// 转换器集合：全局枚举默认字符串序列化，同时兼容整数反序列化
// 适配配置表可读性需求，策划配表无需对照枚举数值
            Converters = new List<JsonConverter>
            {
                new StringEnumConverter()
            }
        };

        return settings;
    }

}
}