using System;
using System.IO;
using System.Text;

namespace BattleControlProtocol
{
    /// <summary>
    /// GameServer 与 BattleServer 控制通道使用的消息编号。
    /// 该协议不承载实时战斗 Tick 数据。
    /// </summary>
    public static class BattleControlMessageId
    {
        public const int CurrentProtocolVersion = 1;
        public const ushort ControlHello = 401;
        public const ushort BattleMatchSetup = 402;
        public const ushort BattleServerReady = 403;
        public const ushort BattleFinish = 404;
        public const ushort BattleFinishAck = 405;
    }

    public readonly struct ControlHello
    {
        public readonly int ProtocolVersion;
        public readonly string MatchId;
        public readonly string ServerInstanceId;
        public readonly string ControlToken;

        public ControlHello(
            int protocolVersion,
            string matchId,
            string serverInstanceId,
            string controlToken)
        {
            ProtocolVersion = protocolVersion;
            MatchId = matchId;
            ServerInstanceId = serverInstanceId;
            ControlToken = controlToken;
        }
    }

    /// <summary>
    /// 控制协议中的玩家初始化数据，不包含 CharacterDefinition。
    /// </summary>
    public readonly struct BattleParticipantSetup
    {
        public readonly string PlayerId;
        public readonly int CharacterId;
        public readonly string JoinToken;

        public BattleParticipantSetup(
            string playerId,
            int characterId,
            string joinToken)
        {
            PlayerId = playerId;
            CharacterId = characterId;
            JoinToken = joinToken;
        }
    }

    public readonly struct BattleMatchSetup
    {
        public readonly int ProtocolVersion;
        public readonly string MatchId;
        public readonly string RoomId;
        public readonly string BattleConfigVersion;
        public readonly BattleParticipantSetup PlayerA;
        public readonly BattleParticipantSetup PlayerB;

        public BattleMatchSetup(
            int protocolVersion,
            string matchId,
            string roomId,
            string battleConfigVersion,
            BattleParticipantSetup playerA,
            BattleParticipantSetup playerB)
        {
            ProtocolVersion = protocolVersion;
            MatchId = matchId;
            RoomId = roomId;
            BattleConfigVersion = battleConfigVersion;
            PlayerA = playerA;
            PlayerB = playerB;
        }
    }

    public readonly struct BattleServerReady
    {
        public readonly int ProtocolVersion;
        public readonly string MatchId;
        public readonly string RoomId;
        public readonly string ServerInstanceId;

        public BattleServerReady(
            int protocolVersion,
            string matchId,
            string roomId,
            string serverInstanceId)
        {
            ProtocolVersion = protocolVersion;
            MatchId = matchId;
            RoomId = roomId;
            ServerInstanceId = serverInstanceId;
        }
    }

    /// <summary>
    /// BattleServer 在双方客户端完成 ResultAck 后通知 GameServer。
    /// Outcome 使用 int，避免控制协议依赖战斗业务枚举。
    /// </summary>
    public readonly struct BattleFinish
    {
        public readonly int ProtocolVersion;
        public readonly string MatchId;
        public readonly string RoomId;
        public readonly string ServerInstanceId;
        public readonly int Outcome;
        public readonly int SimulationTick;

        public BattleFinish(
            int protocolVersion,
            string matchId,
            string roomId,
            string serverInstanceId,
            int outcome,
            int simulationTick)
        {
            ProtocolVersion = protocolVersion;
            MatchId = matchId;
            RoomId = roomId;
            ServerInstanceId = serverInstanceId;
            Outcome = outcome;
            SimulationTick = simulationTick;
        }
    }

    /// <summary>
    /// GameServer 清理 BattleMatchRecord 后返回的结束确认。
    /// </summary>
    public readonly struct BattleFinishAck
    {
        public readonly int ProtocolVersion;
        public readonly string MatchId;
        public readonly string RoomId;
        public readonly string ServerInstanceId;
        public readonly bool Accepted;

        public BattleFinishAck(
            int protocolVersion,
            string matchId,
            string roomId,
            string serverInstanceId,
            bool accepted)
        {
            ProtocolVersion = protocolVersion;
            MatchId = matchId;
            RoomId = roomId;
            ServerInstanceId = serverInstanceId;
            Accepted = accepted;
        }
    }

    /// <summary>
    /// 控制消息体的编码与解码。外层消息头继续使用现有的消息 ID + 长度格式。
    /// </summary>
    public static class BattleControlCodec
    {
        public static byte[] EncodeControlHello(ControlHello message)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Encoding.UTF8);

