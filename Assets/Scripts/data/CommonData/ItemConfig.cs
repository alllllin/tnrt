namespace Data.CommonData
{
    /// <summary>
    /// 玩家资产中可堆叠物品的类型。
    /// 配置使用数值序列化，新增类型时不要修改已有数值。
    /// </summary>
    public enum ItemType
    {
        CharacterShard = 1,
        Consumable = 2,
        Material = 3
    }

    /// <summary>
    /// 角色碎片对应的角色稀有度，具体值由配置直接指定。
    /// </summary>
    public enum CharacterRarity
    {
        C,
        B,
        A,
        S
    }

    /// <summary>
    /// 物品静态配置。
    /// 玩家拥有数量不属于配置，应该由玩家资产数据单独维护。
    /// </summary>
    public sealed class ItemConfig : BaseConfig
    {
        /// <summary>
        /// 物品类型。
        /// </summary>
        public ItemType ItemType;

        /// <summary>
        /// 物品显示名称。
        /// </summary>
        public string ItemName;

        /// <summary>
        /// 物品详情描述。
        /// </summary>
        public string Description;

        /// <summary>
        /// Addressables 中的图标资源地址。
        /// </summary>
        public string IconAddress;

        /// <summary>
        /// 碎片对应角色的稀有度，不由运行时代码推导。
        /// </summary>
        public CharacterRarity Rarity;

        /// <summary>
        /// 背包列表中的稳定显示顺序。
        /// 重构后可能不使用
        /// </summary>
        public int DisplayOrder;

        /// <summary>
        /// 是否允许在客户端和服务端业务中使用。
        /// </summary>
        public bool Enabled = true;
    }
}
