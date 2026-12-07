using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Presentation.UI
{
    /// <summary>
    /// 背包图标缓存。要解决的问题是"格子会被反复复用"：
    ///
    /// 1. LoopGridView 只有十来个格子，滚动时同一个格子会不断绑定成不同物品。
    ///    如果每次绑定都 LoadAssetAsync、解绑就 Release，滚动一下就是几十次加载/释放，
    ///    漏一次 Release 就泄漏。
    /// 2. 同一地址可能被多个格子同时请求，不缓存就会重复加载。
    /// 3. 异步回调回来的时机不确定，回调时格子可能已经换成别的物品了
    ///    （调用方负责判断是否过期，本类只保证同一地址的数据只取一次）。
    ///
    /// 做法：按地址缓存；同一地址只加载一次，之后同步返回；加载中的重复请求排队，
    /// 完成后一次性回调。页面关闭时 Dispose 统一释放句柄，不跨页面残留。
    /// 生命周期由 BagUI 管理：OnOpen 创建，Teardown 释放。
    /// </summary>
    public sealed class BagIconCache : IDisposable
    {
        private sealed class Entry
        {
            public Sprite Sprite;
            public AsyncOperationHandle<Sprite> Handle;
            public bool IsLoaded;
            public readonly List<Action<Sprite>> Pending = new List<Action<Sprite>>();
        }

        private readonly Dictionary<string, Entry> _entries =
            new Dictionary<string, Entry>();

        private bool _disposed;

        /// <summary>
        /// 取图标。已缓存则同步回调；正在加载则排队；地址为空、已释放或加载失败时回调 null。
        /// </summary>
        public void Get(string address, Action<Sprite> onLoaded)
        {
            if (onLoaded == null)
            {
                return;
            }

            if (_disposed || string.IsNullOrEmpty(address))
            {
                onLoaded(null);
                return;
            }

            if (_entries.TryGetValue(address, out Entry entry))
            {
                if (entry.IsLoaded)
                {
                    onLoaded(entry.Sprite);
                }
                else
                {
                    entry.Pending.Add(onLoaded);
                }

                return;
            }

            entry = new Entry();
            entry.Pending.Add(onLoaded);
            _entries.Add(address, entry);

            AsyncOperationHandle<Sprite> handle;
            try
            {
                handle = Addressables.LoadAssetAsync<Sprite>(address);
            }
            catch (Exception exception)
            {
                // 地址非法等同步异常：删掉半成品条目，避免后续请求永远排队。
                Debug.LogError($"[BagIconCache] 图标加载失败: {address}，{exception.Message}");
                _entries.Remove(address);
                InvokePending(entry, null);
                return;
            }

            entry.Handle = handle;
            handle.Completed += operation =>
            {
                // 页面已经关闭并释放了句柄，此时不能再读 Result。
                if (_disposed)
                {
                    return;
                }

                entry.IsLoaded = true;
                entry.Sprite = operation.Status == AsyncOperationStatus.Succeeded
                    ? operation.Result
                    : null;

                if (entry.Sprite == null)
                {
                    Debug.LogWarning($"[BagIconCache] 图标加载失败: {address}");
                }

                InvokePending(entry, entry.Sprite);
            };
        }

        private static void InvokePending(Entry entry, Sprite sprite)
        {
            // 回调里可能再次调用 Get，先取走列表再执行。
            Action<Sprite>[] pending = entry.Pending.ToArray();
            entry.Pending.Clear();

            for (int index = 0; index < pending.Length; index++)
            {
                try
                {
                    pending[index]?.Invoke(sprite);
                }
                catch (Exception exception)
                {
                    // 单个回调出错不影响同地址的其他等待者。
                    Debug.LogError($"[BagIconCache] 图标回调异常: {exception}");
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            foreach (Entry entry in _entries.Values)
            {
                entry.Pending.Clear();
                if (entry.Handle.IsValid())
                {
                    Addressables.Release(entry.Handle);
                }
            }

            _entries.Clear();
        }
    }
}
