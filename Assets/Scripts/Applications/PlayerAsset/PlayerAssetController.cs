using System;
using System.IO;
using Applications.Auth;
using Data.CommonData;
using Infrastructure.Common;
using Infrastructure.EventSystem;
using Infrastructure.Network;
using Infrastructure.HotUpdate;

namespace Applications.PlayerAsset
{
    /// <summary>
    /// 玩家资产模块的业务入口，负责登录后的资产快照请求。
    /// </summary>
    public sealed class PlayerAssetController
    {
        public static PlayerAssetController Instance { get; } =
            new PlayerAssetController();

        public PlayerAssetStore Store { get; } =
            new PlayerAssetStore();

        private bool _isInitialized;
        private bool _requestInFlight;
        private bool _requestIdRangeRequestInFlight;
        private long _requestIdRangeStart;
        private long _requestIdRangeEnd;
        private long _nextRequestId;
        private long _activeRequestId;
        private bool _synthesisRequestInFlight;
        private long _activeSynthesisRequestId;
        private int _activeSynthesisCharacterId;
        private bool _addGoldRequestInFlight;
        private long _activeAddGoldRequestId;
        private bool _gachaRequestInFlight;
        private long _activeGachaRequestId;
        private GachaDrawCount _activeGachaDrawCount;

        private PlayerAssetController()
        {
        }

        public void Init()
        {
            if (_isInitialized)
            {
                return;
            }

            EventBus.Subscribe<LoginResultEvent>(this, OnLoginResult);
            NetworkManager.Instance.AddMessageListener(
                PlayerAssetProtocol.GetSnapshotResponseMessageId,
                OnSnapshotResponse);
            NetworkManager.Instance.AddMessageListener(
                PlayerAssetProtocol.SynthesizeResponseMessageId,
                OnSynthesisResponse);
            NetworkManager.Instance.AddMessageListener(
                PlayerAssetProtocol.AddGoldResponseMessageId,
                OnAddGoldResponse);
            NetworkManager.Instance.AddMessageListener(
                PlayerGachaProtocol.DrawResponseMessageId,
                OnGachaResponse);
            NetworkManager.Instance.AddMessageListener(
                PlayerRequestIdProtocol.AllocateResponseMessageId,
                OnRequestIdRangeResponse);

            _isInitialized = true;
        }

        public void Destroy()
        {
            if (_isInitialized)
            {
                EventBus.UnsubscribeAll(this);
                NetworkManager.Instance.RemoveMessageListener(
                    PlayerAssetProtocol.GetSnapshotResponseMessageId,
                    OnSnapshotResponse);
                NetworkManager.Instance.RemoveMessageListener(
                    PlayerAssetProtocol.SynthesizeResponseMessageId,
                    OnSynthesisResponse);
                NetworkManager.Instance.RemoveMessageListener(
                    PlayerAssetProtocol.AddGoldResponseMessageId,
                    OnAddGoldResponse);
                NetworkManager.Instance.RemoveMessageListener(
                    PlayerGachaProtocol.DrawResponseMessageId,
                    OnGachaResponse);
                NetworkManager.Instance.RemoveMessageListener(
                    PlayerRequestIdProtocol.AllocateResponseMessageId,
                    OnRequestIdRangeResponse);
            }

            Store.Clear();
            _requestInFlight = false;
            _requestIdRangeRequestInFlight = false;
            _requestIdRangeStart = 0;
            _requestIdRangeEnd = 0;
            _nextRequestId = 0;
            _activeRequestId = 0;
            _synthesisRequestInFlight = false;
            _activeSynthesisRequestId = 0;
            _activeSynthesisCharacterId = 0;
            _addGoldRequestInFlight = false;
            _activeAddGoldRequestId = 0;
            _gachaRequestInFlight = false;
            _activeGachaRequestId = 0;
            _activeGachaDrawCount = default;
            _isInitialized = false;
        }

        private void OnLoginResult(LoginResultEvent evt)
        {
            // 登录切换时清空旧账号缓存，避免账号之间串数据。
            Store.Clear();
            _requestInFlight = false;
            _requestIdRangeRequestInFlight = false;
            _requestIdRangeStart = 0;
            _requestIdRangeEnd = 0;
            _nextRequestId = 0;
            _synthesisRequestInFlight = false;
            _activeSynthesisRequestId = 0;
            _activeSynthesisCharacterId = 0;
            _addGoldRequestInFlight = false;
            _activeAddGoldRequestId = 0;
            _gachaRequestInFlight = false;
            _activeGachaRequestId = 0;
            _activeGachaDrawCount = default;

            if (!evt.IsSuccess)
            {
                return;
            }

            RequestRequestIdRange();
        }

