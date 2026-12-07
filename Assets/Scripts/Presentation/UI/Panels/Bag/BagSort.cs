namespace Presentation.UI
{
    // 仅表示排序字段；升降序由 Controller 的另一个状态保存。
    // 每个菜单选项在 Inspector 中显式指定对应字段。
    public enum BagSort
    {
        Name = 0,
        EntryId = 1,
        Count = 2,
        Quality = 3
    }
}
