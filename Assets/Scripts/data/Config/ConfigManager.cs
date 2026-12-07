using System;
using System.Collections.Generic;
using Infrastructure.Common;
using UnityEngine.AddressableAssets;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;
using Data.CommonData;

namespace Data.Config {
/// <summary>
/// 全局配置管理器
/// 配置模块对外的唯一入口，负责所有配置表的统一调度与生命周期管理
/// 脚本内部的反射可以改工厂，面试应该是加分点
/// </summary>
public sealed class ConfigManager : Singleton<ConfigManager> {
    // 配置清单：配置包的索引目录
    private ConfigManifest _manifest;
// 泛型配置表缓存：类型 -> 对应表容器实例
    private Dictionary<Type, IConfigTable> _configTables;

/// <summary>
/// 配置ID -> 类型的显式映射表
/// 替代脆弱的反射查找，稳定可靠
/// </summary>
    private Dictionary<string, Type> _configTypeMap;
/// <summary>
/// 模块是否已初始化完成
/// </summary>
    public bool IsInitialized {
        get;
        private set;
    }
/// <summary>
/// 获取或创建指定类型的配置表容器
/// 内部统一入口，保证单表全局唯一实例
/// </summary>
    private ConfigTable<T> GetOrCreateTable<T>() where T : BaseConfig {
        Type configType = typeof(T);

        // 已存在则直接返回
        if (_configTables.TryGetValue(configType, out IConfigTable tableObj)) {
            return tableObj as ConfigTable<T>;
        }

        // 不存在则创建新实例：从清单中查找对应资源路径
        // 约定：配置表类型名与清单中的ConfigId一一对应，如RoleConfig对应ConfigId为"RoleConfig"
        if (!TryGetRegisteredConfigId(configType, out string configId))
        {
            LogUtils.Error($"[ConfigManager] 配置类型未注册，类型: {configType.Name}");
            return null;
        }
        string assetPath = GetAssetPathByConfigId(configId);
        if (string.IsNullOrEmpty(assetPath)) {
            LogUtils.Error(
                $"[ConfigManager] 配置表资源路径无效，ConfigId: {configId}");
            return null;
        }
        ConfigTable<T> newTable = new ConfigTable<T>(assetPath);
        // 首次创建触发懒加载，加载成功才加入字典
        newTable.LoadSync();
        if (newTable.IsLoaded) {
            _configTables[configType] = newTable;
            return newTable;
        }

        LogUtils.Error(
            $"[ConfigManager] 配置表加载失败，不加入缓存，ConfigId: {configId}");
        return null;
    }

/// <summary>
/// 从清单中查找配置表对应的资源路径
/// </summary>
    private string GetAssetPathByConfigId(string configId) {
        if (_manifest == null || _manifest.ConfigEntries == null) {
            LogUtils.Error(
                $"[ConfigManager] 配置清单未加载，无法查找配置: {configId}");
            return string.Empty;
        }

        foreach (ConfigEntry entry in _manifest.ConfigEntries) {
            if (entry.ConfigId == configId) {
                return entry.AssetPath;
            }
        }

        LogUtils.Error(
            $"[ConfigManager] 配置表不在清单中，ConfigId: {configId}");
        return string.Empty;
    }