        private void RequestRequestIdRange()
        {
            if (!_isInitialized || !NetworkManager.Instance.IsConnected)
            {
                LogUtils.Error("[PlayerAssetController] 无法申请请求编号区间，网络尚未连接");
                return;
            }

            if (_requestIdRangeRequestInFlight)
            {
                return;
            }

            _requestIdRangeRequestInFlight = true;
            // 编号申请和资产快照属于同一段登录后资产加载流程。
            EventBus.Publish(new PlayerAssetLoadStartedEvent(0));

            try
            {
                NetworkManager.Instance.SendMessage(
                    PlayerRequestIdProtocol.AllocateRequestMessageId,
                    PlayerRequestIdProtocol.BuildRequest());
            }
            catch (Exception exception)
            {
                _requestIdRangeRequestInFlight = false;
                LogUtils.Error(
                    $"[PlayerAssetController] 请求编号区间申请失败: {exception.Message}");
                PublishLoadFailed(0, -3, "请求编号区间申请失败");
            }
        }

        private void OnRequestIdRangeResponse(byte[] bodyData)
        {
            try
            {
                PlayerRequestIdRangeResponse response =
                    PlayerRequestIdProtocol.ParseResponse(bodyData);
                if (!_requestIdRangeRequestInFlight)
                {
                    LogUtils.Warning("[PlayerAssetController] 忽略未请求的编号区间响应");
                    return;
                }

                _requestIdRangeRequestInFlight = false;
                if (!response.IsSuccess)
                {
                    LogUtils.Error(
                        $"[PlayerAssetController] 请求编号区间申请失败: {response.ErrorMessage}");
                    PublishLoadFailed(0, response.ErrorCode, response.ErrorMessage);
                    return;
                }

                if (response.StartRequestId <= 0
                    || response.EndRequestId < response.StartRequestId)
                {
                    throw new InvalidDataException("服务器返回的请求编号区间无效");
                }

                _requestIdRangeStart = response.StartRequestId;
                _requestIdRangeEnd = response.EndRequestId;
                _nextRequestId = _requestIdRangeStart;
                RequestSnapshot();
            }
            catch (Exception exception)
            {
                _requestIdRangeRequestInFlight = false;
                LogUtils.Error(
                    $"[PlayerAssetController] 请求编号区间响应处理失败: {exception.Message}");
                PublishLoadFailed(0, -4, "请求编号区间响应处理失败");
            }
        }

        public void RequestSnapshot()
        {
            if (!_isInitialized)
            {
                LogUtils.Error(
                    "[PlayerAssetController] 模块尚未初始化");
                return;
            }

            if (!NetworkManager.Instance.IsConnected)
            {
                LogUtils.Error(
                    "[PlayerAssetController] 网络尚未连接");
                return;
            }

            if (_requestInFlight || _synthesisRequestInFlight
                || _addGoldRequestInFlight || _gachaRequestInFlight)
            {
                return;
            }

            if (!TryAllocateRequestId(out _activeRequestId))
            {
                LogUtils.Error("[PlayerAssetController] 请求编号区间已耗尽，请重新申请区间");
                RequestRequestIdRange();
                return;
            }

            _requestInFlight = true;

            try
            {
                byte[] bodyData =
                    PlayerAssetProtocol.BuildSnapshotRequest(
                        _activeRequestId);

                NetworkManager.Instance.SendMessage(
                    PlayerAssetProtocol.GetSnapshotRequestMessageId,
                    bodyData);
            }
            catch (Exception exception)
            {
                _requestInFlight = false;
                LogUtils.Error(
                    $"[PlayerAssetController] 资产请求发送失败: {exception.Message}");
                PublishLoadFailed(_activeRequestId, -3, "玩家资产请求发送失败");
            }
        }

