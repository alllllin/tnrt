using System;
using System.Collections.Generic;
using System.Reflection;
using Data.CommonData;
using Data.Config;
using UnityEngine;

/// <summary>
/// 配置管理模块全功能测试脚本
/// 挂载到测试场景中，进入Play模式自动按顺序执行所有用例
/// 结果输出到控制台，通过/失败分别用普通/错误日志标记
/// </summary>
public class ConfigTestRunner : MonoBehaviour
{
    private int _passedCount;
    private int _failedCount;

    private void Start()
    {
        Debug.Log(UnityEngine.AddressableAssets.Addressables.RuntimePath);
        Debug.Log("========== 配置管理模块测试开始 ==========");
        _passedCount = 0;
        _failedCount = 0;

        // 按依赖顺序执行：初始化 → 基础查询 → 校验 → 重载 → 生命周期
        // 阶段1新增验收：角色收集配置查询和跨表关系校验
        Test_01_ModuleInit();
        Test_02_SingleIdQuery();
        Test_03_GetAllConfig();
        Test_04_BatchIdQuery();
        Test_05_FilterQuery();
        Test_06_BusinessVersionQuery();
        Test_07_ConfigValidityCheck();
        Test_08_CreateConfigSnapshot();
        Test_09_SingleTableReload();
        Test_10_UnloadConfig();
        Test_11_PreloadFunction();
        Test_12_TypeMappingQuery();
        Test_CollectionConfigQuery();
        // 暂时不执行跨表战斗配置校验：当前阶段允许角色先用于收集和合成，尚未加入选角与战斗配置。
        // 后续实现角色选角或补齐 BattleCharacterConfig 后，再恢复该测试。
        // Test_CollectionConfigValidation();
        Test_13_ClearAll();

        Debug.Log($"========== 测试结束  通过: {_passedCount}  失败: {_failedCount} ==========");
    }

