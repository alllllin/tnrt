using System;

namespace Data.CommonData
{
    /// <summary>
    /// 抽卡次数。十连只是执行十次相同的独立抽取。
    /// </summary>
    public enum GachaDrawCount
    {
        Single = 1,
        Ten = 10
    }

    /// <summary>
    /// 服务器确认的一次碎片抽取结果。
    /// </summary>
    public sealed class GachaDrawResult
    {
        public int ShardItemId { get; }
        public long Quantity { get; }

        public GachaDrawResult(int shardItemId, long quantity)
        {
            ShardItemId = shardItemId;
            Quantity = quantity;
        }
    }
}
