using UnityEngine;
using System.Collections.Generic;

namespace Infrastructure.ResourceManager
{
    public class ResourceCache
    {
        // 核心缓存字典：键=资源路径，值=已加载的资源对象
        private readonly Dictionary<string, Object> _cacheDict = new Dictionary<string, Object>();
        public bool TryGet(string assetPath, out Object asset)
        {
            return _cacheDict.TryGetValue(assetPath, out asset);
        }
    
/// 向缓存中添加资源
        public void Add(string assetPath, Object asset)
        {
            // 防御性判断：已经存在就覆盖，避免报错  冗余可删
            if (_cacheDict.ContainsKey(assetPath))
            {
                _cacheDict[assetPath] = asset;
                return;
            }
    
            _cacheDict.Add(assetPath, asset);
        }

/// 从缓存中移除指定路径的资源
        public void Remove(string assetPath)
        {
            if (_cacheDict.ContainsKey(assetPath))
            {
                _cacheDict.Remove(assetPath);
            }
        }
        //清空
        public void Clear()
        {
            _cacheDict.Clear();
        }
    }
}