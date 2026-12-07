using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Data.CommonData;
using Infrastructure.HotUpdate;

namespace Applications.PlayerAsset
{
    /// <summary>
    /// 玩家资产快照协议的客户端编解码。
    /// </summary>
    internal static class PlayerAssetProtocol
    {
        public const ushort GetSnapshotRequestMessageId = 501;
        public const ushort GetSnapshotResponseMessageId = 502;
        public const ushort SynthesizeRequestMessageId = 503;
        public const ushort SynthesizeResponseMessageId = 504;
        public const ushort AddGoldRequestMessageId = 505;
        public const ushort AddGoldResponseMessageId = 506;
        public const int AssetRevisionConflictErrorCode = 9;

        private const int MaxInventoryCount = 4096;
        private const int MaxOwnedCharacterCount = 1024;
        private const int MaxErrorMessageBytes = 4096;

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
        /// 构造加金币请求。客户端提交奖励档位，不提交金币数量。
        /// </summary>
        public static byte[] BuildAddGoldRequest(long requestId, AddGoldRewardType rewardType)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(requestId);
                writer.Write((int)rewardType);
                return stream.ToArray();
            }
        }

        /// <summary>
        /// 构造角色合成请求。合成数量由服务器配置决定，客户端只提交角色 ID 和资产版本。
        /// </summary>
        public static byte[] BuildSynthesisRequest(
            long requestId,
            int characterId,
            long expectedAssetRevision)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(requestId);
                writer.Write(characterId);
                writer.Write(expectedAssetRevision);
                return stream.ToArray();
            }
        }

        public static PlayerAssetSnapshotResponse ParseSnapshotResponse(
            byte[] bodyData)
        {
            if (bodyData == null)
            {
                throw new InvalidDataException("玩家资产响应为空");
            }

            using (MemoryStream stream = new MemoryStream(bodyData))
            using (BinaryReader reader = new BinaryReader(stream, Encoding.UTF8))
            {
                long requestId = reader.ReadInt64();
                bool isSuccess = reader.ReadBoolean();
                int errorCode = reader.ReadInt32();
                string errorMessage = ReadUtf8String(reader, stream);

                if (!isSuccess)
                {
                    EnsureEnd(stream);
                    return new PlayerAssetSnapshotResponse(
                        requestId,
                        false,
                        errorCode,
                        errorMessage,
                        null);
                }

                long playerId = reader.ReadInt64();
                long gold = reader.ReadInt64();
                long assetRevision = reader.ReadInt64();

                if (playerId <= 0 || gold < 0 || assetRevision < 0)
                {
                    throw new InvalidDataException("玩家资产基础数据无效");
                }

                int inventoryCount = ReadCount(
                    reader,
                    MaxInventoryCount,
                    "背包物品数量");
                List<PlayerAssetItemData> inventory =
                    new List<PlayerAssetItemData>(inventoryCount);
                HashSet<int> itemIds = new HashSet<int>();

                for (int i = 0; i < inventoryCount; i++)
                {
                    int itemId = reader.ReadInt32();
                    long quantity = reader.ReadInt64();

                    if (itemId <= 0 || quantity <= 0)
                    {
                        throw new InvalidDataException("背包物品数据无效");
                    }

                    if (!itemIds.Add(itemId))
                    {
                        throw new InvalidDataException(
                            $"背包物品 ID 重复: {itemId}");
                    }

                    inventory.Add(new PlayerAssetItemData(itemId, quantity));
                }

                int characterCount = ReadCount(
                    reader,
                    MaxOwnedCharacterCount,
                    "已解锁角色数量");
                List<int> ownedCharacters =
                    new List<int>(characterCount);
                HashSet<int> characterIds = new HashSet<int>();

                for (int i = 0; i < characterCount; i++)
                {
                    int characterId = reader.ReadInt32();

                    if (characterId <= 0 || !characterIds.Add(characterId))
                    {
                        throw new InvalidDataException(
                            $"角色数据无效或 ID 重复: {characterId}");
                    }

                    ownedCharacters.Add(characterId);
                }

                EnsureEnd(stream);

                PlayerAssetSnapshotData snapshot =
                    new PlayerAssetSnapshotData(
                        playerId,
                        gold,
                        assetRevision,
                        inventory,
                        ownedCharacters);

                return new PlayerAssetSnapshotResponse(
                    requestId,
                    true,
                    0,
                    string.Empty,
                    snapshot);
            }
        }

        /// <summary>
        /// 解析服务器确认后的金币和资产版本。
        /// </summary>
        public static AddGoldResponse ParseAddGoldResponse(byte[] bodyData)
        {
            if (bodyData == null)
            {
                throw new InvalidDataException("加金币响应为空");
            }

            using (MemoryStream stream = new MemoryStream(bodyData))
            using (BinaryReader reader = new BinaryReader(stream, Encoding.UTF8))
            {
                long requestId = reader.ReadInt64();
                bool isSuccess = reader.ReadBoolean();
                int errorCode = reader.ReadInt32();
                string errorMessage = ReadUtf8String(reader, stream);

                if (!isSuccess)
                {
                    EnsureEnd(stream);
                    return new AddGoldResponse(requestId, false, errorCode, errorMessage, 0, 0);
                }

                long gold = reader.ReadInt64();
                long assetRevision = reader.ReadInt64();
                if (gold < 0 || assetRevision <= 0)
                {
                    throw new InvalidDataException("加金币成功数据无效");
                }

                EnsureEnd(stream);
                return new AddGoldResponse(
                    requestId, true, errorCode, errorMessage, gold, assetRevision);
            }
        }

        private static int ReadCount(
            BinaryReader reader,
            int maxCount,
            string fieldName)
        {
            int count = reader.ReadInt32();

            if (count < 0 || count > maxCount)
            {
                throw new InvalidDataException(
                    $"{fieldName}超出允许范围: {count}");
            }

            return count;
        }

        private static string ReadUtf8String(
            BinaryReader reader,
            MemoryStream stream)
        {
            int length = reader.ReadInt32();

            if (length < 0 || length > MaxErrorMessageBytes)
            {
                throw new InvalidDataException("错误消息长度无效");
            }

            if (length > stream.Length - stream.Position)
            {
                throw new InvalidDataException("错误消息数据不完整");
            }

            byte[] bytes = reader.ReadBytes(length);
            if (bytes.Length != length)
            {
                throw new InvalidDataException("错误消息读取不完整");
            }

            return Encoding.UTF8.GetString(bytes);
        }

        private static void EnsureEnd(MemoryStream stream)
        {
            if (stream.Position != stream.Length)
            {
                throw new InvalidDataException(
                    "玩家资产响应包含多余数据");
            }
        }

        /// <summary>
        /// 解析服务器返回的角色合成结果。
        /// </summary>
        public static PlayerSynthesisResponse ParseSynthesisResponse(
            byte[] bodyData)
        {
            if (bodyData == null)
            {
                throw new InvalidDataException("角色合成响应为空");
            }

            using (MemoryStream stream = new MemoryStream(bodyData))
            using (BinaryReader reader = new BinaryReader(stream, Encoding.UTF8))
            {
                long requestId = reader.ReadInt64();
                bool isSuccess = reader.ReadBoolean();
                int errorCode = reader.ReadInt32();
                string errorMessage = ReadUtf8String(reader, stream);

                if (!isSuccess)
                {
                    EnsureEnd(stream);
                    return new PlayerSynthesisResponse(
                        requestId,
                        false,
                        errorCode,
                        errorMessage,
                        0,
                        0,
                        0,
                        0,
                        false);
                }

                long assetRevision = reader.ReadInt64();
                int characterId = reader.ReadInt32();
                int shardItemId = reader.ReadInt32();
                long remainingQuantity = reader.ReadInt64();
                bool newlyUnlocked = reader.ReadBoolean();

                if (assetRevision <= 0
                    || characterId <= 0
                    || shardItemId <= 0
                    || remainingQuantity < 0)
                {
                    throw new InvalidDataException("角色合成成功数据无效");
                }

                EnsureEnd(stream);
                return new PlayerSynthesisResponse(
                    requestId,
                    true,
                    errorCode,
                    errorMessage,
                    assetRevision,
                    characterId,
                    shardItemId,
                    remainingQuantity,
                    newlyUnlocked);
            }
        }

    }

    internal sealed class PlayerAssetSnapshotResponse
    {
        public long RequestId { get; }
        public bool IsSuccess { get; }
        public int ErrorCode { get; }
        public string ErrorMessage { get; }
        public PlayerAssetSnapshotData Snapshot { get; }

        public PlayerAssetSnapshotResponse(
            long requestId,
            bool isSuccess,
            int errorCode,
            string errorMessage,
            PlayerAssetSnapshotData snapshot)
        {
            RequestId = requestId;
            IsSuccess = isSuccess;
            ErrorCode = errorCode;
            ErrorMessage = errorMessage;
            Snapshot = snapshot;
        }
    }

    internal sealed class PlayerSynthesisResponse
    {
        public long RequestId { get; }
        public bool IsSuccess { get; }
        public int ErrorCode { get; }
        public string ErrorMessage { get; }
        public long AssetRevision { get; }
        public int CharacterId { get; }
        public int ShardItemId { get; }
        public long RemainingQuantity { get; }
        public bool NewlyUnlocked { get; }

        public PlayerSynthesisResponse(
            long requestId,
            bool isSuccess,
            int errorCode,
            string errorMessage,
            long assetRevision,
            int characterId,
            int shardItemId,
            long remainingQuantity,
            bool newlyUnlocked)
        {
            RequestId = requestId;
            IsSuccess = isSuccess;
            ErrorCode = errorCode;
            ErrorMessage = errorMessage;
            AssetRevision = assetRevision;
            CharacterId = characterId;
            ShardItemId = shardItemId;
            RemainingQuantity = remainingQuantity;
            NewlyUnlocked = newlyUnlocked;
        }
    }

    internal sealed class AddGoldResponse
    {
        public long RequestId { get; }
        public bool IsSuccess { get; }
        public int ErrorCode { get; }
        public string ErrorMessage { get; }
        public long Gold { get; }
        public long AssetRevision { get; }

        public AddGoldResponse(long requestId, bool isSuccess, int errorCode,
            string errorMessage, long gold, long assetRevision)
        {
            RequestId = requestId;
            IsSuccess = isSuccess;
            ErrorCode = errorCode;
            ErrorMessage = errorMessage;
            Gold = gold;
            AssetRevision = assetRevision;
        }
    }
}
