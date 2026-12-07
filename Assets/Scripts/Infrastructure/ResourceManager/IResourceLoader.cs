using UnityEngine;

namespace Infrastructure.ResourceManager
{
    /// 资源加载器统一接口
    /// 作用：定义所有底层加载方案的标准契约，保证可替换性
    public interface IResourceLoader
    {
        /// 同步加载指定类型的资源
        T Load<T>(string assetPath) where T : Object;
        /// 卸载单个已加载的资源
        void Unload(Object asset);
        /// 卸载所有未被引用的闲置资源
        void UnloadUnusedAssets();
    }
}
//开发场景加载模块时 再新增场景异步加载接口。