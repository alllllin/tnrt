using System.Collections.Generic;

namespace Applications.Character
{
    /// <summary>
    /// 513 响应的解析结果：只有已解锁角色的 id，名称/图标/星级由客户端查角色配置。
    /// </summary>
    public sealed class CharacterSnapshotResponse
    {
        public long RequestId { get; }
        public int Result { get; }
        public IReadOnlyList<int> CharacterIds { get; }

        public CharacterSnapshotResponse(
            long requestId,
            int result,
            IReadOnlyList<int> characterIds)
        {
            RequestId = requestId;
            Result = result;
            CharacterIds = characterIds;
        }

        public bool IsSuccess => Result == 0;
    }
}