        private void OnSnapshotResponse(byte[] bodyData)
        {
            try
            {
                PlayerAssetSnapshotResponse response =
                    PlayerAssetProtocol.ParseSnapshotResponse(bodyData);

                if (response.RequestId != _activeRequestId)
                {
                    LogUtils.Warning(
                        $"[PlayerAssetController] 忽略过期资产响应: {response.RequestId}");
                    return;
                }

                _requestInFlight = false;

                if (!response.IsSuccess)
                {
                    Store.Clear();
                    LogUtils.Error(
                        $"[PlayerAssetController] 资产加载失败: {response.ErrorMessage}");
                    PublishLoadFailed(
                        response.RequestId,
                        response.ErrorCode,
                        response.ErrorMessage);
                    return;
                }

                Store.ApplySnapshot(response.Snapshot);
                EventBus.Publish(
                    new PlayerAssetLoadCompletedEvent(response.RequestId));
            }
            catch (Exception exception)
            {
                _requestInFlight = false;
                Store.Clear();
                LogUtils.Error(
                    $"[PlayerAssetController] 资产响应解析失败: {exception.Message}");
                PublishLoadFailed(_activeRequestId, -4, "玩家资产响应解析失败");
            }
        }

        /// <summary>
        /// 发起角色合成请求，实际扣除和解锁由服务器事务完成。
        /// </summary>
        public bool RequestSynthesis(int characterId)
        {
            if (!_isInitialized)
            {
                LogUtils.Error("[PlayerAssetController] 模块尚未初始化");
                return false;
            }

            if (!NetworkManager.Instance.IsConnected)
            {
                LogUtils.Error("[PlayerAssetController] 网络尚未连接");
                return false;
            }

            if (!Store.IsLoaded || characterId <= 0)
            {
                LogUtils.Warning("[PlayerAssetController] 合成请求数据无效");
                return false;
            }

            if (_requestInFlight || _synthesisRequestInFlight
                || _addGoldRequestInFlight || _gachaRequestInFlight)
            {
                LogUtils.Warning("[PlayerAssetController] 已有资产请求正在处理");
                return false;
            }

            if (!TryAllocateRequestId(out long requestId))
            {
                LogUtils.Error("[PlayerAssetController] 请求编号区间已耗尽，无法发送合成请求");
                RequestRequestIdRange();
                return false;
            }

            _activeSynthesisRequestId = requestId;
            _activeSynthesisCharacterId = characterId;
            _synthesisRequestInFlight = true;

            try
            {
                byte[] bodyData = PlayerAssetProtocol.BuildSynthesisRequest(
                    requestId,
                    characterId,
                    Store.AssetRevision);
                NetworkManager.Instance.SendMessage(
                    PlayerAssetProtocol.SynthesizeRequestMessageId,
                    bodyData);
                return true;
            }
            catch (Exception exception)
            {
                _synthesisRequestInFlight = false;
                LogUtils.Error(
                    $"[PlayerAssetController] 合成请求发送失败: {exception.Message}");
                PublishSynthesisFailed(
                    requestId,
                    characterId,
                    -3,
                    "角色合成请求发送失败");
                return false;
            }
        }

        private void OnSynthesisResponse(byte[] bodyData)
        {
            long requestId = _activeSynthesisRequestId;
            try
            {
                PlayerSynthesisResponse response =
                    PlayerAssetProtocol.ParseSynthesisResponse(bodyData);

                if (!_synthesisRequestInFlight
                    || response.RequestId != _activeSynthesisRequestId)
                {
                    LogUtils.Warning(
                        $"[PlayerAssetController] 忽略过期合成响应: {response.RequestId}");
                    return;
                }

                _synthesisRequestInFlight = false;

                if (!response.IsSuccess)
                {
                    PublishSynthesisFailed(
                        response.RequestId,
                        _activeSynthesisCharacterId,
                        response.ErrorCode,
                        response.ErrorMessage);

                    // 版本冲突时以服务器快照重新校正本地缓存。
                    if (response.ErrorCode == PlayerAssetProtocol.AssetRevisionConflictErrorCode)
                    {
                        RequestSnapshot();
                    }

                    return;
                }

                if (response.CharacterId != _activeSynthesisCharacterId
                    || !response.NewlyUnlocked)
                {
                    throw new InvalidOperationException("角色合成响应与请求不匹配");
                }

                Store.ApplySynthesisResult(
                    response.CharacterId,
                    response.ShardItemId,
                    response.RemainingQuantity,
                    response.AssetRevision);

                EventBus.Publish(
                    new PlayerAssetSynthesisCompletedEvent(
                        response.RequestId,
                        response.AssetRevision,
                        response.CharacterId,
                        response.ShardItemId,
                        response.RemainingQuantity));
            }
            catch (Exception exception)
            {
                _synthesisRequestInFlight = false;
                LogUtils.Error(
                    $"[PlayerAssetController] 合成响应处理失败: {exception.Message}");
                PublishSynthesisFailed(
                    requestId,
                    _activeSynthesisCharacterId,
                    -4,
                    "角色合成响应处理失败");
            }
        }

