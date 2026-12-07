using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using Infrastructure.Common;
using Infrastructure.EventSystem;
using Data.CommonData;

namespace Applications.SceneLoader {
/// <summary>
/// 场景加载模块核心主类
/// 全局场景加载/卸载统一入口，基于Addressables实现
/// 纯技术支撑，零业务逻辑
/// </summary>
public class SceneLoader : MonoSingleton<SceneLoader> {
    // 加载请求队列：所有请求先入队，串行执行（用List模拟队列，支持遍历查找重复项）
    private readonly List<LoadRequest> _loadQueue = new List<LoadRequest>();

    // 已加载场景的句柄字典：key=场景标识，value=加载时的操作句柄
    private readonly Dictionary<string, AsyncOperationHandle<SceneInstance>>
    _loadedSceneHandles =
        new Dictionary<string, AsyncOperationHandle<SceneInstance>>();

    // 当前正在执行的加载请求
    private LoadRequest _currentRequest;

    // 当前加载任务的底层句柄
    private AsyncOperationHandle<SceneInstance> _currentHandle;

    // 上次进度更新的时间戳（真实时间）
    private float _lastProgressUpdateTime;

    protected override void Awake() {
        base.Awake();
        // 单例副本在此处截断，不执行后续初始化逻辑
        //这里需要加强？
        if (Instance != this) return;
    }
    private void Update() {
        // 没有加载中的任务，直接跳过
        if (_currentRequest.State != LoadTaskState.Loading || !_currentHandle.IsValid())
            return;

        float now = Time.unscaledTime;

        // 1. 超时检测
        if (now - _currentRequest.StartTime >= SceneLoaderConst.DefaultTimeout) {
            string error = $"加载超时（超过{SceneLoaderConst.DefaultTimeout}秒）";
            LogUtils.Error($"[SceneLoader] {_currentRequest.SceneKey} {error}");

            // 释放加载句柄
            _currentHandle.Completed -= OnLoadCompleted;
            Addressables.Release(_currentHandle);

            // 走统一失败流程
            _currentRequest.State = LoadTaskState.Failed;
            _currentRequest.OnFailed?.Invoke(error);
            EventBus.Publish(new SceneLoadFailedEvent { SceneKey = _currentRequest.SceneKey, ErrorMsg = error });

            // 调度下一个
            StartNextLoad();
            return;
        }

        // 2. 进度更新（按间隔节流）
        if (now - _lastProgressUpdateTime >= SceneLoaderConst.ProgressUpdateInterval) {
            _lastProgressUpdateTime = now;
            float progress = _currentHandle.PercentComplete;

            // 发布进度更新事件
            EventBus.Publish(new SceneLoadProgressEvent {
                SceneKey = _currentRequest.SceneKey,
                Progress = progress
            });
        }
    }
    /// <summary>
    /// 异步加载场景
    /// </summary>
    /// <param name="sceneKey">场景唯一标识（Addressables Key）</param>
    /// <param name="loadMode">加载模式</param>
    /// <param name="onSuccess">加载成功回调</param>
    /// <param name="onFailed">加载失败回调</param>
    public void LoadSceneAsync(string sceneKey, SceneLoadMode loadMode,
                               Action onSuccess = null, Action<string> onFailed = null) {
        // 1. 参数校验
        if (string.IsNullOrEmpty(sceneKey)) {
            string error = "场景标识不能为空";
            LogUtils.Error($"[SceneLoader] {error}");
            onFailed?.Invoke(error);
            return;
        }

        // 2. 快速路径：目标场景已加载，直接成功
        if (IsSceneLoaded(sceneKey)) {
            LogUtils.Info(
                $"[SceneLoader] 场景 {sceneKey} 已加载，直接返回成功");
            onSuccess?.Invoke();
            // 补全：发布加载完成事件，保证表现层状态一致
            EventBus.Publish(new SceneLoadCompleteEvent { SceneKey = sceneKey });
            return;
        }
// 3. 去重校验：当前正在加载同一场景，合并回调
        if (_currentRequest.State == LoadTaskState.Loading &&
                _currentRequest.SceneKey == sceneKey) {
            LogUtils.Info(
                $"[SceneLoader] 场景 {sceneKey} 正在加载中，合并回调");
            _currentRequest.OnSuccess += onSuccess;
            _currentRequest.OnFailed += onFailed;
            return;
        }

// 4. 去重校验：队列中已有同一场景请求，合并回调
        for (int i = 0; i < _loadQueue.Count; i++) {
            if (_loadQueue[i].SceneKey == sceneKey) {
                LogUtils.Info(
                    $"[SceneLoader] 场景 {sceneKey} 已在队列中，合并回调");
                LoadRequest req = _loadQueue[i];
                req.OnSuccess += onSuccess;
                req.OnFailed += onFailed;
                _loadQueue[i] = req; // 结构体为值类型，修改后需回写
                return;
            }
        }
        // 3. 封装请求并入队
        LoadRequest request = new LoadRequest {
            SceneKey = sceneKey,
            LoadMode = loadMode,
            OnSuccess = onSuccess,
            OnFailed = onFailed,
            State = LoadTaskState.Pending,
            StartTime = 0
        };
        _loadQueue.Add(request);

        LogUtils.Info(
            $"[SceneLoader] 场景加载请求入队：{sceneKey}，模式：{loadMode}");

        // 4. 当前无执行中任务，立即启动下一个
        if (_currentRequest.State != LoadTaskState.Loading) {
            StartNextLoad();
        }
    }
    /// <summary>
    /// 异步卸载场景
    /// </summary>
    /// <param name="sceneKey">场景唯一标识</param>
    /// <param name="onComplete">卸载完成回调</param>
    public void UnloadSceneAsync(string sceneKey, Action onComplete = null) {
        if (string.IsNullOrEmpty(sceneKey)) {
            LogUtils.Warning($"[SceneLoader] 卸载场景标识为空，直接返回");
            onComplete?.Invoke();
            return;
        }

        // 未找到对应加载句柄，视为未加载
        if (!_loadedSceneHandles.TryGetValue(sceneKey, out var loadHandle)) {
            LogUtils.Warning(
                $"[SceneLoader] 场景 {sceneKey} 未找到加载记录，无需卸载");
            onComplete?.Invoke();
            return;
        }

        LogUtils.Info($"[SceneLoader] 开始卸载场景：{sceneKey}");

        // 传入加载句柄执行卸载，默认 autoReleaseHandle = true，自动释放句柄
        AsyncOperationHandle<SceneInstance> unloadHandle =
            Addressables.UnloadSceneAsync(loadHandle);
        unloadHandle.Completed += h => {
            if (h.Status == AsyncOperationStatus.Succeeded) {
                LogUtils.Info($"[SceneLoader] 场景卸载完成：{sceneKey}");

                // 从已加载字典移除记录
                _loadedSceneHandles.Remove(sceneKey);

                onComplete?.Invoke();
                EventBus.Publish(new SceneUnloadCompleteEvent { SceneKey = sceneKey });
            } else {
                string errorMsg = h.OperationException?.Message ?? "未知卸载错误";
                LogUtils.Error(
                    $"[SceneLoader] 场景卸载失败：{sceneKey}，原因：{errorMsg}");
                // 卸载失败也触发回调，避免上层一直等待
                onComplete?.Invoke();
            }
        };
    }

