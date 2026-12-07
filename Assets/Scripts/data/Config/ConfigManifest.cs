using System.Collections.Generic;
namespace Data.Config {
/// <summary>
/// 单张配置表的元数据条目
/// 描述单张配置表的基础信息，仅用于清单索引
//  下面一堆字段我觉得没什么有用的。
/// </summary>
internal class ConfigEntry {
    /// <summary>
    /// 配置表唯一标识
    /// </summary>
    public string ConfigId;

    /// <summary>
    /// 配置表资源寻址路径（对应Addressables资源Key）
    /// </summary>
    public string AssetPath;

    /// <summary>
    /// 单表版本号，用于热更增量更新判断
    /// 字段有点设计过度或者超出能力的可疑点，注释，后续如果真的需要则放出
    /// </summary>
    public int Version;

    /// <summary>
    /// 文件MD5哈希，用于完整性校验
    /// 字段有点设计过度或者超出能力的可疑点，注释，后续如果真的需要则放出
    /// </summary>
    public string Md5;
}
internal class ConfigManifest {
    /// <summary>
    /// 配置包总版本号
    /// </summary>
    public int TotalVersion;

    /// <summary>
    /// 配置包生成时间戳（Unix毫秒）
    /// </summary>
    public long GenerateTime;

    /// <summary>
    /// 所有配置表的元数据集合
    /// </summary>
    public List<ConfigEntry> ConfigEntries;

    /// <summary>
    /// 配置表总数量，用于快速完整性校验
    /// </summary>
    public int TotalCount;
}
}