            writer.Write(message.ProtocolVersion);
            WriteString(writer, message.MatchId);
            WriteString(writer, message.ServerInstanceId);
            WriteString(writer, message.ControlToken);

            return stream.ToArray();
        }

        public static ControlHello DecodeControlHello(byte[] data)
        {
            using var stream = new MemoryStream(data);
            using var reader = new BinaryReader(stream, Encoding.UTF8);

            return new ControlHello(
                reader.ReadInt32(),
                ReadString(reader),
                ReadString(reader),
                ReadString(reader));
        }

        public static byte[] EncodeBattleMatchSetup(BattleMatchSetup message)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Encoding.UTF8);

            writer.Write(message.ProtocolVersion);
            WriteString(writer, message.MatchId);
            WriteString(writer, message.RoomId);
            WriteString(writer, message.BattleConfigVersion);
            WriteParticipant(writer, message.PlayerA);
            WriteParticipant(writer, message.PlayerB);

            return stream.ToArray();
        }

        public static BattleMatchSetup DecodeBattleMatchSetup(byte[] data)
        {
            using var stream = new MemoryStream(data);
            using var reader = new BinaryReader(stream, Encoding.UTF8);

            return new BattleMatchSetup(
                reader.ReadInt32(),
                ReadString(reader),
                ReadString(reader),
                ReadString(reader),
                ReadParticipant(reader),
                ReadParticipant(reader));
        }

        public static byte[] EncodeBattleServerReady(BattleServerReady message)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Encoding.UTF8);

            writer.Write(message.ProtocolVersion);
            WriteString(writer, message.MatchId);
            WriteString(writer, message.RoomId);
            WriteString(writer, message.ServerInstanceId);

            return stream.ToArray();
        }

        public static BattleServerReady DecodeBattleServerReady(byte[] data)
        {
            using var stream = new MemoryStream(data);
            using var reader = new BinaryReader(stream, Encoding.UTF8);

            return new BattleServerReady(
                reader.ReadInt32(),
                ReadString(reader),
                ReadString(reader),
                ReadString(reader));
        }

        public static byte[] EncodeBattleFinish(BattleFinish message)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Encoding.UTF8);

            writer.Write(message.ProtocolVersion);
            WriteString(writer, message.MatchId);
            WriteString(writer, message.RoomId);
            WriteString(writer, message.ServerInstanceId);
            writer.Write(message.Outcome);
            writer.Write(message.SimulationTick);

            return stream.ToArray();
        }

        public static BattleFinish DecodeBattleFinish(byte[] data)
        {
            using var stream = new MemoryStream(data);
            using var reader = new BinaryReader(stream, Encoding.UTF8);

            return new BattleFinish(
                reader.ReadInt32(),
                ReadString(reader),
                ReadString(reader),
                ReadString(reader),
                reader.ReadInt32(),
                reader.ReadInt32());
        }

        public static byte[] EncodeBattleFinishAck(BattleFinishAck message)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Encoding.UTF8);

            writer.Write(message.ProtocolVersion);
            WriteString(writer, message.MatchId);
            WriteString(writer, message.RoomId);
            WriteString(writer, message.ServerInstanceId);
            writer.Write(message.Accepted);

            return stream.ToArray();
        }

        public static BattleFinishAck DecodeBattleFinishAck(byte[] data)
        {
            using var stream = new MemoryStream(data);
            using var reader = new BinaryReader(stream, Encoding.UTF8);

            return new BattleFinishAck(
                reader.ReadInt32(),
                ReadString(reader),
                ReadString(reader),
                ReadString(reader),
                reader.ReadBoolean());
        }

        private static void WriteParticipant(
            BinaryWriter writer,
            BattleParticipantSetup participant)
        {
            WriteString(writer, participant.PlayerId);
            writer.Write(participant.CharacterId);
            WriteString(writer, participant.JoinToken);
        }

        private static BattleParticipantSetup ReadParticipant(BinaryReader reader)
        {
            return new BattleParticipantSetup(
                ReadString(reader),
                reader.ReadInt32(),
                ReadString(reader));
        }

        private static void WriteString(BinaryWriter writer, string value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(value ?? string.Empty);
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }

        private static string ReadString(BinaryReader reader)
        {
            int length = reader.ReadInt32();

            if (length < 0 || length > 1024 * 1024)
            {
                throw new InvalidDataException("战斗控制协议字符串长度非法");
            }

            byte[] bytes = reader.ReadBytes(length);
            if (bytes.Length != length)
            {
                throw new EndOfStreamException("战斗控制协议字符串数据不完整");
            }

            return Encoding.UTF8.GetString(bytes);
        }
    }
}
