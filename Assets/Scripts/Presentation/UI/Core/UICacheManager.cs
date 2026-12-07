using UnityEngine;
using System;
using System.Collections.Generic;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using Infrastructure.Common;

namespace Presentation.UI {
/// <summary>
/// UI资源与实例缓存管理器
/// 职责：预制体加载、实例缓存、资源释放，不触碰UI业务逻辑与生命周期调度
/// </summary>
public class UICacheManager : IDisposable {
    /// <summary>
    /// UI缓存项：实例与加载句柄一一绑定
    /// </summary>
    private struct UICacheItem {
        public UIBase UIInstance;
        public AsyncOperationHandle<GameObject> LoadHandle;
    }

    // 已加载完成的UI缓存：类型 → 缓存项
    private readonly Dictionary<Type, UICacheItem> _uiCache = new
    Dictionary<Type, UICacheItem>();
    // 加载中回调队列：正在加载的UI类型 → 待触发的回调列表
    private readonly Dictionary<Type, List<Action<UIBase>>> _loadingCallbacks = new
    Dictionary<Type, List<Action<UIBase>>>();
    // 加载中句柄容器：正在加载的UI类型 → 对应加载句柄
    private readonly Dictionary<Type, AsyncOperationHandle<GameObject>>
    _loadingHandles = new Dictionary<Type, AsyncOperationHandle<GameObject>>();
    // 层级根节点获取委托：由上层注入，不直接依赖层级管理器
    private readonly Func<UILevel, Transform> _getLayerRootFunc;
    private bool _isDisposed;
    // 日志标签
    private const string LogTag = "[UICacheManager]";