    /// <summary>
/// 查询指定场景是否已加载完成
/// 仅判断通过本模块加载的场景
/// </summary>
    public bool IsSceneLoaded(string sceneKey) {
        if (string.IsNullOrEmpty(sceneKey))
            return false;

        // 直接基于已加载句柄字典判断，与加载生命周期完全一致
        return _loadedSceneHandles.ContainsKey(sceneKey);
    }

    /// <summary>
    /// 获取当前加载任务的归一化进度（0-1）
    /// </summary>
    public float GetLoadingProgress() {
        if (_currentRequest.State != LoadTaskState.Loading || !_currentHandle.IsValid())
            return 0f;

        return _currentHandle.PercentComplete;
    }

    /// <summary>
    /// 取消当前正在执行的加载任务
    /// </summary>
    public void CancelCurrentLoad() { //真有用吗？
        if (_currentRequest.State != LoadTaskState.Loading || !_currentHandle.IsValid())
            return;

        string error = "加载被主动取消";
        LogUtils.Warning($"[SceneLoader] {_currentRequest.SceneKey} {error}");

        // 释放加载句柄
        _currentHandle.Completed -= OnLoadCompleted;
        Addressables.Release(_currentHandle);

        // 走统一失败流程
        _currentRequest.State = LoadTaskState.Cancelled;
        _currentRequest.OnFailed?.Invoke(error);
        EventBus.Publish(new SceneLoadFailedEvent { SceneKey = _currentRequest.SceneKey, ErrorMsg = error });

        // 调度下一个
        StartNextLoad();
    }
    /// <summary>
    /// 启动下一个加载任务
    /// </summary>
    private void StartNextLoad() {
        // 队列为空，结束调度
        if (_loadQueue.Count == 0) {
            _currentRequest = default;
            return;
        }

        // 取出队首请求，初始化状态
        _currentRequest = _loadQueue[0];
        _loadQueue.RemoveAt(0);
        _currentRequest.State = LoadTaskState.Loading;
        _currentRequest.StartTime = Time.unscaledTime;
        _lastProgressUpdateTime = Time.unscaledTime;

        LogUtils.Info($"[SceneLoader] 开始加载场景：{_currentRequest.SceneKey}");

        // 发布加载开始事件
        EventBus.Publish(new SceneLoadStartEvent { SceneKey = _currentRequest.SceneKey });

        // 映射加载模式
        LoadSceneMode unityMode = _currentRequest.LoadMode == SceneLoadMode.Single
                                  ? LoadSceneMode.Single
                                  : LoadSceneMode.Additive;

        // 调用Addressables执行底层加载
        _currentHandle = Addressables.LoadSceneAsync(_currentRequest.SceneKey,
                         unityMode);
        _currentHandle.Completed += OnLoadCompleted;
    }
    /// <summary>
    /// 加载完成回调处理
    /// </summary>
    private void OnLoadCompleted(AsyncOperationHandle<SceneInstance> handle) {
        // 注销回调，避免重复触发
        //这是自己注销自己吗？
        //成功不需要释放或者存储handle吗？
        handle.Completed -= OnLoadCompleted;

        if (handle.Status == AsyncOperationStatus.Succeeded) {
            // 加载成功
            _currentRequest.State = LoadTaskState.Completed;
            LogUtils.Info($"[SceneLoader] 场景加载完成：{_currentRequest.SceneKey}");

            // 保存加载句柄，用于后续卸载
            _loadedSceneHandles[_currentRequest.SceneKey] = handle;
            // 触发成功回调
            _currentRequest.OnSuccess?.Invoke();

            // 发布加载完成事件
            EventBus.Publish(new SceneLoadCompleteEvent { SceneKey = _currentRequest.SceneKey });
        } else {
            // 加载失败
            _currentRequest.State = LoadTaskState.Failed;
            string errorMsg = handle.OperationException?.Message ?? "未知加载错误";
            LogUtils.Error(
                $"[SceneLoader] 场景加载失败：{_currentRequest.SceneKey}，原因：{errorMsg}");

            // 触发失败回调
            _currentRequest.OnFailed?.Invoke(errorMsg);

            // 发布加载失败事件
            EventBus.Publish(new SceneLoadFailedEvent { SceneKey = _currentRequest.SceneKey, ErrorMsg = errorMsg });

            // 释放失败的句柄
            Addressables.Release(handle);
        }

        // 调度下一个加载任务
        StartNextLoad();
    }
    protected override void OnDestroy() {
        base.OnDestroy();

        // 只处理主实例的销毁
        if (Instance != this) return;

        // 释放当前加载中的句柄
        if (_currentHandle.IsValid()) {
            _currentHandle.Completed -= OnLoadCompleted;
            Addressables.Release(_currentHandle);
        }

        // 释放所有已加载场景的句柄
        foreach (var handle in _loadedSceneHandles.Values) {
            if (handle.IsValid()) {
                Addressables.Release(handle);
            }
        }
        _loadedSceneHandles.Clear();
        //默默消失
        _loadQueue.Clear();
        _currentRequest = default;
    }
}
}