namespace Data.CommonData
{
    /// <summary>
    /// 测试用配置类，仅用于配置模块单元测试
    /// 继承统一基类，遵守主键约定
    /// </summary>
    public class TestItemConfig : BaseConfig
    {
        /// <summary>
        /// 测试名称
        /// </summary>
        public string ItemName;
        
        /// <summary>
        /// 测试整数值
        /// </summary>
        public int ItemValue;
        
        /// <summary>
        /// 测试浮点值
        /// </summary>
        public float Weight;
    }
}