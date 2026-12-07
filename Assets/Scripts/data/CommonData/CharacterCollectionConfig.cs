namespace Data.CommonData
{
    /// <summary>
    /// 角色收集和合成配置。
    /// 角色战斗属性仍然由 BattleCharacterConfig 负责。
    /// </summary>
    public sealed class CharacterCollectionConfig : BaseConfig
    {
        /// <summary>
        /// 角色显示名称。
        /// </summary>
        public string CharacterName;

        /// <summary>
        /// 角色收集页面中的详情描述。
        /// </summary>
        public string Description;

        /// <summary>
        /// Addressables 中的角色头像或展示图资源地址。
        /// </summary>
        public string IconAddress;

        /// <summary>
        /// 合成该角色所需的碎片物品 ID。
        /// </summary>
        public int ShardItemId;

        /// <summary>
        /// 合成该角色所需的碎片数量。
        /// </summary>
        public int SynthesizeRequired;

        /// <summary>
        /// 角色稀有度，由配置直接指定并用于抽卡奖池。
        /// </summary>
        public CharacterRarity Rarity;

        /// <summary>
        /// 角色列表中的稳定显示顺序。
        /// </summary>
        public int DisplayOrder;

        /// <summary>
        /// 是否允许在客户端和服务端业务中使用。
        /// </summary>
        public bool Enabled = true;
    }
}
