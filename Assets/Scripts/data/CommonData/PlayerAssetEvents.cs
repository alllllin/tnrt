namespace Data.CommonData
{
    /// <summary>
    /// 玩家资产开始从服务端加载。
    /// </summary>
    public sealed class PlayerAssetLoadStartedEvent
    {
        public long RequestId { get; }

        public PlayerAssetLoadStartedEvent(long requestId)
        {
            RequestId = requestId;
        }
    }

    /// <summary>
    /// 玩家资产加载完成。
    /// </summary>
    public sealed class PlayerAssetLoadCompletedEvent
    {
        public long RequestId { get; }

        public PlayerAssetLoadCompletedEvent(long requestId)
        {
            RequestId = requestId;
        }
    }

    /// <summary>
    /// 玩家资产加载失败。
    /// </summary>
    public sealed class PlayerAssetLoadFailedEvent
    {
        public long RequestId { get; }
        public int ErrorCode { get; }
        public string ErrorMessage { get; }

        public PlayerAssetLoadFailedEvent(
            long requestId,
            int errorCode,
            string errorMessage)
        {
            RequestId = requestId;
            ErrorCode = errorCode;
            ErrorMessage = errorMessage;
        }
    }

    /// <summary>
    /// 服务器完成角色合成后发布，携带本次资产增量结果。
    /// </summary>
    public sealed class PlayerAssetSynthesisCompletedEvent
    {
        public long RequestId { get; }
        public long AssetRevision { get; }
        public int CharacterId { get; }
        public int ShardItemId { get; }
        public long RemainingQuantity { get; }

        public PlayerAssetSynthesisCompletedEvent(
            long requestId,
            long assetRevision,
            int characterId,
            int shardItemId,
            long remainingQuantity)
        {
            RequestId = requestId;
            AssetRevision = assetRevision;
            CharacterId = characterId;
            ShardItemId = shardItemId;
            RemainingQuantity = remainingQuantity;
        }
    }

    /// <summary>
    /// 服务器拒绝角色合成或客户端解析合成响应失败时发布。
    /// </summary>
    public sealed class PlayerAssetSynthesisFailedEvent
    {
        public long RequestId { get; }
        public int CharacterId { get; }
        public int ErrorCode { get; }
        public string ErrorMessage { get; }

        public PlayerAssetSynthesisFailedEvent(
            long requestId,
            int characterId,
            int errorCode,
            string errorMessage)
        {
            RequestId = requestId;
            CharacterId = characterId;
            ErrorCode = errorCode;
            ErrorMessage = errorMessage;
        }
    }

    /// <summary>
    /// 服务器确认金币变更后发布。
    /// </summary>
    public sealed class PlayerAssetGoldChangedEvent
    {
        public long RequestId { get; }
        public long Gold { get; }
        public long AssetRevision { get; }

        public PlayerAssetGoldChangedEvent(long requestId, long gold, long assetRevision)
        {
            RequestId = requestId;
            Gold = gold;
            AssetRevision = assetRevision;
        }
    }

    public sealed class PlayerAssetGoldChangeFailedEvent
    {
        public long RequestId { get; }
        public int ErrorCode { get; }
        public string ErrorMessage { get; }

        public PlayerAssetGoldChangeFailedEvent(long requestId, int errorCode, string errorMessage)
        {
            RequestId = requestId;
            ErrorCode = errorCode;
            ErrorMessage = errorMessage;
        }
    }
}
