using UnityEngine;
using Infrastructure.Common;
using Infrastructure.EventSystem;
using Data.CommonData;
using System;
using System.IO;
using System.Text;
using Infrastructure.Network;
using Applications.Battle.Network.Protocol;

namespace Applications.MatchModule
{
    /// <summary>
    /// 匹配管理器
    /// 全局匹配业务唯一入口，纯业务编排，零UI逻辑
    /// 所有输入输出通过事件总线，状态内部维护
    /// </summary>
    public class MatchManager : MonoSingleton<MatchManager>
    {
        /// <summary>
        /// 当前匹配状态（对外只读）
        /// </summary>
        public MatchState CurrentState { get; private set; }

        /// <summary>
        /// 当前匹配对应的本地加入凭证，供后续 Battle 网络适配层使用。
        /// </summary>
        public string CurrentJoinToken { get; private set; } = string.Empty;

        private bool _isInitialized;

        // 匹配相关消息ID（对齐服务端协议）
        private const ushort MatchStartReqMsgId = 301;
        private const ushort MatchStartRspMsgId = 302;
        private const ushort MatchCancelReqMsgId = 303;
        private const ushort MatchCancelRspMsgId = 304;
        private const ushort MatchSuccessNtfMsgId = 305;
        private const ushort BattleReadyNtfMsgId = 306;
        /// <summary>
        /// 初始化匹配模块
        /// 由GameRoot全局初始化时调用
        /// </summary>
        public void Init()
        {
            if (_isInitialized)
            {
                LogUtils.Warning("[MatchManager] 重复初始化，跳过");
                return;
            }

            CurrentState = MatchState.None;
            
            EventBus.Subscribe<MatchStartRequestEvent>(this, OnMatchStartRequest);
            EventBus.Subscribe<MatchCancelRequestEvent>(this, OnMatchCancelRequest);

            NetworkManager.Instance.AddMessageListener(MatchStartRspMsgId, OnMatchStartResponse);
            NetworkManager.Instance.AddMessageListener(MatchCancelRspMsgId, OnMatchCancelResponse);
            NetworkManager.Instance.AddMessageListener(MatchSuccessNtfMsgId, OnMatchSuccessNotify);
            NetworkManager.Instance.AddMessageListener(BattleReadyNtfMsgId, OnBattleReadyNotify);
            _isInitialized = true;
            LogUtils.Info("[MatchManager] 初始化完成");
        }

        #region 事件响应
        /// <summary>
        /// 开始匹配请求事件响应
        /// </summary>
        private void OnMatchStartRequest(MatchStartRequestEvent evt)
        {
            if (CurrentState == MatchState.Matching)
            {
                LogUtils.Warning("[MatchManager] 当前已在匹配中，忽略重复请求");
                return;
            }

            LogUtils.Info("[MatchManager] 收到开始匹配请求");
            StartMatchInternal();
        }

        /// <summary>
        /// 取消匹配请求事件响应
        /// </summary>
        private void OnMatchCancelRequest(MatchCancelRequestEvent evt)
        {
            if (CurrentState != MatchState.Matching)
            {
                LogUtils.Warning("[MatchManager] 当前不在匹配中，忽略取消请求");
                return;
            }

            LogUtils.Info("[MatchManager] 收到取消匹配请求");
            CancelMatchInternal();
        }
        #endregion

        #region 内部业务逻辑
        /// <summary>
        /// 内部执行开始匹配
        /// </summary>
        private void StartMatchInternal()
        {
            CurrentState = MatchState.Matching;
            CurrentJoinToken = string.Empty;
            try
            {
                byte[] bodyData = SerializeEmptyRequest();
                NetworkManager.Instance.SendMessage(MatchStartReqMsgId, bodyData);
                LogUtils.Info("[MatchManager] 已发起匹配请求");
            }
            catch (Exception e)
            {
                CurrentState = MatchState.None;
                EventBus.Publish(new MatchResultEvent
                {
                    IsSuccess = false,
                    ErrorMsg = $"匹配请求发送失败：{e.Message}"
                });
                LogUtils.Error($"[MatchManager] 匹配请求发送异常：{e.Message}");
            }

            
        }

