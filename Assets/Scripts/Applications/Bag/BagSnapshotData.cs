using System.Collections.Generic;

namespace Applications.Bag
{
    /// <summary>
    /// 511 响应中的一条物品：只描述"哪个物品、有多少个"。
    /// 名称、图标、分类、品质由物品表在 Model 里补全，协议不传。
    /// </summary>
    public sealed class BagSnapshotItem
    {
        public int ItemId { get; }
        public long Quantity { get; }

        public BagSnapshotItem(int itemId, long quantity)
        {
            ItemId = itemId;
            Quantity = quantity;
        }
    }

    /// <summary>
    /// 511 响应的解析结果。Result 为 0 时 Items 才有内容。
    /// 金币和物品同属"玩家持有"，所以一起下发；模块暂时仍叫 Bag，语义上承担持有物。
    /// </summary>
    public sealed class BagSnapshotResponse
    {
        public long RequestId { get; }
        public int Result { get; }
        public long Gold { get; }
        public IReadOnlyList<BagSnapshotItem> Items { get; }

        public BagSnapshotResponse(
            long requestId,
            int result,
            long gold,
            IReadOnlyList<BagSnapshotItem> items)
        {
            RequestId = requestId;
            Result = result;
            Gold = gold;
            Items = items;
        }

        public bool IsSuccess => Result == 0;
    }
}