        /// <summary>
        /// 请求服务器按当前热更策略档位增加金币。
        /// </summary>
        public bool RequestAddGold()
        {
            if (!_isInitialized || !NetworkManager.Instance.IsConnected || !Store.IsLoaded)
            {
                LogUtils.Warning("[PlayerAssetController] 当前无法请求增加金币");
                return false;
            }

            if (_requestInFlight || _synthesisRequestInFlight
                || _addGoldRequestInFlight || _gachaRequestInFlight)
            {
                LogUtils.Warning("[PlayerAssetController] 已有资产请求正在处理");
                return false;
            }

            if (!TryAllocateRequestId(out _activeAddGoldRequestId))
            {
                LogUtils.Error("[PlayerAssetController] 请求编号区间已耗尽，无法发送加金币请求");
                RequestRequestIdRange();
                return false;
            }

            _addGoldRequestInFlight = true;

            try
            {
                byte[] bodyData = PlayerAssetProtocol.BuildAddGoldRequest(
                    _activeAddGoldRequestId,
                    HotfixGameplayBridge.GetAddGoldRewardType());
                NetworkManager.Instance.SendMessage(
                    PlayerAssetProtocol.AddGoldRequestMessageId,
                    bodyData);
                return true;
            }
            catch (Exception exception)
            {
                _addGoldRequestInFlight = false;
                LogUtils.Error($"[PlayerAssetController] 加金币请求发送失败: {exception.Message}");
                EventBus.Publish(new PlayerAssetGoldChangeFailedEvent(
                    _activeAddGoldRequestId, -3, "加金币请求发送失败"));
                return false;
            }
        }

        private void OnAddGoldResponse(byte[] bodyData)
        {
            try
            {
                AddGoldResponse response = PlayerAssetProtocol.ParseAddGoldResponse(bodyData);
                if (!_addGoldRequestInFlight || response.RequestId != _activeAddGoldRequestId)
                {
                    LogUtils.Warning($"[PlayerAssetController] 忽略过期加金币响应: {response.RequestId}");
                    return;
                }

                _addGoldRequestInFlight = false;
                if (!response.IsSuccess)
                {
                    EventBus.Publish(new PlayerAssetGoldChangeFailedEvent(
                        response.RequestId, response.ErrorCode, response.ErrorMessage));
                    return;
                }

                Store.ApplyGoldResult(response.Gold, response.AssetRevision);
                EventBus.Publish(new PlayerAssetGoldChangedEvent(
                    response.RequestId, response.Gold, response.AssetRevision));
            }
            catch (Exception exception)
            {
                _addGoldRequestInFlight = false;
                LogUtils.Error($"[PlayerAssetController] 加金币响应处理失败: {exception.Message}");
                EventBus.Publish(new PlayerAssetGoldChangeFailedEvent(
                    _activeAddGoldRequestId, -4, "加金币响应处理失败"));
            }
        }

        public static long GetGachaCost(GachaDrawCount drawCount)
        {
            return PlayerGachaProtocol.GetCost(drawCount);
        }

