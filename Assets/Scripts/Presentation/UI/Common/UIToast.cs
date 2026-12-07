using UnityEngine;
using System.Collections.Generic;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using Infrastructure.Common;
using System.Collections;
using TMPro;
namespace Presentation.UI {
/// <summary>
/// 全局Toast轻量提示组件
/// 队列调度、自动显隐、不拦截玩家操作
/// 由UIManager统一持有调度
/// </summary>
public class UIToast : MonoBehaviour {
    /// <summary>
    /// 单条Toast数据结构体
    /// </summary>
    private struct ToastData {
        public string Content;
        public float Duration;
    }

    // 提示队列：先进先出，按调用顺序依次展示
    private readonly Queue<ToastData> _toastQueue = new Queue<ToastData>();
    //Toast专用对象池
    private GameObjectPool _toastPool;
    //这是什么？
    private AsyncOperationHandle<GameObject>? _prefabLoadHandle;

    // 当前是否正在展示Toast
    private bool _isShowing;
    // 当前正在显示的Toast实例
    private GameObject _currentToastGo;

    // 日志标签
    private const string LogTag = "[UIToast]";

    // Toast预制体资源Key
    private const string ToastPrefabKey = "UIToastItem";
    // 淡入淡出过渡时长
    private const float FadeDuration = 0.3f;
    /// <summary>
    /// 对象池最大容量，超过则销毁多余实例
    /// </summary>
    private const int PoolMaxCount = 5;
    /// <summary>
    /// 预热数量：初始化时预先创建空闲实例
    /// </summary>
    private const int PoolPreloadCount = 2;
    private void Awake() {
        LoadPrefabAndInitPool();
    }
    /// <summary>
    /// 加载预制体并初始化对象池
    /// </summary>
    private void LoadPrefabAndInitPool() {
        LogUtils.Info($"{LogTag} 开始加载Toast预制体");
        _prefabLoadHandle = Addressables.LoadAssetAsync<GameObject>(ToastPrefabKey);
        _prefabLoadHandle.Value.Completed += op => {
            if (op.Status == AsyncOperationStatus.Succeeded) {
                GameObject prefab = op.Result;

                // 预制体加载完成后，才创建对象池
                _toastPool = new GameObjectPool(
                    prefab: prefab,
                    parent: transform,
                    prewarmCount: PoolPreloadCount,
                    maxCount: PoolMaxCount
                );

                LogUtils.Info(
                    $"{LogTag} Toast预制体加载完成，对象池初始化成功，预热{PoolPreloadCount}个实例");

                // 加载完成后处理队列中积压的请求
                TryPlayNext();
            } else {
                LogUtils.Error(
                    $"{LogTag} Toast预制体加载失败，降级为普通实例化");
            }
        };
    }
    /// <summary>
    /// 显示一条全局Toast提示
    /// </summary>
    /// <param name="content">提示内容</param>
    /// <param name="duration">展示时长</param>
    public void Show(string content, float duration = 2f) {
        if (string.IsNullOrEmpty(content)) {
            LogUtils.Warning($"{LogTag} 提示内容为空，忽略请求");
            return;
        }

        // 数据入队
        _toastQueue.Enqueue(new ToastData {
            Content = content,
            Duration = duration
        });

        LogUtils.Info($"{LogTag} 提示入队: {content}");

        // 尝试播放下一条
        TryPlayNext();
    }

    /// <summary>
    /// 尝试播放队列中的下一条提示
    /// </summary>
    private void TryPlayNext() {
        // 正在展示中 或 队列为空：直接返回
        if (_isShowing || _toastQueue.Count == 0)
            return;

        // 取出队首数据
        ToastData data = _toastQueue.Dequeue();
        PlayToast(data);
    }