    /// <summary>
/// 注册所有配置表类型
/// 新增配置表在此处追加一行即可
/// </summary>
    private void RegisterConfigTypes() {
        _configTypeMap = new Dictionary<string, Type>
        {
            // 测试配置表
        { "TestItemConfig", typeof(Data.CommonData.TestItemConfig) },
        { nameof(ItemConfig), typeof(ItemConfig) },
        { nameof(CharacterCollectionConfig), typeof(CharacterCollectionConfig) },
        { nameof(BattleCharacterConfig), typeof(BattleCharacterConfig) },
        { nameof(BattleGlobalConfig), typeof(BattleGlobalConfig) }
        
        // 后续正式业务配置在此处追加
        };
    }
    private bool TryGetRegisteredConfigId(Type configType, out string configId)
    {
        configId = null;

        if (_configTypeMap == null)
        {
            return false;
        }

        foreach (KeyValuePair<string, Type> pair in _configTypeMap)
        {
            if (pair.Value == configType)
            {
                configId = pair.Key;
                return true;
            }
        }

        return false;
    }
/// <summary>
/// 模块初始化
/// 由游戏入口统一调用，完成类型注册、清单加载
/// 清单加载失败不会标记初始化完成，避免假就绪状态
/// </summary>
    public void Init() {
        if (IsInitialized) return;

        // 1. 注册所有配置表类型映射
        RegisterConfigTypes();
        _configTables = new Dictionary<Type, IConfigTable>();

        // 2. 加载配置清单
        LoadManifestSync();

        // 3. 清单加载成功，才标记模块就绪
        if (_manifest != null) {
            IsInitialized = true;
            LogUtils.Info("[ConfigManager] 配置管理模块初始化完成");
        } else {
            LogUtils.Error("[ConfigManager] 配置管理模块初始化失败：清单加载失败");
        }
    }

/// <summary>
/// 同步加载全局清单
/// </summary>
    private void LoadManifestSync() {
        _manifest = LoadManifestInternal();

        if (_manifest != null) {
            LogUtils.Info(
                $"[ConfigManager] 配置清单加载完成，总版本: {_manifest.TotalVersion}，配置表数量: {_manifest.TotalCount}");
        }
    }
/// <summary>
/// 纯函数：加载并返回最新清单，不修改全局状态
/// try-finally 保证 Addressables 句柄一定释放，无资源泄漏
/// </summary>
    private ConfigManifest LoadManifestInternal() {
        const string manifestKey = "Assets/GameData/Configs/ConfigManifest.json";
        AsyncOperationHandle<UnityEngine.TextAsset> handle = default;

        try {
            handle = Addressables.LoadAssetAsync<UnityEngine.TextAsset>(manifestKey);
            UnityEngine.TextAsset manifestAsset = handle.WaitForCompletion();

            if (manifestAsset == null) {
                LogUtils.Error("[ConfigManager] 配置清单资源加载失败，资源为空");
                return null;
            }

            ConfigManifest manifest = SerializeHelper.FromJson<ConfigManifest>
                                      (manifestAsset.text);
            if (manifest == null) {
                LogUtils.Error("[ConfigManager] 配置清单反序列化失败，数据为空");
                return null;
            }

            return manifest;
        } catch (System.Exception ex) {
            LogUtils.Error($"[ConfigManager] 清单加载异常: {ex.Message}");
            return null;
        } finally {
            // 无论成功失败，统一释放句柄
            if (handle.IsValid()) {
                Addressables.Release(handle);
            }
        }
    }
    #region 通用查询服务
/// <summary>
/// 单主键精确查询，O(1) 时间复杂度
/// </summary>
/// <typeparam name="T">配置表类型</typeparam>
/// <param name="id">配置主键ID</param>
/// <returns>配置结构体，不存在返回null</returns>
    public T GetConfig<T>(int id) where T : BaseConfig {
        if (!IsInitialized) {
            LogUtils.Error("[ConfigManager] 模块未初始化，无法查询配置");
            return null;
        }

        ConfigTable<T> table = GetOrCreateTable<T>();
        if (table == null) return null; // 表创建失败直接返回空
        return table.GetConfig(id);
    }

