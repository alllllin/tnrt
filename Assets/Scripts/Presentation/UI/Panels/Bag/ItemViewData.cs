namespace Presentation.UI{
    // 数值与 Data.CommonData.ItemType 一一对应，可直接强转，不要再改这些值。
    public enum BagCategory
    {
        All = 0,
        CharacterShard = 1,
        Consumable = 2,
        Material = 3
    }
    public class ItemViewData
    {
        public long EntryId;
        public string Name;
        public long Count;
        public BagQuality Quality;
        public bool IsSelected; 
        public BagCategory category;
        // 物品表里的 Addressables 图标地址，空表示没有图标。
        public string IconAddress;
    }
}