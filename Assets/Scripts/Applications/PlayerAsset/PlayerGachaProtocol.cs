using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Data.CommonData;

namespace Applications.PlayerAsset
{
    /// <summary>
    /// 抽卡协议。随机、扣金币和增加碎片均由服务器负责。
    /// </summary>
    internal static class PlayerGachaProtocol
    {
        public const ushort DrawRequestMessageId = 507;
        public const ushort DrawResponseMessageId = 508;

        public const long SingleDrawCost = 168;
        public const long TenDrawCost = 1680;

        private const int MaxErrorMessageBytes = 4096;
        private const int MaxResultCount = 10;

        public static byte[] BuildRequest(
            long requestId,
            GachaDrawCount drawCount,
            long expectedAssetRevision)
        {
            if (requestId <= 0 || !IsValidDrawCount(drawCount) || expectedAssetRevision <= 0)
            {
                throw new ArgumentException("抽卡请求参数无效");
            }

            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(requestId);
                writer.Write((int)drawCount);
                writer.Write(expectedAssetRevision);
                return stream.ToArray();
            }
        }

        public static GachaResponse ParseResponse(byte[] bodyData)
        {
            if (bodyData == null)
            {
                throw new InvalidDataException("抽卡响应为空");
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
                    return new GachaResponse(
                        requestId,
                        false,
                        errorCode,
                        errorMessage,
                        0,
                        0,
                        new List<GachaDrawResult>());
                }

                long gold = reader.ReadInt64();
                long assetRevision = reader.ReadInt64();
                int resultCount = reader.ReadInt32();

                if (gold < 0 || assetRevision <= 0
                    || resultCount <= 0 || resultCount > MaxResultCount)
                {
                    throw new InvalidDataException("抽卡成功数据无效");
                }

                List<GachaDrawResult> results =
                    new List<GachaDrawResult>(resultCount);
                for (int i = 0; i < resultCount; i++)
                {
                    int shardItemId = reader.ReadInt32();
                    long quantity = reader.ReadInt64();
                    if (shardItemId <= 0 || quantity <= 0)
                    {
                        throw new InvalidDataException("抽卡碎片结果无效");
                    }

                    results.Add(new GachaDrawResult(shardItemId, quantity));
                }

                EnsureEnd(stream);
                return new GachaResponse(
                    requestId,
                    true,
                    errorCode,
                    errorMessage,
                    gold,
                    assetRevision,
                    results);
            }
        }

        public static long GetCost(GachaDrawCount drawCount)
        {
            return drawCount switch
            {
                GachaDrawCount.Single => SingleDrawCost,
                GachaDrawCount.Ten => TenDrawCost,
                _ => throw new ArgumentOutOfRangeException(nameof(drawCount))
            };
        }

        public static bool IsValidDrawCount(GachaDrawCount drawCount)
        {
            return drawCount == GachaDrawCount.Single
                || drawCount == GachaDrawCount.Ten;
        }

        private static string ReadUtf8String(
            BinaryReader reader,
            MemoryStream stream)
        {
            int length = reader.ReadInt32();
            if (length < 0 || length > MaxErrorMessageBytes
                || length > stream.Length - stream.Position)
            {
                throw new InvalidDataException("抽卡错误消息长度无效");
            }

            byte[] bytes = reader.ReadBytes(length);
            if (bytes.Length != length)
            {
                throw new InvalidDataException("抽卡错误消息数据不完整");
            }

            return Encoding.UTF8.GetString(bytes);
        }

        private static void EnsureEnd(MemoryStream stream)
        {
            if (stream.Position != stream.Length)
            {
                throw new InvalidDataException("抽卡响应包含多余数据");
            }
        }
    }

    internal sealed class GachaResponse
    {
        public long RequestId { get; }
        public bool IsSuccess { get; }
        public int ErrorCode { get; }
        public string ErrorMessage { get; }
        public long Gold { get; }
        public long AssetRevision { get; }
        public IReadOnlyList<GachaDrawResult> Results { get; }

        public GachaResponse(
            long requestId,
            bool isSuccess,
            int errorCode,
            string errorMessage,
            long gold,
            long assetRevision,
            IReadOnlyList<GachaDrawResult> results)
        {
            RequestId = requestId;
            IsSuccess = isSuccess;
            ErrorCode = errorCode;
            ErrorMessage = errorMessage ?? string.Empty;
            Gold = gold;
            AssetRevision = assetRevision;
            Results = results;
        }
    }
}
