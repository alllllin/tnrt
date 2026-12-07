using System;
using System.Collections.Generic;
using Infrastructure.Common;

namespace Infrastructure.Network.Core {
/// <summary>
/// 消息ID路由分发器
/// 根据消息ID将拆包后的消息精准路由到对应业务回调，解耦底层网络与上层业务
/// </summary>
internal class MessageDispatcher {
    // 消息ID -> 回调列表 映射字典
    // 支持一个消息ID对应多个监听回调
    private readonly Dictionary<ushort, List<Action<byte[]>>> _msgListeners
        = new Dictionary<ushort, List<Action<byte[]>>>();
    #region 监听注册与注销
/// <summary>
/// 注册指定消息ID的监听回调
/// </summary>
/// <param name="msgId">消息ID</param>
/// <param name="callback">消息接收回调</param>
    public void AddListener(ushort msgId, Action<byte[]> callback) {
        if (callback == null)
            return;

        // 不存在对应ID的列表则新建
        if (!_msgListeners.TryGetValue(msgId, out var listenerList)) {
            listenerList = new List<Action<byte[]>>();
            _msgListeners[msgId] = listenerList;
        }

        // 重复注册防御
        if (!listenerList.Contains(callback)) {
            listenerList.Add(callback);
        }
    }

/// <summary>
/// 移除指定消息ID的监听回调
/// </summary>
/// <param name="msgId">消息ID</param>
/// <param name="callback">待移除的回调</param>
    public void RemoveListener(ushort msgId, Action<byte[]> callback) {
        if (callback == null)
            return;

        if (!_msgListeners.TryGetValue(msgId, out var listenerList))
            return;

        listenerList.Remove(callback);

        // 列表为空则清理字典条目
        if (listenerList.Count == 0) {
            _msgListeners.Remove(msgId);
        }
    }
    #endregion
    #region 核心分发方法
/// <summary>
/// 分发一条完整消息
/// 根据消息ID路由到所有注册的监听回调
/// </summary>
/// <param name="header">消息头</param>
/// <param name="bodyData">消息体原始字节数据</param>
    public void Dispatch(MessageHeader header, byte[] bodyData)
{
    // 入口空数据防御
    if (bodyData == null)
        return;

    ushort msgId = header.MsgId;
    LogUtils.Info($"[NetTrace] 开始分发 MsgId={msgId}, BodyLength={bodyData.Length}");

    // 无订阅者直接跳过
    if (!_msgListeners.TryGetValue(msgId, out var listenerList))
    {
        LogUtils.Warning($"[NetTrace] MsgId={msgId} 没有注册监听器");
        return;
    }

    // 拷贝列表副本，避免回调内修改集合导致遍历异常
    List<Action<byte[]>> tempList = new List<Action<byte[]>>(listenerList);

    // 遍历执行所有订阅回调
    for (int i = 0; i < tempList.Count; i++)
    {
        tempList[i].Invoke(bodyData);
    }
}
    #endregion
    /// <summary>
/// 清空所有消息的回调订阅
/// </summary>
    public void ClearAllCallbacks() {
        _msgListeners.Clear();
    }
}
}
