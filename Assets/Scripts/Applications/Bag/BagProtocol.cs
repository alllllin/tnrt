using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Applications.Bag
{
    /// <summary>
    /// 背包快照协议（510 请求 / 511 响应）的编解码。字段与顺序见 docs/Bag-Contract.md。
    ///
    /// 510 请求体：requestId(8)
    /// 511 响应体：requestId(8) + result(4) + gold(8) + itemCount(4) + itemCount × [itemId(4) + quantity(8)]
    /// 失败响应同样使用 511 布局，gold 与 itemCount 为 0。
    /// </summary>
    public static class BagProtocol
    {
        public const ushort SnapshotRequestMessageId = 510;
        public const ushort SnapshotResponseMessageId = 511;

        private const int MaxInventoryCount = 4096;
        private const int SnapshotRequestLength = sizeof(long);
        private const int ResponseHeaderLength =
            sizeof(long) + sizeof(int) + sizeof(long) + sizeof(int);
        private const int ItemEntryLength = sizeof(int) + sizeof(long);

        /// <summary>
        /// 构造 510 请求体。requestId 由调用方分配，服务端会原样回填。
        /// </summary>
        public static byte[] BuildSnapshotRequest(long requestId)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(requestId);
                return stream.ToArray();
            }
        }

        /// <summary>
        /// 解析 511 响应体。任何结构性问题都抛 InvalidDataException，交由调用方记录并丢弃该包。
        /// </summary>
        public static BagSnapshotResponse ParseSnapshotResponse(byte[] bodyData)
        {
            if (bodyData == null || bodyData.Length < ResponseHeaderLength)
            {
                throw new InvalidDataException("背包响应为空或长度不足");
            }

            using (MemoryStream stream = new MemoryStream(bodyData))
            using (BinaryReader reader = new BinaryReader(stream, Encoding.UTF8))
            {
                long requestId = reader.ReadInt64();
                int result = reader.ReadInt32();
                long gold = reader.ReadInt64();
                int itemCount = reader.ReadInt32();

                if (gold < 0)
                {
                    throw new InvalidDataException($"金币数量无效: {gold}");
                }

                if (itemCount < 0 || itemCount > MaxInventoryCount)
                {
                    throw new InvalidDataException($"背包物品数量超出范围: {itemCount}");
                }

                // 先按声明长度算一遍总长，截断和多出来的字节都在这里拦下。
                int expectedLength = ResponseHeaderLength + itemCount * ItemEntryLength;
                if (bodyData.Length != expectedLength)
                {
                    throw new InvalidDataException(
                        $"背包响应长度不匹配: 期望 {expectedLength}，实际 {bodyData.Length}");
                }

                if (result != 0)
                {
                    return new BagSnapshotResponse(
                        requestId,
                        result,
                        gold,
                        Array.Empty<BagSnapshotItem>());
                }

                List<BagSnapshotItem> items = new List<BagSnapshotItem>(itemCount);
                HashSet<int> itemIds = new HashSet<int>();

                for (int index = 0; index < itemCount; index++)
                {
                    int itemId = reader.ReadInt32();
                    long quantity = reader.ReadInt64();

                    if (itemId <= 0 || quantity <= 0)
                    {
                        throw new InvalidDataException($"背包物品数据无效: {itemId} x {quantity}");
                    }

                    // 同一件物品在一条响应里只应出现一次。
                    if (!itemIds.Add(itemId))
                    {
                        throw new InvalidDataException($"背包物品 ID 重复: {itemId}");
                    }

                    items.Add(new BagSnapshotItem(itemId, quantity));
                }

                return new BagSnapshotResponse(requestId, result, gold, items);
            }
        }
    }
}
