using System;
using System.Collections.Generic;
using Infrastructure.Common;
/*
随着项目深入，可以升级为Token 模式或者弱引用自动清理
*/
namespace Infrastructure.EventSystem {
public static class EventBus {


    // 核心存储：事件类型 -> 该事件的所有订阅者回调列表
    // 比如：HpChangedEvent 对应  [血条UI的回调, 伤害数字UI的回调, 音效的回调]
    //缺陷：线程不安全，不过够用。
    private static readonly Dictionary<Type, Delegate> _handlerMap = new
    Dictionary<Type, Delegate>();
    // 记录每个订阅者对象注册过的所有事件与回调，用于批量注销
    private static readonly
    Dictionary<object, List<(Type eventType, Delegate handler)>> _subscriberMap =
        new Dictionary<object, List<(Type, Delegate)>>();

    public static void Subscribe<T>(object subscriber, Action<T> handler) {
        if (subscriber == null) return;
        // 1. 获取当前事件的类型（比如 T 是 HpChangedEvent，就拿到它的Type）
        Type eventType = typeof(T);

        // 2. 如果字典里还没有这个事件，就先加进去
        if (!_handlerMap.ContainsKey(eventType)) {
            _handlerMap[eventType] = handler;
        } else {
            // 3. 如果已经有了，就把新回调合并进去（Delegate.Combine 相当于往列表里加元素）
            _handlerMap[eventType] = Delegate.Combine(_handlerMap[eventType], handler);
        }
        // 2. 同步记录到订阅者映射表
        if (!_subscriberMap.ContainsKey(subscriber)) {
            _subscriberMap[subscriber] = new List<(Type, Delegate)>();
        }
        _subscriberMap[subscriber].Add((eventType, handler));
    }
    public static void Publish<T>(T eventData) {
        Type eventType = typeof(T);

        if (!_handlerMap.TryGetValue(eventType, out var handlers))
            return;

        // 拆分委托链，逐个调用并做异常隔离
        var invocationList = handlers.GetInvocationList();
        foreach (var del in invocationList) {
            try {
                ((Action<T>)del)?.Invoke(eventData);
            } catch (Exception e) {
                // 单个订阅者出错只打日志，不影响其他订阅者
                LogUtils.Error(
                    $"[EventBus] 事件 {eventType.Name} 的订阅者回调执行出错: {e.Message}\n{e.StackTrace}");
            }
        }
    }
//单个 Unsubscribe 仍需命名方法引用，批量注销用 UnsubscribeAll
    public static void Unsubscribe<T>(object subscriber, Action<T> handler) {
        Type eventType = typeof(T);
        if (!_handlerMap.TryGetValue(eventType, out var handlers))
            return;
        // 从委托链里移除当前回调
        var newHandlers = Delegate.Remove(handlers, handler);

        // 如果移除后没人订阅了，就把这个事件从字典里删掉
        if (newHandlers == null) {
            _handlerMap.Remove(eventType);
        } else {
            _handlerMap[eventType] = newHandlers;
        }
        // 2. 新增：同步从订阅者映射表中移除
        if (_subscriberMap.TryGetValue(subscriber, out var list)) {
            list.RemoveAll(item => item.eventType == eventType &&
                           item.handler == (Delegate)handler);
            if (list.Count == 0) {
                _subscriberMap.Remove(subscriber);
            }
        }
    }
    // ========== 新增：批量注销方法 ==========
    /// <summary>
    /// 清理指定对象注册的所有事件订阅
    /// UI界面关闭时统一调用，从根源避免漏注销
    /// </summary>
    public static void UnsubscribeAll(object subscriber) {
        if (!_subscriberMap.TryGetValue(subscriber, out var list))
            return;

        // 遍历该订阅者的所有回调，逐个从事件字典中移除
        foreach (var (eventType, handler) in list) {
            if (_handlerMap.TryGetValue(eventType, out var handlers)) {
                var newHandlers = Delegate.Remove(handlers, handler);
                if (newHandlers == null) {
                    _handlerMap.Remove(eventType);
                } else {
                    _handlerMap[eventType] = newHandlers;
                }
            }
        }

        // 移除订阅者记录
        _subscriberMap.Remove(subscriber);
    }
}
}