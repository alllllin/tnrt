using UnityEngine;

namespace Infrastructure.ResourceManager
{
    /// 基于Unity Resources系统的资源加载器实现
    /// 职责：封装原生Resources API，执行最底层的资源读写
    public class ResourcesLoader : IResourceLoader
    {
        /// 同步加载指定类型的资源
        public T Load<T>(string assetPath) where T : Object
        {
            return Resources.Load<T>(assetPath);
        }
        public void Unload(Object asset)
        {
            if (asset != null)
            {
                Resources.UnloadAsset(asset);
            }
        }
        public void UnloadUnusedAssets()
        {
            Resources.UnloadUnusedAssets();
        }
    }
}