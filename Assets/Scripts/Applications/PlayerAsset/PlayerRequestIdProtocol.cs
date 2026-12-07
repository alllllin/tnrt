using System;
using System.IO;
using System.Text;

namespace Applications.PlayerAsset
{
    /// <summary>
    /// 玩家请求编号区间的分配协议。
    /// 编号由服务器按玩家原子分配，客户端只负责在区间内消费。
    /// </summary>
    internal static class PlayerRequestIdProtocol
    {
        public const ushort AllocateRequestMessageId = 509;
        public const ushort AllocateResponseMessageId = 510;

        public const int DefaultRangeSize = 1000;
        private const int MaxRangeSize = 10000;

        public static byte[] BuildRequest(int rangeSize = DefaultRangeSize)
        {
            if (rangeSize <= 0 || rangeSize > MaxRangeSize)
            {
                throw new ArgumentOutOfRangeException(nameof(rangeSize));
            }

            using MemoryStream stream = new MemoryStream();
            using BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8);
            writer.Write(rangeSize);
            return stream.ToArray();
        }

        public static PlayerRequestIdRangeResponse ParseResponse(byte[] bodyData)
        {
            if (bodyData == null || bodyData.Length < sizeof(bool) + sizeof(int) + sizeof(int))
            {
                throw new InvalidDataException("请求编号区间响应长度无效");
            }

            using MemoryStream stream = new MemoryStream(bodyData);
            using BinaryReader reader = new BinaryReader(stream, Encoding.UTF8);
            bool isSuccess = reader.ReadBoolean();
            int errorCode = reader.ReadInt32();
            int errorMessageLength = reader.ReadInt32();
            if (errorMessageLength < 0 || errorMessageLength > stream.Length - stream.Position)
            {
                throw new InvalidDataException("请求编号区间错误消息长度无效");
            }

            string errorMessage = errorMessageLength == 0
                ? string.Empty
                : Encoding.UTF8.GetString(reader.ReadBytes(errorMessageLength));

            if (!isSuccess)
            {
                return new PlayerRequestIdRangeResponse(
                    false,
                    errorCode,
                    errorMessage,
                    0,
                    0);
            }

            if (stream.Length - stream.Position != sizeof(long) * 2)
            {
                throw new InvalidDataException("请求编号区间数据长度无效");
            }

            long startRequestId = reader.ReadInt64();
            long endRequestId = reader.ReadInt64();
            return new PlayerRequestIdRangeResponse(
                true,
                errorCode,
                errorMessage,
                startRequestId,
                endRequestId);
        }
    }

    internal sealed class PlayerRequestIdRangeResponse
    {
        public bool IsSuccess { get; }
        public int ErrorCode { get; }
        public string ErrorMessage { get; }
        public long StartRequestId { get; }
        public long EndRequestId { get; }

        public PlayerRequestIdRangeResponse(
            bool isSuccess,
            int errorCode,
            string errorMessage,
            long startRequestId,
            long endRequestId)
        {
            IsSuccess = isSuccess;
            ErrorCode = errorCode;
            ErrorMessage = errorMessage ?? string.Empty;
            StartRequestId = startRequestId;
            EndRequestId = endRequestId;
        }
    }
}
