using System;
using Infrastructure.Common;
using Infrastructure.Network;

namespace Applications.Bag
{
    /// <summary>
    /// 背包的网络出口：负责发 510、收 511、把结果转成事件。
    /// 全局只保留一个实例，网络监听只在初始化时注册一次，避免一次响应被处理多次。
    /// </summary>
    public sealed class BagGateway
    {
        private static BagGateway _instance;

        public static BagGateway Instance => _instance ??= new BagGateway();

        /// <summary>成功收到并解析出背包数据。</summary>
        public event Action<BagSnapshotResponse> SnapshotReceived;

        /// <summary>服务器返回非 0 结果码，参数即 result。</summary>
        public event Action<int> SnapshotFailed;

        private long _nextRequestId;
        private long _pendingRequestId;
        private bool _listenerRegistered;

        private BagGateway()
        {
        }

        /// <summary>
        /// 发起一次背包快照请求。未连接时不发送，返回 false。
        /// </summary>
        public bool RequestSnapshot()
        {
            EnsureInitialized();

            if (!NetworkManager.Instance.IsConnected)
            {
                LogUtils.Warning("[BagGateway] 网络未连接，跳过背包请求");
                return false;
            }

            _pendingRequestId = ++_nextRequestId;
            byte[] body = BagProtocol.BuildSnapshotRequest(_pendingRequestId);
            NetworkManager.Instance.SendMessage(BagProtocol.SnapshotRequestMessageId, body);
            LogUtils.Info($"[BagGateway] 已发送背包请求 requestId={_pendingRequestId}");
            return true;
        }

        private void EnsureInitialized()
        {
            if (_listenerRegistered)
            {
                return;
            }

            NetworkManager.Instance.AddMessageListener(
                BagProtocol.SnapshotResponseMessageId,
                HandleSnapshotResponse);
            _listenerRegistered = true;
        }

        private void HandleSnapshotResponse(byte[] bodyData)
        {
            BagSnapshotResponse response;
            try
            {
                response = BagProtocol.ParseSnapshotResponse(bodyData);
            }
            catch (Exception exception)
            {
                // 解析失败说明服务端与客户端协议不一致，整包丢弃，等下一次请求。
                LogUtils.Error($"[BagGateway] 背包响应解析失败: {exception.Message}");
                return;
            }

            if (response.RequestId != _pendingRequestId)
            {
                // 过期或重放的响应直接忽略，不能拿它覆盖当前界面。
                LogUtils.Warning(
                    $"[BagGateway] 忽略过期背包响应 requestId={response.RequestId}，当前等待 {_pendingRequestId}");
                return;
            }

            _pendingRequestId = 0;
            if (response.IsSuccess)
            {
                SnapshotReceived?.Invoke(response);
                return;
            }

            LogUtils.Warning($"[BagGateway] 背包请求失败 result={response.Result}");
            SnapshotFailed?.Invoke(response.Result);
        }
    }
}
