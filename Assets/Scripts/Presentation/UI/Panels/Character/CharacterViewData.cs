namespace Presentation.UI
{
    /// <summary>
    /// 角色列表里的一条数据。选中状态由 Controller 注入，Model 不关心选中。
    /// </summary>
    public sealed class CharacterViewData
    {
        public int CharacterId;
        public string Name;
        public string IconAddress;
        public int StarCount;
        public bool IsSelected;
    }

    /// <summary>
    /// 右侧详情的数据。本版只有名字、等级占位、星数、故事。
    /// </summary>
    public sealed class CharacterDetailViewData
    {
        public string Name;
        public string LevelText;
        public int StarCount;
        public string Story;
    }
}
