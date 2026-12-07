using UnityEngine;

namespace Infrastructure.Common
{
    /// <summary>
    /// MonoBehaviour 单例基类
    /// 适用于需要挂载到GameObject、跨场景常驻的全局管理器
    /// 子类使用方式：public class SceneLoader : MonoSingleton<SceneLoader>
    /// 子类重写Awake需调用 base.Awake()
    /// Destroy 是帧末生效的——副本在被销毁前，其 Awake 的剩余部分照常跑完，InitPanels 会重复注册事件/重复初始化。标准防护写法：

/*
protected override void Awake()
{
    base.Awake();
    if (Instance != this) return;   // ← 副本在此处截断
    InitPanels();
}*/
    /// "实例必须预先放置在场景中，Instance 不提供自动创建
    /// </summary>
    /// <typeparam name="T">子类管理器类型</typeparam>
    public abstract class MonoSingleton<T> : MonoBehaviour where T : MonoBehaviour
    {
        private static T _instance;

        /// <summary>
        /// 全局唯一实例访问入口
        /// </summary>
        public static T Instance
        {
            get { return _instance; }
        }

        protected virtual void Awake()
        {
            // 已存在实例，销毁当前重复对象
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            // 初始化唯一实例，标记跨场景常驻
            _instance = this as T;
            DontDestroyOnLoad(gameObject);
        }

        protected virtual void OnDestroy()
        {
            // 对象销毁时清空静态实例，避免残留引用
            if (_instance == this)
            {
                _instance = null;
            }
        }
    }
}