    /// <summary>
    /// 仅检查配置表是否已经预热，不会触发同步加载。
    /// </summary>
    public bool IsConfigPreloaded<T>() where T : BaseConfig
    {
        if (_configTables == null)
        {
            return false;
        }

        return _configTables.ContainsKey(typeof(T));
    }

/// <summary>
/// 批量主键查询
/// </summary>
    public List<T> GetConfigList<T>(List<int> idList) where T : BaseConfig {
        if (!IsInitialized) {
            LogUtils.Error("[ConfigManager] 模块未初始化，无法批量查询配置");
            return new List<T>();
        }

        if (idList == null || idList.Count == 0) {
            return new List<T>();
        }

        ConfigTable<T> table = GetOrCreateTable<T>();
        if (table == null) return null; // 表创建失败直接返回空
        return table.GetConfigList(idList);
    }

/// <summary>
/// 获取全表配置
/// </summary>
    public List<T> GetAllConfig<T>() where T : BaseConfig {
        if (!IsInitialized) {
            LogUtils.Error("[ConfigManager] 模块未初始化，无法获取全表配置");
            return new List<T>();
        }

        ConfigTable<T> table = GetOrCreateTable<T>();
        if (table == null) return null; // 表创建失败直接返回空
        return table.GetAllConfig();
    }

/// <summary>
/// 条件筛选查询
/// 筛选逻辑由调用方定义，本模块不感知业务含义
/// </summary>
    public List<T> GetConfigByFilter<T>(Predicate<T> filter) where T : BaseConfig {
        if (!IsInitialized) {
            LogUtils.Error("[ConfigManager] 模块未初始化，无法筛选配置");
            return new List<T>();
        }

        if (filter == null) {
            return new List<T>();
        }

        ConfigTable<T> table = GetOrCreateTable<T>();
        if (table == null) return null; // 表创建失败直接返回空
        return table.GetConfigByFilter(filter);
    }
    #endregion

