using System.IO;
using System.Text;
using BattleControlProtocol;

namespace Applications.Battle.Network.Protocol
{
    /// <summary>
    /// GameServer 发给客户端的战斗入口数据。
    /// 该消息只允许客户端保存自己的 joinToken。
    /// </summary>
    public readonly struct BattleReadyData
    {
        public readonly int ProtocolVersion;
        public readonly string MatchId;
        public readonly string RoomId;
        public readonly byte PlayerSlot;
        public readonly string JoinToken;

        public BattleReadyData(
            int protocolVersion,
            string matchId,
            string roomId,
            byte playerSlot,
            string joinToken)
        {
            ProtocolVersion = protocolVersion;
            MatchId = matchId;
            RoomId = roomId;
            PlayerSlot = playerSlot;
            JoinToken = joinToken;
        }
    }

    public static class BattleReadyCodec
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        public static BattleReadyData Decode(byte[] data)
        {
            using var stream = new MemoryStream(data, writable: false);
            using var reader = new BinaryReader(stream, Utf8);

            BattleReadyData result = new BattleReadyData(
                reader.ReadInt32(),
                ReadString(reader),
                ReadString(reader),
                reader.ReadByte(),
                ReadString(reader));

            if (result.ProtocolVersion != BattleControlMessageId.CurrentProtocolVersion)
            {
                throw new InvalidDataException(
                    $"BattleReady 协议版本不支持：{result.ProtocolVersion}");
            }

            if (result.PlayerSlot != 1 && result.PlayerSlot != 2)
            {
                throw new InvalidDataException("BattleReady 的 playerSlot 无效");
            }

            if (string.IsNullOrWhiteSpace(result.MatchId)
                || string.IsNullOrWhiteSpace(result.RoomId)
                || string.IsNullOrWhiteSpace(result.JoinToken))
            {
                throw new InvalidDataException("BattleReady 缺少必要字段");
            }

            if (stream.Position != stream.Length)
            {
                throw new InvalidDataException("BattleReady 消息体包含多余数据");
            }

            return result;
        }

        private static string ReadString(BinaryReader reader)
        {
            int length = reader.ReadInt32();
            if (length < 0 || length > 1024 * 1024)
            {
                throw new InvalidDataException("BattleReady 字符串长度非法");
            }

            byte[] bytes = reader.ReadBytes(length);
            if (bytes.Length != length)
            {
                throw new EndOfStreamException("BattleReady 字符串数据不完整");
            }

            return Utf8.GetString(bytes);
        }
    }
}
