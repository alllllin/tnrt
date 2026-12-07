using UnityEngine;
using Infrastructure.Common;

namespace Infrastructure.ResourceManager
{
    public class ResourceManager : Singleton<ResourceManager>
    {
        private ResourceCache _resourceCache;
        private IResourceLoader _resourceLoader;

        /// <summary>
        /// 初始化资源管理器
        /// 调用时机：游戏启动时，由游戏入口统一调用一次
        /// </summary>
        public void Initialize()
        {
            // 创建缓存实例
            _resourceCache = new ResourceCache();
            // 创建默认加载器实例（当前是基于Resources的实现）
            _resourceLoader = new ResourcesLoader();
            
            LogUtils.Info("[ResourceManager] 初始化完成");
        }


        public T Load<T>(string assetPath) where T : Object
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                LogUtils.Error("[ResourceManager] 加载失败：资源路径为空");
                return null;
            }
            if (_resourceCache.TryGet(assetPath, out Object cachedAsset))
            {
                if (cachedAsset is T targetAsset)
                {
                    return targetAsset;
                }
                LogUtils.Warning($"[ResourceManager] 缓存资源类型不匹配：{assetPath}");
            }
            T loadedAsset = _resourceLoader.Load<T>(assetPath);
            if (loadedAsset == null)
            {
                LogUtils.Error($"[ResourceManager] 资源加载失败：{assetPath}，类型：{typeof(T).Name}");
                return null;
            }

            _resourceCache.Add(assetPath, loadedAsset);
            LogUtils.Info($"[ResourceManager] 成功加载资源：{assetPath}");
            return loadedAsset;
        }
        //释放的是 Asset 本身的内存，但如果外部已经对这个 Asset 做了 Instantiate（比如把预制体生成了场景对象），这些实例不会自动销毁。
        public void Unload(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return;

            if (_resourceCache.TryGet(assetPath, out Object asset))
            {
                // 从缓存里移除
                _resourceCache.Remove(assetPath);
                // 调用底层加载器真正释放内存
                _resourceLoader.Unload(asset);
                LogUtils.Info($"[ResourceManager] 已卸载资源：{assetPath}");
            }
        }
        public void UnloadUnusedAssets()
        {
            _resourceLoader.UnloadUnusedAssets();
            System.GC.Collect();
            LogUtils.Info("[ResourceManager] 已清理未使用资源");
        }
        #region 专项便捷接口
/// 加载文本配置文件（服务于配置管理模块）
        public string LoadConfigText(string configPath)
        {
            TextAsset configAsset = Load<TextAsset>(configPath);
            return configAsset != null ? configAsset.text : string.Empty;
        }
/// 加载GameObject预制体（服务于UI、渲染表现模块）
/// 注意：仅返回预制体资源，实例化由调用方自己做
        public GameObject LoadPrefab(string prefabPath)
        {
            return Load<GameObject>(prefabPath);
        }

/// 加载音频剪辑（服务于音频特效模块）
        public AudioClip LoadAudio(string audioPath)
        {
            return Load<AudioClip>(audioPath);
        }
        #endregion
    }
}