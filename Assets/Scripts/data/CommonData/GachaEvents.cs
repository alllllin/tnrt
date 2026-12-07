using System.Collections.Generic;

namespace Data.CommonData
{
    /// <summary>
    /// 服务器确认抽卡成功后发布，携带本次资产增量和抽卡结果。
    /// </summary>
    public sealed class PlayerAssetGachaCompletedEvent
    {
        public long RequestId { get; }
        public GachaDrawCount DrawCount { get; }
        public long Gold { get; }
        public long AssetRevision { get; }
        public IReadOnlyList<GachaDrawResult> Results { get; }

        public PlayerAssetGachaCompletedEvent(
            long requestId,
            GachaDrawCount drawCount,
            long gold,
            long assetRevision,
            IReadOnlyList<GachaDrawResult> results)
        {
            RequestId = requestId;
            DrawCount = drawCount;
            Gold = gold;
            AssetRevision = assetRevision;
            Results = results;
        }
    }

    /// <summary>
    /// 抽卡请求被服务器拒绝或客户端处理响应失败时发布。
    /// </summary>
    public sealed class PlayerAssetGachaFailedEvent
    {
        public long RequestId { get; }
        public GachaDrawCount DrawCount { get; }
        public int ErrorCode { get; }
        public string ErrorMessage { get; }

        public PlayerAssetGachaFailedEvent(
            long requestId,
            GachaDrawCount drawCount,
            int errorCode,
            string errorMessage)
        {
            RequestId = requestId;
            DrawCount = drawCount;
            ErrorCode = errorCode;
            ErrorMessage = errorMessage;
        }
    }
}