        /// <summary>
        /// 内部执行取消匹配
        /// </summary>
        private void CancelMatchInternal()
        {
            try
            {
                byte[] bodyData = SerializeEmptyRequest();
                NetworkManager.Instance.SendMessage(MatchCancelReqMsgId, bodyData);
                LogUtils.Info("[MatchManager] 已发送取消匹配请求");
            }
            catch (Exception e)
            {
                CurrentState = MatchState.None;
                EventBus.Publish(new MatchResultEvent
                {
                    IsSuccess = false,
                    ErrorMsg = $"取消请求发送失败：{e.Message}"
                });
                LogUtils.Error($"[MatchManager] 取消请求发送异常：{e.Message}");
            }
        }
        /// <summary>
        /// 销毁匹配模块
        /// 由GameRoot退出时调用
        /// </summary>
        #endregion

        #region 网络响应处理
        //跳回状态有无错误有待商榷
        private void OnMatchStartResponse(byte[] bodyData)
        {
            try
            {
                (bool isSuccess, string errorMsg) = DeserializeCommonResponse(bodyData);
                if (!isSuccess)
                {
                     // 入队失败，回退状态
                    CurrentState = MatchState.None;
                    EventBus.Publish(new MatchResultEvent
                    {
                        IsSuccess = false,
                        ErrorMsg = errorMsg
                    });
                    LogUtils.Warning($"[MatchManager] 匹配入队失败：{errorMsg}");
                }
            }
            catch (Exception e)
            {
                CurrentState = MatchState.None;
                EventBus.Publish(new MatchResultEvent
                {
                    IsSuccess = false,
                    ErrorMsg = $"匹配响应解析失败：{e.Message}"
                });
                LogUtils.Error($"[MatchManager] 302响应解析异常：{e.Message}");
            }
        }
        private void OnMatchCancelResponse(byte[] bodyData)
        {
            LogUtils.Info($"[NetTrace] MatchManager收到304回包，BodyLength={bodyData?.Length ?? -1}");
            try
            {
                (bool isSuccess, string errorMsg) = DeserializeCommonResponse(bodyData);
                CurrentState = MatchState.None;
                EventBus.Publish(new MatchResultEvent
                {
                    IsSuccess = false,
                    ErrorMsg = isSuccess ? "已取消匹配" : errorMsg
                });
                 LogUtils.Info(isSuccess 
                    ? "[MatchManager] 匹配已取消" 
                    : $"[MatchManager] 取消匹配失败：{errorMsg}");

            }
            catch (Exception e)
            {
                //这里同理，取消匹配失败为什么能返回空闲？
                CurrentState = MatchState.None;
                EventBus.Publish(new MatchResultEvent
                {
                    IsSuccess = false,
                    ErrorMsg = $"取消响应解析失败：{e.Message}"
                });
                LogUtils.Error($"[MatchManager] 304响应解析异常：{e.Message}");
                LogUtils.Error($"[NetTrace] 304回包解析异常: {e}");
            }
        }
        private void OnMatchSuccessNotify(byte[] bodyData)
        {
            try
            {
                (string opponentAccount, string roomId, string joinToken) =
                    DeserializeMatchSuccessNotify(bodyData);
                
                CurrentState = MatchState.Success;
                CurrentJoinToken = joinToken;
                LogUtils.Info(
    $"[MatchManager] 已收到本地 joinToken，长度：{CurrentJoinToken.Length}");
                EventBus.Publish(new MatchResultEvent
                {
                    IsSuccess = true,
                    ErrorMsg = string.Empty,
                    OpponentAccount = opponentAccount,
                    RoomId = roomId,
                    JoinToken = joinToken
                });
                LogUtils.Info($"[MatchManager] 匹配成功，对手：{opponentAccount}，房间：{roomId}");
            }
            catch (Exception e)
            {
                CurrentState = MatchState.None;
                 EventBus.Publish(new MatchResultEvent
                {
                    IsSuccess = false,
                    ErrorMsg = $"匹配成功通知解析失败：{e.Message}"
                });
                LogUtils.Error($"[MatchManager] 305通知解析异常：{e.Message}");
            }
        }

