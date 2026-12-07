using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Applications.Character
{
    /// <summary>
    /// 角色快照协议（512 请求 / 513 响应）的编解码。字段与顺序见 docs/Character-Contract.md。
    ///
    /// 512 请求体：requestId(8)
    /// 513 响应体：requestId(8) + result(4) + count(4) + count × characterId(4)
    /// 失败响应同样使用 513 布局，count 为 0。
    /// </summary>
    public static class CharacterProtocol
    {
        public const ushort SnapshotRequestMessageId = 512;
        public const ushort SnapshotResponseMessageId = 513;

        private const int MaxCharacterCount = 1024;
        private const int SnapshotRequestLength = sizeof(long);
        private const int ResponseHeaderLength = sizeof(long) + sizeof(int) + sizeof(int);
        private const int CharacterIdLength = sizeof(int);

        /// <summary>
        /// 构造 512 请求体。requestId 由调用方分配，服务端会原样回填。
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
        /// 解析 513 响应体。任何结构性问题都抛 InvalidDataException，交由调用方记录并丢弃该包。
        /// </summary>
        public static CharacterSnapshotResponse ParseSnapshotResponse(byte[] bodyData)
        {
            if (bodyData == null || bodyData.Length < ResponseHeaderLength)
            {
                throw new InvalidDataException("角色响应为空或长度不足");
            }

            using (MemoryStream stream = new MemoryStream(bodyData))
            using (BinaryReader reader = new BinaryReader(stream, Encoding.UTF8))
            {
                long requestId = reader.ReadInt64();
                int result = reader.ReadInt32();
                int count = reader.ReadInt32();

                if (count < 0 || count > MaxCharacterCount)
                {
                    throw new InvalidDataException($"角色数量超出范围: {count}");
                }

                // 先按声明长度算一遍总长，截断和多出来的字节都在这里拦下。
                int expectedLength = ResponseHeaderLength + count * CharacterIdLength;
                if (bodyData.Length != expectedLength)
                {
                    throw new InvalidDataException(
                        $"角色响应长度不匹配: 期望 {expectedLength}，实际 {bodyData.Length}");
                }

                if (result != 0)
                {
                    return new CharacterSnapshotResponse(
                        requestId,
                        result,
                        Array.Empty<int>());
                }

                List<int> characterIds = new List<int>(count);
                HashSet<int> seenIds = new HashSet<int>();

                for (int index = 0; index < count; index++)
                {
                    int characterId = reader.ReadInt32();

                    if (characterId <= 0)
                    {
                        throw new InvalidDataException($"角色 id 无效: {characterId}");
                    }

                    // 同一个角色在一条响应里只应出现一次。
                    if (!seenIds.Add(characterId))
                    {
                        throw new InvalidDataException($"角色 id 重复: {characterId}");
                    }

                    characterIds.Add(characterId);
                }

                return new CharacterSnapshotResponse(requestId, result, characterIds);
            }
        }
    }
}
