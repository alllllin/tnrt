namespace Data.CommonData
{
    /// <summary>
    /// 所有配置表的抽象基类，统一主键规范
    /// 所有业务配置结构体必须继承此类，保证全项目配置查询逻辑通用
    /// </summary>
    public abstract class BaseConfig
    {
        /// <summary>
        /// 配置唯一主键ID，单张配置表内全局唯一
        /// 所有配置表统一使用int类型主键，支撑O(1)字典查询
        /// </summary>
        public int Id;
    }
}