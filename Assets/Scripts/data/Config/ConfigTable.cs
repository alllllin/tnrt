using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using Infrastructure.Common;
using UnityEngine.ResourceManagement.AsyncOperations;
using Data.CommonData;

namespace Data.Config {

    /// <summary>
/// 配置表容器非泛型接口
/// 用于统一调度多类型配置表，替代反射调用
/// </summary>
internal interface IConfigTable
{
    /// <summary>
    /// 是否已加载完成
    /// </summary>
    bool IsLoaded { get; }

    /// <summary>
    /// 当前版本号
    /// </summary>
    int Version { get; }

    /// <summary>
    /// 同步加载
    /// </summary>
    void LoadSync();

    /// <summary>
    /// 原子重载
    /// </summary>
    void ReloadSync();

    /// <summary>
    /// 卸载并释放资源
    /// </summary>
    void Unload();
}
/// <summary>
/// 泛型单表配置容器
/// 负责单张配置表的加载、缓存、查询、校验全生命周期
/// 仅配置模块内部可见，对外由ConfigManager统一调度
/// </summary>
/// <typeparam name="T">配置表类型，必须继承BaseConfig</typeparam>
internal class ConfigTable<T> : IConfigTable where T : BaseConfig {
    // 主键字典缓存：O(1) 精确查询
    private Dictionary<int, T> _configDict;
// 全量数据列表缓存：支撑全表查询与条件筛选
    private List<T> _allConfigList;
// 资源句柄缓存，用于卸载时释放资源
    private AsyncOperationHandle<TextAsset> _assetHandle;

/// <summary>
/// 配置表Addressables资源寻址Key
/// </summary>
    private readonly string _assetKey;

/// <summary>
/// 是否已加载完成
/// </summary>
    public bool IsLoaded {
        get;
        private set;
    }

/// <summary>
/// 配置表版本号，重载后自增
/// </summary>
    public int Version {
        get;
        private set;
    }
    public ConfigTable(string assetKey) {
        _assetKey = assetKey;
        IsLoaded = false;
        Version = 0;
        _configDict = new Dictionary<int, T>();
        _allConfigList = new List<T>();
    }
/// <summary>
/// 离线构建完整缓存包（纯函数，不修改现有缓存）
/// 检测重复 ID 时直接抛出异常，禁止静默替换
/// 字典与列表同步构建，单次遍历完成
/// </summary>
/// <returns>构建完成的字典+列表缓存对</returns>
    private (Dictionary<int, T> dict,
             List<T> list) BuildCacheInternal(List<T> configList) {
        if (configList == null || configList.Count == 0) {
            return (new Dictionary<int, T>(), new List<T>());
        }

        Dictionary<int, T> newDict = new Dictionary<int, T>(configList.Count);
        List<T> newList = new List<T>(configList.Count);

        for (int i = 0; i < configList.Count; i++)
            {
                T config = configList[i];
                if (config == null)
                {
                    throw new System.InvalidOperationException($"[ConfigTable] 配置记录为空，类型: {typeof(T).Name}，数组下标: {i}，Key: {_assetKey}");
                }
                if (newDict.ContainsKey(config.Id))
                {
                    throw new System.InvalidOperationException($"[ConfigTable] 配置ID重复，类型: {typeof(T).Name}，重复ID: {config.Id}");
                }

                newDict.Add(config.Id, config);
                newList.Add(config);
            }
            

        return (newDict, newList);
    }
/// <summary>
/// 同步加载配置表
/// 重复调用直接返回已加载结果，不会重复加载
/// 数据校验失败（如重复ID）时终止加载并释放资源
/// </summary>
    public void LoadSync() {
        if (IsLoaded) return;

        try {
            // 加载配置资源
            _assetHandle = Addressables.LoadAssetAsync<TextAsset>(_assetKey);
            TextAsset configAsset = _assetHandle.WaitForCompletion();

            if (configAsset == null) {
                LogUtils.Error($"[ConfigTable] 配置资源加载失败，Key: {_assetKey}");
                if (_assetHandle.IsValid()) Addressables.Release(_assetHandle);
                _assetHandle = default;
                return;
            }

            // 反序列化校验
            List<T> configList = SerializeHelper.FromJson<List<T>>(configAsset.text);
            if (configList == null || configList.Count == 0) {
                LogUtils.Warning($"[ConfigTable] 配置表为空，Key: {_assetKey}");
                if (_assetHandle.IsValid()) Addressables.Release(_assetHandle);
                _assetHandle = default;
                return;
            }

            // 统一构建缓存（同步构建，重复ID直接抛异常）
            var (dict, list) = BuildCacheInternal(configList);

            // 赋值完成后标记加载成功
            _configDict = dict;
            _allConfigList = list;
            IsLoaded = true;

            LogUtils.Info(
                $"[ConfigTable] 配置表加载完成，类型: {typeof(T).Name}，数量: {configList.Count}");
        } catch (System.Exception ex) {
            LogUtils.Error(
                $"[ConfigTable] 配置表加载失败，Key: {_assetKey}，错误: {ex.Message}");

            // 异常场景统一释放资源、重置句柄
            if (_assetHandle.IsValid()) {
                Addressables.Release(_assetHandle);
            }
            _assetHandle = default;
        }
    }

