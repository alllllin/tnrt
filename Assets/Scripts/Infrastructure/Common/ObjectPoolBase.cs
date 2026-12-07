using System.Collections.Generic;
using UnityEngine;

namespace Infrastructure.Common {
/// <summary>
/// 通用泛型对象池基类
/// 基于泛型实现可复用对象池机制，支持预热、生命周期钩子、性能统计，降低频繁创建销毁的GC开销
/// </summary>
/// <typeparam name="T">池化对象类型，约束为引用类型</typeparam>
public abstract class ObjectPoolBase<T> where T : class {
    private readonly Stack<T> _pool = new Stack<T>();
    protected int _totalCreatedCount;
    protected int _maxCount = int.MaxValue;
    public bool IsDisposed {
        get;
        private set;
    }
    protected ObjectPoolBase() {

    }
    // 显式预热方法，由子类在字段初始化完成后调用
    protected void Prewarm(int count) {
        for (int i = 0; i < count; i++) {
            _pool.Push(CreateNew());
            _totalCreatedCount++;
        }
    }
    /// <summary>
    /// 从池中取出一个对象
    /// </summary>
    public T Spawn() {
        if (IsDisposed) {
            Debug.LogError("[ObjectPool] 尝试从已销毁的对象池取对象");
            return null;
        }
        T obj;
        if (_pool.Count > 0) {
            obj = _pool.Pop();
        } else {
            obj = CreateNew();
            _totalCreatedCount++;
        }

        OnSpawn(obj);
        return obj;
    }

    /// <summary>
    /// 将对象回收进池
    /// 基类统一管控容量判断、入栈逻辑，子类仅通过钩子做类型专属清理
    /// </summary>
    public void Recycle(T obj) {
        if (obj == null || IsDisposed) return;

        // 1. 先执行子类专属的回收清理逻辑
        OnRecycle(obj);

        // 2. 容量判断：未达上限则入栈复用，达上限则销毁
        if (_pool.Count < _maxCount) {
            _pool.Push(obj);
        } else {
            // 超容量统一走销毁钩子，保证销毁逻辑全局一致
            OnDestroy(obj);
            // 超容量销毁时修正创建计数
            _totalCreatedCount--;
        }
    }

    /// <summary>
    /// 清空整个对象池，销毁所有闲置对象
    /// </summary>
    public void Clear() {
        foreach (var obj in _pool) {
            OnDestroy(obj);
        }
        _pool.Clear();
        _totalCreatedCount = 0;
    }
    /// <summary>
    /// 彻底销毁对象池，释放所有资源
    /// </summary>
    public void Dispose() {
        if (IsDisposed) return;

        Clear();
        IsDisposed = true;
    }
    // 抽象方法：创建新对象
    protected abstract T CreateNew();

    // 生命周期钩子
    protected virtual void OnSpawn(T obj) { }
    protected virtual void OnRecycle(T obj) { }
    protected virtual void OnDestroy(T obj) { }

    // 性能统计
    public int TotalCreatedCount => _totalCreatedCount;
    public int CurrentPoolCount => _pool.Count;
}

/// <summary>
/// GameObject 专用对象池
/// 适用于UI列表、战斗特效、飘字提示等Unity场景
/// </summary>
public class GameObjectPool : ObjectPoolBase<GameObject> {
    private readonly GameObject _prefab;
    private readonly Transform _parent;

    public GameObjectPool(GameObject prefab, Transform parent, int prewarmCount = 0,
                          int maxCount = int.MaxValue) {
        _prefab = prefab;
        _parent = parent;
        _maxCount = maxCount;

        // 字段赋值完成后再执行预热，保证安全
        if (prewarmCount > 0) {
            Prewarm(prewarmCount);
        }
    }

    protected override GameObject CreateNew() {
        GameObject obj = Object.Instantiate(_prefab, _parent, false);
        obj.SetActive(false);
        return obj;
    }

    protected override void OnSpawn(GameObject obj) {
        obj.SetActive(true);
    }

    protected override void OnRecycle(GameObject obj) {
        if (obj == null) return;

        // 仅做GameObject专属的回收清理：禁用、重置父节点
        obj.SetActive(false);
        obj.transform.SetParent(_parent, false);
    }

    protected override void OnDestroy(GameObject obj) {
        if (obj != null) {
            Object.Destroy(obj);
        }
    }
}
}