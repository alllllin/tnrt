using System;

namespace Presentation.UI
{
    // 业务记录是只读对象；数量修改必须经过 BagModel。
    public sealed class BagItem
    {
        public long EntryId { get; }
        public string Name { get; }
        public long Count { get; }
        public BagCategory Category { get; }
        public BagQuality Quality { get; }
        public string Description { get; }
        public bool CanUse { get; }
        public string IconAddress { get; }

        public BagItem(long entryId, string name, long count, BagCategory category,
            string description = "", bool canUse = false,
            BagQuality quality = BagQuality.Common, string iconAddress = "")
        {
            if (entryId <= 0) throw new ArgumentOutOfRangeException(nameof(entryId));
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (name == null) throw new ArgumentNullException(nameof(name));

            EntryId = entryId;
            Name = name;
            Count = count;
            Category = category;
            Quality = quality;
            Description = description ?? "";
            CanUse = canUse;
            IconAddress = iconAddress ?? "";
        }

        public BagItem WithCount(long count)
        {
            return new BagItem(EntryId, Name, count, Category, Description, CanUse, Quality, IconAddress);
        }
    }
}