    #region 查询服务
/// <summary>
/// 单主键精确查询，O(1) 时间复杂度
/// 不存在则返回null并输出告警
/// </summary>
    public T GetConfig(int id) {
        // 懒加载：首次查询自动触发加载
        if (!IsLoaded) {
            LoadSync();
        }

        if (_configDict.TryGetValue(id, out T config)) {
            return config;
        }

        LogUtils.Warning(
            $"[ConfigTable] 配置不存在，类型: {typeof(T).Name}，ID: {id}");
        return null;
    }

/// <summary>
/// 批量主键查询
/// 不存在的ID自动跳过并输出告警
/// </summary>
    public List<T> GetConfigList(List<int> idList) {
        if (!IsLoaded) {
            LoadSync();
        }

        List<T> result = new List<T>();
        if (idList == null || idList.Count == 0) return result;

        foreach (int id in idList) {
            if (_configDict.TryGetValue(id, out T config)) {
                result.Add(config);
            } else {
                LogUtils.Warning(
                    $"[ConfigTable] 批量查询缺失配置，类型: {typeof(T).Name}，ID: {id}");
            }
        }

        return result;
    }

/// <summary>
/// 获取全表数据
/// 返回数据拷贝，外部修改不影响全局缓存
/// </summary>
    public List<T> GetAllConfig() {
        if (!IsLoaded) {
            LoadSync();
        }

        return new List<T>(_allConfigList);
    }

/// <summary>
/// 条件筛选查询
/// 筛选逻辑由调用方定义，本模块不感知业务含义
/// </summary>
    public List<T> GetConfigByFilter(System.Predicate<T> filter) {
        if (!IsLoaded) {
            LoadSync();
        }

        List<T> result = new List<T>();
        foreach (T config in _allConfigList) {
            if (filter(config)) {
                result.Add(config);
            }
        }

        return result;
    }
    #endregion
    #region 重载与快照
/// <summary>
/// 原子重载：加载校验完成后一次性替换缓存
/// 加载失败、数据校验异常时保留旧配置与旧资源，不影响运行
/// </summary>
    public void ReloadSync() {
        AsyncOperationHandle<TextAsset> newHandle = default;

        try {
            // 1. 先加载新资源，全程不碰旧资源和旧缓存
            newHandle = Addressables.LoadAssetAsync<TextAsset>(_assetKey);
            TextAsset newAsset = newHandle.WaitForCompletion();

            if (newAsset == null) {
                LogUtils.Error(
                    $"[ConfigTable] 重载失败，新资源不存在，Key: {_assetKey}");
                if (newHandle.IsValid()) Addressables.Release(newHandle);
                return;
            }

            // 2. 反序列化基础校验
            List<T> newConfigList = SerializeHelper.FromJson<List<T>>(newAsset.text);
            if (newConfigList == null || newConfigList.Count == 0) {
                LogUtils.Warning(
                    $"[ConfigTable] 重载失败，新配置表为空，Key: {_assetKey}");
                if (newHandle.IsValid()) Addressables.Release(newHandle);
                return;
            }

            // 3. 离线构建完整新缓存（同步构建，重复ID直接抛异常）
            var (newDict, newList) = BuildCacheInternal(newConfigList);

            // 4. 原子替换：引用赋值完成缓存切换
            _configDict = newDict;
            _allConfigList = newList;

            // 5. 替换成功后，释放旧资源句柄并更新
            if (_assetHandle.IsValid()) {
                Addressables.Release(_assetHandle);
            }
            _assetHandle = newHandle;

            // 6. 更新状态标记
            IsLoaded = true;
            Version++;
            LogUtils.Info(
                $"[ConfigTable] 配置表重载完成，类型: {typeof(T).Name}，数量: {newConfigList.Count}，版本: {Version}");
        } catch (System.Exception ex) {
            LogUtils.Error(
                $"[ConfigTable] 重载失败，Key: {_assetKey}，错误: {ex.Message}");

            // 异常分支统一释放无效新资源
            if (newHandle.IsValid()) {
                Addressables.Release(newHandle);
            }

            // 旧缓存、旧资源完全保留，不影响运行
        }
    }
/// <summary>
/// 生成当前配置表的只读快照
/// 用于战斗等需要隔离配置版本的场景，返回数据拷贝
/// </summary>
    public List<T> CreateSnapshot() {
        if (!IsLoaded) {
            LoadSync();
        }
        if (!IsLoaded)
        {
        return new List<T>();
        }

        // 使用统一序列化工具进行深拷贝，隔离配置对象及其嵌套列表。
        return SerializeHelper.DeepClone(_allConfigList);
    }
    #endregion
/// <summary>
/// 卸载配置表，释放内存与资源
/// </summary>
    public void Unload() {
        try {
            _configDict.Clear();
            _allConfigList.Clear();
            IsLoaded = false;

            // 释放Addressables资源
            if (_assetHandle.IsValid()) {
                Addressables.Release(_assetHandle);
                _assetHandle = default;
            }

            LogUtils.Info($"[ConfigTable] 配置表已卸载，类型: {typeof(T).Name}");
        } catch (System.Exception ex) {
            LogUtils.Error(
                $"[ConfigTable] 卸载配置表失败，类型: {typeof(T).Name}，错误: {ex.Message}");
        }
    }
}

}