    /// <summary>
    /// 构造函数：注入层级获取能力
    /// </summary>
    /// <param name="getLayerRootFunc">获取对应层级父节点的委托</param>
    public UICacheManager(Func<UILevel, Transform> getLayerRootFunc) {
        _getLayerRootFunc = getLayerRootFunc;
        LogUtils.Info($"{LogTag} 缓存管理器初始化完成");
    }
    /// <summary>
/// 获取或加载UI实例（异步统一入口）
/// </summary>
/// <typeparam name="T">UI类型</typeparam>
/// <param name="onCompleted">加载完成回调，成功返回实例，失败返回null</param>
    public void GetOrLoadUI<T>(Action<UIBase> onCompleted) where T : UIBase {

        // 已销毁则直接返回失败
        if (_isDisposed) {
            LogUtils.Warning(
                $"{LogTag} 管理器已销毁，拒绝加载请求: {typeof(T).Name}");
            onCompleted?.Invoke(null);
            return;
        }
        Type uiType = typeof(T);

        // 1. 缓存命中：直接返回已有实例
        if (_uiCache.TryGetValue(uiType, out var cacheItem)) {
            onCompleted?.Invoke(cacheItem.UIInstance);
            return;
        }

        // 2. 正在加载中：加入回调队列，不重复发起请求
        if (_loadingCallbacks.TryGetValue(uiType, out var callbackList)) {
            callbackList.Add(onCompleted);
            return;
        }

        // 3. 未加载：新建回调队列，发起加载请求
        _loadingCallbacks[uiType] = new List<Action<UIBase>> { onCompleted };
        LoadUIPrefabInternal(uiType);
    }
/// <summary>
/// 内部核心：加载UI预制体
/// </summary>
    private void LoadUIPrefabInternal(Type uiType) {
        string assetKey = uiType.Name;
        LogUtils.Info($"{LogTag} 开始加载UI预制体: {assetKey}");

        AsyncOperationHandle<GameObject> loadHandle =
            Addressables.LoadAssetAsync<GameObject>(assetKey);
        _loadingHandles[uiType] = loadHandle;
        loadHandle.Completed += op => {
            // 加载失败处理
            _loadingHandles.Remove(uiType);
            if (op.Status != AsyncOperationStatus.Succeeded) {
                LogUtils.Error($"{LogTag} UI预制体加载失败: {assetKey}");
                InvokeAndClearCallbacks(uiType, null);
                return;
            }

            GameObject prefab = op.Result;
            // 创建UI实例
            UIBase uiInstance = CreateUIInstance(prefab, uiType);
            if (uiInstance == null) {
                // 实例创建失败，释放已加载的预制体资源
                Addressables.Release(op);
                InvokeAndClearCallbacks(uiType, null);
                return;
            }

            // 加载成功：写入缓存，保存句柄
            _uiCache[uiType] = new UICacheItem {
                UIInstance = uiInstance,
                LoadHandle = op
            };

            LogUtils.Info($"{LogTag} UI预制体加载并实例化完成: {assetKey}");
            // 触发所有积压回调
            InvokeAndClearCallbacks(uiType, uiInstance);
        };
    }

/// <summary>
/// 触发并清空指定类型的加载回调队列
/// </summary>
    private void InvokeAndClearCallbacks(Type uiType, UIBase uiInstance) {
        if (_loadingCallbacks.TryGetValue(uiType, out var callbacks)) {
            foreach (var callback in callbacks) {
                callback?.Invoke(uiInstance);
            }
            _loadingCallbacks.Remove(uiType);
        }
    }
/// <summary>
/// 创建UI实例并完成初始化挂载
/// </summary>
    private UIBase CreateUIInstance(GameObject prefab, Type uiType) {
        // 实例化预制体
        GameObject uiGo = UnityEngine.Object.Instantiate(prefab);
        // 校验UIBase组件
        UIBase uiBase = uiGo.GetComponent<UIBase>();
        if (uiBase == null) {
            LogUtils.Error(
                $"{LogTag} 预制体 {uiType.Name} 未挂载UIBase组件，销毁实例");
            UnityEngine.Object.Destroy(uiGo);
            return null;
        }

        // 获取对应层级父节点并挂载
        Transform parent = _getLayerRootFunc.Invoke(uiBase.Level);
        uiGo.transform.SetParent(parent, false);

        // 统一重置变换
        //这里是否真的需要？
        /*RectTransform rect = uiGo.transform as RectTransform;
        if (rect != null) {
            rect.anchoredPosition = Vector2.zero;
            //rect.sizeDelta = Vector2.zero;
        }
        uiGo.transform.localRotation = Quaternion.identity;
        uiGo.transform.localScale = Vector3.one;
        */
        return uiBase;
    }
/// <summary>
/// 回收UI实例：根据常驻策略决定隐藏或销毁释放
/// </summary>
/// <param name="uiType">UI类型</param>
    public void RecycleUI(Type uiType) {
        if (!_uiCache.TryGetValue(uiType, out var cacheItem)) {
            LogUtils.Warning($"{LogTag} 回收失败，未找到缓存: {uiType.Name}");
            return;
        }

        UIBase uiInstance = cacheItem.UIInstance;
        if (uiInstance.IsPermanent) {
            // 常驻界面：仅隐藏，保留缓存
            uiInstance.CachedGameObject.SetActive(false);
            LogUtils.Info($"{LogTag} 常驻界面已隐藏: {uiType.Name}");
        } else {
            // 非常驻界面：销毁实例 + 释放预制体资源 + 移除缓存
            UnityEngine.Object.Destroy(uiInstance.CachedGameObject);
            Addressables.Release(cacheItem.LoadHandle);
            _uiCache.Remove(uiType);
            LogUtils.Info($"{LogTag} 界面已销毁，资源已释放: {uiType.Name}");
        }
    }
    /// <summary>
/// 同步查询已缓存的UI实例，不触发加载
/// </summary>
/// <param name="uiType">UI类型</param>
/// <param name="uiInstance">输出UI实例</param>
/// <returns>是否命中缓存</returns>
    public bool TryGetUI(Type uiType, out UIBase uiInstance) {
        if (_isDisposed) {
            LogUtils.Warning(
                $"{LogTag} 管理器已销毁，拒绝请求: {uiType.Name}");
            uiInstance = null;
            return false;
        }
        if (_uiCache.TryGetValue(uiType, out UICacheItem cacheItem)) {
            uiInstance = cacheItem.UIInstance;
            return true;
        }
        uiInstance = null;
        return false;
    }

/// <summary>
/// 泛型版本：同步查询已缓存的UI实例
/// </summary>
    public bool TryGetUI<T>(out T uiInstance) where T : UIBase {
        if (_isDisposed) {
            LogUtils.Warning(
                $"{LogTag} 管理器已销毁，拒绝请求: {typeof(T).Name}");
            uiInstance = null;
            return false;
        }
        bool result = TryGetUI(typeof(T), out UIBase baseInstance);
        uiInstance = baseInstance as T;
        return result;
    }
/// <summary>
/// 销毁管理器，释放所有缓存与资源
/// </summary>
    public void Dispose() {
        _isDisposed = true;
        foreach (var kvp in _loadingHandles) {
            AsyncOperationHandle<GameObject> handle = kvp.Value;
            if (handle.IsValid()) {
                Addressables.Release(handle);
            }
        }
        _loadingHandles.Clear();
        // 清空加载中回调
        _loadingCallbacks.Clear();

        // 释放所有缓存的UI资源
        foreach (var kvp in _uiCache) {
            UICacheItem item = kvp.Value;
            if (item.UIInstance != null) {
                UnityEngine.Object.Destroy(item.UIInstance.CachedGameObject);
            }
            if (item.LoadHandle.IsValid()) {
                Addressables.Release(item.LoadHandle);
            }
        }
        _uiCache.Clear();

        LogUtils.Info($"{LogTag} 缓存管理器已销毁，所有资源已释放");
    }
}
}
//注意：！！！！
//禁止外部注入空委托，以及不授予外部销毁实例的能力