    /// <summary>
    /// 播放单条Toast核心逻辑
    /// </summary>
    private void PlayToast(ToastData data) {
        _isShowing = true;
        // 对象池未初始化完成：降级为普通实例化
        if (_toastPool == null) {
            LogUtils.Warning($"{LogTag} 对象池未就绪，降级为普通实例化");
            CreateToastFallback(data);
            return;
        }

        CreateAndPlayToast(data);
    }
    /// <summary>
    /// 创建Toast实例并开始播放
    /// </summary>
    private void CreateAndPlayToast(ToastData data) {
        // 实例化，挂载到当前物体下（顶层通用层）
        _currentToastGo = _toastPool.Spawn();

        if (_currentToastGo == null) {
            LogUtils.Error($"{LogTag} Toast实例生成失败");
            _isShowing = false;
            TryPlayNext();
            return;
        }
        // 强制重置状态，避免对象池复用残留
        ResetToastState(_currentToastGo);
        // 设置文本内容
        TMP_Text text =
            _currentToastGo.GetComponentInChildren<TMP_Text>();
        if (text != null) {
            text.text = data.Content;
        }

        // 默认隐藏，由淡入动画控制显示
        CanvasGroup canvasGroup = _currentToastGo.GetComponent<CanvasGroup>();
        if (canvasGroup == null) {
            canvasGroup = _currentToastGo.AddComponent<CanvasGroup>();
        }
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;

        // 启动完整生命周期协程
        StartCoroutine(ToastPlayCoroutine(canvasGroup, data.Duration));
    }
    private void CreateToastFallback(ToastData data) {
        LogUtils.Error("对象池不可用");
        //走的到这里再说
        // 普通实例化逻辑，保证功能可用
        // ... 简单Instantiate + 动画，此处省略 ...
    }
    private void ResetToastState(GameObject toastGo) {
        toastGo.transform.localPosition = new Vector3(0, 250f, 0);;
        toastGo.transform.localRotation = Quaternion.identity;
        toastGo.transform.localScale = Vector3.one;

        CanvasGroup canvasGroup = toastGo.GetComponent<CanvasGroup>();
        if (canvasGroup != null) {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
        }
    }
    /// <summary>
    /// Toast完整生命周期协程：淡入→停留→淡出→销毁
    /// </summary>
    private IEnumerator ToastPlayCoroutine(CanvasGroup canvasGroup,
                                           float duration) {
        // 1. 淡入
        float timer = 0f;
        while (timer < FadeDuration) {
            timer += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Lerp(0f, 1f, timer / FadeDuration);
            yield return null;
        }
        canvasGroup.alpha = 1f;

        // 2. 停留展示
        yield return new WaitForSecondsRealtime(duration);

        // 3. 淡出
        timer = 0f;
        while (timer < FadeDuration) {
            timer += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Lerp(1f, 0f, timer / FadeDuration);
            yield return null;
        }
        canvasGroup.alpha = 0f;

        // 回收实例到对象池
        if (_currentToastGo != null) {
            TMP_Text text =
                _currentToastGo.GetComponentInChildren<TMP_Text>();
            if (text != null) {
                text.text = string.Empty;
            }

            _toastPool?.Recycle(_currentToastGo);
            _currentToastGo = null;
        }

        _isShowing = false;
        LogUtils.Info($"{LogTag} 单条提示播放完成，已回收到对象池");
        TryPlayNext();
    }
    public void ClearAll() {
        _toastQueue.Clear();
        StopAllCoroutines();
        if (_currentToastGo != null && _toastPool != null && !_toastPool.IsDisposed) {
            _toastPool.Recycle(_currentToastGo);
            _currentToastGo = null;
        }
        if (_toastPool != null && !_toastPool.IsDisposed) {
            _toastPool.Clear();
        }
        _isShowing = false;
        LogUtils.Info($"{LogTag} 已清空所有提示");
    }

    private void OnDestroy() {
        ClearAll();
        // 释放对象池与预制体资源
        if (_toastPool != null && !_toastPool.IsDisposed) {
            _toastPool.Dispose();
            _toastPool = null;
        }
        if (_prefabLoadHandle.HasValue && _prefabLoadHandle.Value.IsValid()) {
            Addressables.Release(_prefabLoadHandle.Value);
        }

        LogUtils.Info($"{LogTag} 组件销毁完成，资源已释放");
    }
}
}