    #region 生命周期管理

/// <summary>
/// 增量重载：仅重载版本号变大的已加载配置表，卸载新清单中已删除的表
/// 热更新完成后由游戏入口统一调用
/// TODO：当前不支持已加载表的资源路径变更，路径变化需卸载后重新加载生效
/// </summary>
    public void ReloadIncremental() {
        if (!IsInitialized) return;

        ConfigManifest oldManifest = _manifest;
        if (oldManifest == null) {
            LogUtils.Warning("[ConfigManager] 旧清单为空，无法执行增量重载");
            return;
        }

        // 1. 加载最新清单
        ConfigManifest newManifest = LoadManifestInternal();
        if (newManifest == null) {
            LogUtils.Error("[ConfigManager] 新清单加载失败，终止增量重载，保留旧配置");
            return;
        }

        // ========== 修复点1：增加清单数据完整性校验，避免空引用 ==========
        if (oldManifest.ConfigEntries == null || newManifest.ConfigEntries == null) {
            LogUtils.Error("[ConfigManager] 清单数据不完整，ConfigEntries 为空，终止增量重载");
            return;
        }

        int reloadCount = 0;
        int unloadCount = 0;

        // 2. 正向遍历：仅重载版本号变大且已加载的表
        foreach (ConfigEntry newEntry in newManifest.ConfigEntries) {
            ConfigEntry oldEntry = oldManifest.ConfigEntries.Find(e => e.ConfigId ==
                                   newEntry.ConfigId);

            // 旧版存在且版本号未变大，跳过（版本不变/回退均不重载）
            if (oldEntry != null && newEntry.Version <= oldEntry.Version) {
                continue;
            }

            // 类型未注册，跳过
            if (!_configTypeMap.TryGetValue(newEntry.ConfigId, out Type configType)) {
                continue;
            }

            // 仅已加载的表执行重载
            if (_configTables.TryGetValue(configType, out IConfigTable table)) {
                // ========== 修复点2：通过版本号变化判断重载是否成功，计数精准 ==========
                int oldVersion = table.Version;
                table.ReloadSync();

                if (table.Version > oldVersion) {
                    reloadCount++;
                } else {
                    LogUtils.Warning(
                        $"[ConfigManager] 配置表重载未生效，版本未变化，类型: {newEntry.ConfigId}");
                }
            }
        }

        // 3. 反向遍历：卸载新清单中已删除的配置表
        foreach (ConfigEntry oldEntry in oldManifest.ConfigEntries) {
            bool existsInNew = false;
            foreach (ConfigEntry newEntry in newManifest.ConfigEntries) {
                if (newEntry.ConfigId == oldEntry.ConfigId) {
                    existsInNew = true;
                    break;
                }
            }

            if (!existsInNew) {
                if (_configTypeMap.TryGetValue(oldEntry.ConfigId, out Type configType)) {
                    if (_configTables.TryGetValue(configType, out IConfigTable table)) {
                        table.Unload();
                        _configTables.Remove(configType);
                        unloadCount++;
                    }
                }
            }
        }

        // 4. 全部处理完成后，更新全局清单
        _manifest = newManifest;

        LogUtils.Info(
            $"[ConfigManager] 配置增量重载完成，总版本: {_manifest.TotalVersion}，成功重载: {reloadCount} 张，卸载: {unloadCount} 张");
    }
/// <summary>
/// 卸载指定配置表，释放内存
/// </summary>
    public void UnloadConfig<T>() where T : BaseConfig {
        Type configType = typeof(T);
        if (_configTables.TryGetValue(configType, out IConfigTable tableObj)) {
            ConfigTable<T> table = tableObj as ConfigTable<T>;
            table.Unload();
            _configTables.Remove(configType);
        }
    }

/// <summary>
/// 清空所有配置缓存，释放全部内存
/// </summary>
    public void ClearAll() {
        if (_configTables == null) return;
        foreach (IConfigTable table in _configTables.Values) {
            table.Unload();
        }

        _configTables.Clear();
        LogUtils.Info("[ConfigManager] 所有配置已卸载");
    }
    #endregion
    #region 热更高载与快照
/// <summary>
/// 同步批量预热指定配置表
/// 启动阶段调用，将加载开销前置
/// 单个类型预热失败不影响其他类型，加载成功才加入全局缓存
/// </summary>
    public bool PreloadSync(List<Type> configTypes) {
        if (!IsInitialized || configTypes == null || configTypes.Count == 0) return false;

        int successCount = 0;
        int failCount = 0;
        LogUtils.Info(
            $"[ConfigManager] 开始批量预热配置，待预热数量: {configTypes.Count}");

        foreach (Type type in configTypes) {
            try {
                // 1. 类型约束校验：必须继承 BaseConfig，否则直接跳过
                if (!typeof(BaseConfig).IsAssignableFrom(type)) {
                    LogUtils.Warning(
                        $"[ConfigManager] 跳过预热，类型不符合配置表约束: {type.Name}");
                    failCount++;
                    continue;
                }

                // 已存在则跳过
                if (_configTables.ContainsKey(type)) {
                    successCount++;
                    continue;
                }

                // 2. 校验资源路径
                // 通过注册表取得配置 ID，避免预热逻辑直接依赖类型名。
                if (!TryGetRegisteredConfigId(type, out string configId))
                {
                    LogUtils.Warning(
                        $"[ConfigManager] 跳过预热，配置类型未注册，类型: {type.Name}");
                    failCount++;
                    continue;
                }

                string assetPath = GetAssetPathByConfigId(configId);
                if (string.IsNullOrEmpty(assetPath)) {
                    LogUtils.Warning(
                        $"[ConfigManager] 跳过预热，配置表路径无效，类型: {type.Name}");
                    failCount++;
                    continue;
                }

                // 3. 创建配置表容器实例
                Type tableType = typeof(ConfigTable<>).MakeGenericType(type);
                IConfigTable table = Activator.CreateInstance(tableType,
                                     assetPath) as IConfigTable;

                if (table == null) {
                    LogUtils.Error(
                        $"[ConfigManager] 预热失败，无法创建配置表容器，类型: {type.Name}");
                    failCount++;
                    continue;
                }

                // 4. 执行加载
                table.LoadSync();

                // 5. 仅加载成功才加入全局缓存，失败实例直接丢弃
                if (table.IsLoaded) {
                    _configTables[type] = table;
                    successCount++;
                } else {
                    LogUtils.Warning(
                        $"[ConfigManager] 预热失败，配置表加载未成功，类型: {type.Name}");
                    failCount++;
                }
            } catch (System.Exception ex) {
                // 单个类型异常不中断整体预热流程
                LogUtils.Error(
                    $"[ConfigManager] 预热异常，类型: {type.Name}，错误: {ex.Message}");
                failCount++;
            }
        }

        LogUtils.Info(
            $"[ConfigManager] 批量预热完成，成功: {successCount}，失败: {failCount}");

        return failCount == 0;
    }

/// <summary>
/// 生成指定配置表的只读快照
/// 用于战斗等需要隔离配置版本的场景
/// </summary>
    public List<T> CreateConfigSnapshot<T>() where T : BaseConfig {
        if (!IsInitialized) {
            LogUtils.Error("[ConfigManager] 模块未初始化，无法生成快照");
            return new List<T>();
        }

        ConfigTable<T> table = GetOrCreateTable<T>();
        if (table == null) return null; // 表创建失败直接返回空
        return table.CreateSnapshot();
    }
    #endregion
    #region 版本与校验
/// <summary>
/// 获取配置包总版本号
/// </summary>
    public int GetTotalVersion() {
        if (_manifest == null) return 0;
        return _manifest.TotalVersion;
    }

/// <summary>
/// 获取指定配置表的业务版本号（用于跨端一致性校验）
/// 返回-1表示表不存在或清单未加载
/// </summary>
public int GetConfigBusinessVersion<T>() where T : BaseConfig
{
    if (!IsInitialized || _manifest == null || _manifest.ConfigEntries == null)
    {
        return -1;
    }

    string configId = typeof(T).Name;
    ConfigEntry entry = _manifest.ConfigEntries.Find(e => e.ConfigId == configId);
    
    return entry?.Version ?? -1;
}

/// <summary>
/// 校验指定配置表是否完整可用
/// </summary>
    public bool CheckConfigValid<T>() where T : BaseConfig {
        if (!IsInitialized) return false;

        ConfigTable<T> table = GetOrCreateTable<T>();
        if (table == null) return false; // 表创建失败直接返回空
        return table.IsLoaded && table.GetAllConfig().Count > 0;
    }