        private void OnBattleReadyNotify(byte[] bodyData)
        {
            try
            {
                BattleReadyData ready = BattleReadyCodec.Decode(bodyData);
                CurrentState = MatchState.Success;
                CurrentJoinToken = ready.JoinToken;

                EventBus.Publish(new BattleReadyEvent
                {
                    MatchId = ready.MatchId,
                    RoomId = ready.RoomId,
                    PlayerSlot = ready.PlayerSlot,
                    JoinToken = ready.JoinToken
                });

                LogUtils.Info(
                    $"[MatchManager] BattleReady 接收成功：matchId={ready.MatchId}，" +
                    $"roomId={ready.RoomId}，playerSlot={ready.PlayerSlot}，" +
                    $"joinTokenLength={ready.JoinToken.Length}");
            }
            catch (Exception e)
            {
                LogUtils.Error($"[MatchManager] BattleReady 解析失败：{e.Message}");
            }
        }
        #endregion
        #region 序列化与反序列化
        private byte[] SerializeEmptyRequest()
        {
            return new byte[0];
        }
        private (bool IsSuccess, string ErrorMsg) DeserializeCommonResponse(byte[] data)
        {
            using (var ms = new MemoryStream(data))
            using (var reader = new BinaryReader(ms, Encoding.UTF8))
            {
                bool isSuccess = reader.ReadBoolean();
                int msgLen = reader.ReadInt32();
                string errorMsg = string.Empty;

                if (msgLen > 0)
                {
                    byte[] msgBytes = reader.ReadBytes(msgLen);
                    errorMsg = Encoding.UTF8.GetString(msgBytes);
                }
                return (isSuccess, errorMsg);
            }
        }
        private (string OpponentAccount, string RoomId, string JoinToken) DeserializeMatchSuccessNotify(byte[] data)
        {
            using (var ms = new MemoryStream(data))
            using (var reader = new BinaryReader(ms, Encoding.UTF8))
            {
                int opponentLen = reader.ReadInt32();
                string opponentAccount = Encoding.UTF8.GetString(reader.ReadBytes(opponentLen));

                int roomIdLen = reader.ReadInt32();
                string roomId = Encoding.UTF8.GetString(reader.ReadBytes(roomIdLen));

                int joinTokenLen = reader.ReadInt32();
                string joinToken = Encoding.UTF8.GetString(reader.ReadBytes(joinTokenLen));

                if (string.IsNullOrWhiteSpace(joinToken))
                {
                    throw new InvalidDataException("匹配成功通知缺少 joinToken");
                }

                return (opponentAccount, roomId, joinToken);
            }
        }
        #endregion
        public void Dispose()
        {
            if (!_isInitialized) return;

            if (CurrentState == MatchState.Matching)
            {
                CancelMatchInternal();
            }

            EventBus.UnsubscribeAll(this);

            NetworkManager.Instance.RemoveMessageListener(MatchStartRspMsgId, OnMatchStartResponse);
            NetworkManager.Instance.RemoveMessageListener(MatchCancelRspMsgId, OnMatchCancelResponse);
            NetworkManager.Instance.RemoveMessageListener(MatchSuccessNtfMsgId, OnMatchSuccessNotify);
            NetworkManager.Instance.RemoveMessageListener(BattleReadyNtfMsgId, OnBattleReadyNotify);

            CurrentState = MatchState.None;
            CurrentJoinToken = string.Empty;
            _isInitialized = false;

            LogUtils.Info("[MatchManager] 销毁完成");
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            Dispose();
        }
    }
}