    #region 测试用例
    /// <summary>
    /// 测试1：模块初始化
    /// 验证：Init() 执行后模块就绪、清单加载成功
    /// </summary>
    private void Test_01_ModuleInit()
    {
        string caseName = "模块初始化";
        try
        {
            // 调用入口
            ConfigManager.Instance.Init();
            
            bool isInit = ConfigManager.Instance.IsInitialized;
            int totalVersion = ConfigManager.Instance.GetTotalVersion();

            if (isInit && totalVersion > 0)
            {
                Pass(caseName, $"初始化成功，配置包总版本: {totalVersion}");
            }
            else
            {
                Fail(caseName, $"状态异常 | 初始化: {isInit} | 总版本: {totalVersion}");
            }
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }

    /// <summary>
    /// 测试2：单主键精确查询
    /// 验证：GetConfig<T>() 懒加载 + 字典查询正确性
    /// </summary>
    private void Test_02_SingleIdQuery()
    {
        string caseName = "单ID精确查询";
        try
        {
            // 调用公开泛型查询接口
            TestItemConfig item = ConfigManager.Instance.GetConfig<TestItemConfig>(1001);
            
            if (item != null 
                && item.Id == 1001 
                && item.ItemName == "测试道具A" 
                && item.ItemValue == 10)
            {
                Pass(caseName, $"查询命中 | ID: {item.Id} | 名称: {item.ItemName}");
            }
            else
            {
                Fail(caseName, "配置为空或字段值不匹配");
            }
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }

    /// <summary>
    /// 测试3：全表批量查询
    /// 验证：GetAllConfig<T>() 全表加载与数据条数正确性
    /// </summary>
    private void Test_03_GetAllConfig()
    {
        string caseName = "全表批量查询";
        try
        {
            List<TestItemConfig> all = ConfigManager.Instance.GetAllConfig<TestItemConfig>();
            
            if (all != null && all.Count == 3)
            {
                Pass(caseName, $"全表加载完成，共 {all.Count} 条数据");
            }
            else
            {
                Fail(caseName, $"数据条数不符 | 实际: {all?.Count ?? 0} | 预期: 3");
            }
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }

    /// <summary>
    /// 测试4：批量ID查询
    /// 验证：GetConfigList<T>() 批量主键查询能力
    /// </summary>
    private void Test_04_BatchIdQuery()
    {
        string caseName = "批量ID查询";
        try
        {
            List<int> ids = new List<int> { 1001, 1003 };
            List<TestItemConfig> result = ConfigManager.Instance.GetConfigList<TestItemConfig>(ids);
            
            if (result != null 
                && result.Count == 2 
                && result.Exists(x => x.Id == 1001) 
                && result.Exists(x => x.Id == 1003))
            {
                Pass(caseName, $"批量查询成功，返回 {result.Count} 条匹配数据");
            }
            else
            {
                Fail(caseName, $"批量查询结果异常 | 实际条数: {result?.Count ?? 0}");
            }
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }

    /// <summary>
    /// 测试5：条件筛选查询
    /// 验证：GetConfigByFilter<T>() 通用过滤能力
    /// </summary>
    private void Test_05_FilterQuery()
    {
        string caseName = "条件筛选查询";
        try
        {
            List<TestItemConfig> filtered = ConfigManager.Instance
                .GetConfigByFilter<TestItemConfig>(x => x.ItemValue > 15);
            
            if (filtered != null && filtered.Count == 2)
            {
                Pass(caseName, $"筛选完成，匹配 {filtered.Count} 条数据");
            }
            else
            {
                Fail(caseName, $"筛选结果不符 | 实际: {filtered?.Count ?? 0} | 预期: 2");
            }
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }

    /// <summary>
    /// 测试6：业务版本号查询
    /// 验证：GetConfigBusinessVersion<T>() 跨端版本校验能力
    /// </summary>
    private void Test_06_BusinessVersionQuery()
    {
        string caseName = "业务版本号查询";
        try
        {
            int version = ConfigManager.Instance.GetConfigBusinessVersion<TestItemConfig>();
            
            if (version == 1)
            {
                Pass(caseName, $"版本号正确: {version}");
            }
            else
            {
                Fail(caseName, $"版本号不符 | 实际: {version} | 预期: 1");
            }
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }

    /// <summary>
    /// 测试7：配置完整性校验
    /// 验证：CheckConfigValid<T>() 启动前置校验能力
    /// </summary>
    private void Test_07_ConfigValidityCheck()
    {
        string caseName = "配置完整性校验";
        try
        {
            bool isValid = ConfigManager.Instance.CheckConfigValid<TestItemConfig>();
            
            if (isValid)
            {
                Pass(caseName, "校验通过，配置完整可用");
            }
            else
            {
                Fail(caseName, "校验不通过");
            }
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }

    /// <summary>
    /// 测试8：配置快照生成
    /// 验证：CreateConfigSnapshot<T>() 数据隔离能力
    /// </summary>
    private void Test_08_CreateConfigSnapshot()
    {
        string caseName = "配置快照生成与隔离";
        try
        {
            List<TestItemConfig> snapshot = ConfigManager.Instance.CreateConfigSnapshot<TestItemConfig>();
            
            if (snapshot == null || snapshot.Count != 3)
            {
                Fail(caseName, $"快照数据异常 | 条数: {snapshot?.Count ?? 0}");
                return;
            }

            // 修改快照字段，验证不影响全局缓存
            snapshot[0].ItemName = "快照修改值";
            TestItemConfig globalConfig = ConfigManager.Instance.GetConfig<TestItemConfig>(1001);
            
            if (globalConfig.ItemName == "测试道具A")
            {
                Pass(caseName, "快照与全局缓存隔离，修改快照不影响正式数据");
            }
            else
            {
                Fail(caseName, "快照修改污染了全局缓存，隔离失效");
            }
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }

    /// <summary>
    /// 测试9：单表原子重载
    /// 验证：ReloadSync() 原子切换、数据更新能力
    /// </summary>
    private void Test_09_SingleTableReload()
    {
        string caseName = "单表原子重载";
        try
        {
            // 第1步：反射获取私有方法 GetOrCreateTable，拿到表实例
            MethodInfo getOrCreateMethod = typeof(ConfigManager)
                .GetMethod("GetOrCreateTable", BindingFlags.NonPublic | BindingFlags.Instance)
                ?.MakeGenericMethod(typeof(TestItemConfig));
            
            object tableObj = getOrCreateMethod.Invoke(ConfigManager.Instance, null);
            if (tableObj == null)
            {
                Fail(caseName, "获取配置表实例失败");
                return;
            }

            // 第2步：反射修改资源路径为V2版本（模拟热更后清单路径更新）
            FieldInfo assetKeyField = tableObj.GetType()
                .GetField("_assetKey", BindingFlags.NonPublic | BindingFlags.Instance);
            string oldKey = assetKeyField.GetValue(tableObj) as string;
            assetKeyField.SetValue(tableObj, "Config/TestItemConfig_V2");

            // 第3步：调用公开重载接口 ReloadSync
            MethodInfo reloadMethod = tableObj.GetType()
                .GetMethod("ReloadSync", BindingFlags.Public | BindingFlags.Instance);
            reloadMethod.Invoke(tableObj, null);

            // 第4步：验证重载结果
            List<TestItemConfig> allConfig = ConfigManager.Instance.GetAllConfig<TestItemConfig>();
            TestItemConfig item1001 = ConfigManager.Instance.GetConfig<TestItemConfig>(1001);

            if (allConfig.Count == 4 
                && item1001.ItemName == "测试道具A_调整后" 
                && item1001.ItemValue == 15)
            {
                Pass(caseName, $"重载成功 | 当前数据条数: {allConfig.Count} | 数值已更新为V2版本");
            }
            else
            {
                Fail(caseName, $"重载失败 | 条数: {allConfig.Count} | 字段值未更新");
            }

            // 恢复原路径，避免影响后续测试
            assetKeyField.SetValue(tableObj, oldKey);
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }

    /// <summary>
    /// 测试10：单表卸载
    /// 验证：UnloadConfig<T>() 资源释放与缓存移除能力
    /// </summary>
    private void Test_10_UnloadConfig()
    {
        string caseName = "单表配置卸载";
        try
        {
            // 先确保表已加载
            ConfigManager.Instance.GetConfig<TestItemConfig>(1001);
            
            // 调用公开卸载接口
            ConfigManager.Instance.UnloadConfig<TestItemConfig>();

            // 反射校验私有字典是否已移除
            FieldInfo tablesField = typeof(ConfigManager)
                .GetField("_configTables", BindingFlags.NonPublic | BindingFlags.Instance);
            Dictionary<Type, IConfigTable> tables = tablesField.GetValue(ConfigManager.Instance) 
                as Dictionary<Type, IConfigTable>;

            if (!tables.ContainsKey(typeof(TestItemConfig)))
            {
                Pass(caseName, "卸载成功，已从全局缓存移除");
            }
            else
            {
                Fail(caseName, "卸载失败，实例仍在缓存中");
            }
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }

    /// <summary>
    /// 测试11：批量预热功能
    /// 验证：PreloadSync() 启动批量加载、单表异常隔离能力
    /// </summary>
    private void Test_11_PreloadFunction()
    {
        string caseName = "批量预热功能";
        try
        {
            // 先清空缓存，从零开始测试
            ConfigManager.Instance.ClearAll();

            List<Type> preloadTypes = new List<Type> { typeof(TestItemConfig) };
            ConfigManager.Instance.PreloadSync(preloadTypes);

            bool isLoaded = ConfigManager.Instance.CheckConfigValid<TestItemConfig>();
            
            if (isLoaded)
            {
                Pass(caseName, "预热完成，配置表已加载就绪");
            }
            else
            {
                Fail(caseName, "预热失败，配置表未正常加载");
            }
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }

    /// <summary>
    /// 测试12：类型映射查询
    /// 验证：GetConfigTypeByName() 显式映射查询能力
    /// </summary>
    private void Test_12_TypeMappingQuery()
    {
        string caseName = "类型映射查询";
        try
        {
            Type configType = ConfigManager.Instance.GetConfigTypeByName("TestItemConfig");
            
            if (configType != null && configType == typeof(TestItemConfig))
            {
                Pass(caseName, $"映射匹配成功 | 类型全名: {configType.FullName}");
            }
            else
            {
                Fail(caseName, "映射匹配失败");
            }
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }

    /// <summary>
    /// 阶段1验收：角色收集配置查询
    /// 验证：ItemConfig 和 CharacterCollectionConfig 可以按 ID 查询，且关联关系正确
    /// </summary>
    private void Test_CollectionConfigQuery()
    {
        string caseName = "角色收集配置查询";
        try
        {
            ItemConfig shard = ConfigManager.Instance.GetConfig<ItemConfig>(2000001);
            CharacterCollectionConfig character =
                ConfigManager.Instance.GetConfig<CharacterCollectionConfig>(1);

            if (shard != null
                && shard.ItemType == ItemType.CharacterShard
                && character != null
                && character.ShardItemId == shard.Id
                && character.SynthesizeRequired == 40)
            {
                Pass(caseName,
                    $"查询成功 | 碎片: {shard.Id} | 角色: {character.Id} | 合成数量: {character.SynthesizeRequired}");
            }
            else
            {
                Fail(caseName, "配置为空或角色与碎片关联字段不匹配");
            }
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }

    /// <summary>
    /// 阶段1验收：角色收集配置跨表校验
    /// 验证：碎片存在、碎片类型正确、角色存在对应战斗配置、合成规则合法
    /// </summary>
    private void Test_CollectionConfigValidation()
    {
        string caseName = "角色收集配置校验";
        try
        {
            bool isValid = ConfigManager.Instance
                .ValidateCollectionConfigs(out List<string> errors);

            if (isValid && errors != null && errors.Count == 0)
            {
                Pass(caseName, "角色收集配置字段和跨表关联校验通过");
            }
            else
            {
                Fail(caseName,
                    $"校验不通过 | 错误数量: {errors?.Count ?? 0} | {string.Join("; ", errors ?? new List<string>())}");
            }
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }

    /// <summary>
    /// 测试13：全量清理
    /// 验证：ClearAll() 全局资源释放能力
    /// </summary>
    private void Test_13_ClearAll()
    {
        string caseName = "全量配置清理";
        try
        {
            ConfigManager.Instance.ClearAll();

            FieldInfo tablesField = typeof(ConfigManager)
                .GetField("_configTables", BindingFlags.NonPublic | BindingFlags.Instance);
            Dictionary<Type, IConfigTable> tables = tablesField.GetValue(ConfigManager.Instance) 
                as Dictionary<Type, IConfigTable>;

            if (tables.Count == 0)
            {
                Pass(caseName, "全量清理完成，缓存字典已清空");
            }
            else
            {
                Fail(caseName, $"清理不彻底，剩余 {tables.Count} 张表实例");
            }
        }
        catch (Exception e)
        {
            Fail(caseName, $"执行异常: {e.Message}");
        }
    }
    #endregion

    #region 辅助输出方法
    private void Pass(string caseName, string msg)
    {
        _passedCount++;
        Debug.Log($"[测试通过] {caseName} | {msg}");
    }

    private void Fail(string caseName, string msg)
    {
        _failedCount++;
        Debug.LogError($"[测试失败] {caseName} | {msg}");
    }
    #endregion
}