    /// <summary>
    /// 校验角色收集相关配置的字段和跨表关系。
    /// 该方法会按需加载 ItemConfig、CharacterCollectionConfig 和 BattleCharacterConfig。
    /// </summary>
    /// <param name="errors">校验失败时返回全部错误，成功时为空列表。</param>
    /// <returns>所有配置均通过校验时返回 true。</returns>
    public bool ValidateCollectionConfigs(out List<string> errors)
    {
        errors = new List<string>();
        if (!IsInitialized)
        {
            errors.Add("配置管理模块未初始化");
            return false;
        }

        List<ItemConfig> itemConfigs = GetAllConfig<ItemConfig>();
        List<CharacterCollectionConfig> characterConfigs =
            GetAllConfig<CharacterCollectionConfig>();
        List<BattleCharacterConfig> battleCharacterConfigs =
            GetAllConfig<BattleCharacterConfig>();

        bool valid = CollectionConfigValidator.Validate(
            itemConfigs,
            characterConfigs,
            battleCharacterConfigs,
            out errors);

        if (!valid)
        {
            foreach (string error in errors)
            {
                LogUtils.Error($"[ConfigManager] 收集配置校验失败: {error}");
            }
        }

        return valid;
    }
    #endregion
    /// <summary>
    /// 根据配置ID查找对应类型（供编辑器、工具链调用）
    /// </summary>
    public Type GetConfigTypeByName(string configId)
    {
        if (_configTypeMap == null) return null;
        _configTypeMap.TryGetValue(configId, out Type type);
        return type;
    }
}
}