        /// <summary>
        /// 请求服务器执行单抽或十连。客户端不参与随机，也不提前扣除金币。
        /// </summary>
        public bool RequestGacha(GachaDrawCount drawCount)
        {
            if (!_isInitialized || !NetworkManager.Instance.IsConnected
                || !Store.IsLoaded)
            {
                LogUtils.Warning("[PlayerAssetController] 当前无法请求抽卡");
                return false;
            }

            if (!PlayerGachaProtocol.IsValidDrawCount(drawCount))
            {
                LogUtils.Warning("[PlayerAssetController] 抽卡次数无效");
                return false;
            }

            long cost = PlayerGachaProtocol.GetCost(drawCount);
            if (Store.Gold < cost)
            {
                LogUtils.Warning("[PlayerAssetController] 金币不足，无法抽卡");
                EventBus.Publish(new PlayerAssetGachaFailedEvent(
                    0, drawCount, -5, "金币不足"));
                return false;
            }

            if (_requestInFlight || _synthesisRequestInFlight
                || _addGoldRequestInFlight || _gachaRequestInFlight)
            {
                LogUtils.Warning("[PlayerAssetController] 已有资产请求正在处理");
                return false;
            }

            if (!TryAllocateRequestId(out long requestId))
            {
                LogUtils.Error("[PlayerAssetController] 请求编号区间已耗尽，无法发送抽卡请求");
                RequestRequestIdRange();
                return false;
            }

            _activeGachaRequestId = requestId;
            _activeGachaDrawCount = drawCount;
            _gachaRequestInFlight = true;

            try
            {
                byte[] bodyData = PlayerGachaProtocol.BuildRequest(
                    requestId,
                    drawCount,
                    Store.AssetRevision);
                NetworkManager.Instance.SendMessage(
                    PlayerGachaProtocol.DrawRequestMessageId,
                    bodyData);
                return true;
            }
            catch (Exception exception)
            {
                _gachaRequestInFlight = false;
                LogUtils.Error(
                    $"[PlayerAssetController] 抽卡请求发送失败: {exception.Message}");
                PublishGachaFailed(
                    requestId,
                    drawCount,
                    -3,
                    "抽卡请求发送失败");
                return false;
            }
        }

        private void OnGachaResponse(byte[] bodyData)
        {
            long requestId = _activeGachaRequestId;
            GachaDrawCount drawCount = _activeGachaDrawCount;
            bool requestMatched = false;

            try
            {
                GachaResponse response = PlayerGachaProtocol.ParseResponse(bodyData);

                if (!_gachaRequestInFlight
                    || response.RequestId != _activeGachaRequestId)
                {
                    LogUtils.Warning(
                        $"[PlayerAssetController] 忽略过期抽卡响应: {response.RequestId}");
                    return;
                }

                requestMatched = true;
                _gachaRequestInFlight = false;

                if (!response.IsSuccess)
                {
                    PublishGachaFailed(
                        response.RequestId,
                        drawCount,
                        response.ErrorCode,
                        response.ErrorMessage);

                    if (response.ErrorCode == PlayerAssetProtocol.AssetRevisionConflictErrorCode)
                    {
                        RequestSnapshot();
                    }

                    return;
                }

                if (response.Results == null
                    || response.Results.Count != (int)drawCount)
                {
                    throw new InvalidOperationException("抽卡结果数量与请求不匹配");
                }

                Store.ApplyGachaResult(
                    response.Gold,
                    response.AssetRevision,
                    response.Results);

                EventBus.Publish(new PlayerAssetGachaCompletedEvent(
                    response.RequestId,
                    drawCount,
                    response.Gold,
                    response.AssetRevision,
                    response.Results));
            }
            catch (Exception exception)
            {
                _gachaRequestInFlight = false;
                LogUtils.Error(
                    $"[PlayerAssetController] 抽卡响应处理失败: {exception.Message}");
                if (requestMatched)
                {
                    RequestSnapshot();
                }
                PublishGachaFailed(
                    requestId,
                    drawCount,
                    -4,
                    "抽卡响应处理失败");
            }
        }

        private static void PublishSynthesisFailed(
            long requestId,
            int characterId,
            int errorCode,
            string errorMessage)
        {
            EventBus.Publish(
                new PlayerAssetSynthesisFailedEvent(
                    requestId,
                    characterId,
                    errorCode,
                    errorMessage));
        }

        private bool TryAllocateRequestId(out long requestId)
        {
            requestId = 0;
            if (_requestIdRangeRequestInFlight
                || _requestIdRangeStart <= 0
                || _nextRequestId < _requestIdRangeStart
                || _nextRequestId > _requestIdRangeEnd)
            {
                return false;
            }

            requestId = _nextRequestId;
            _nextRequestId++;
            return true;
        }

        private static void PublishLoadFailed(
            long requestId,
            int errorCode,
            string errorMessage)
        {
            EventBus.Publish(
                new PlayerAssetLoadFailedEvent(
                    requestId,
                    errorCode,
                    errorMessage));
        }

        private static void PublishGachaFailed(
            long requestId,
            GachaDrawCount drawCount,
            int errorCode,
            string errorMessage)
        {
            EventBus.Publish(new PlayerAssetGachaFailedEvent(
                requestId,
                drawCount,
                errorCode,
                errorMessage));
        }
    }
}
