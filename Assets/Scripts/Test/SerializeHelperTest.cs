using System;
using UnityEditor;
using UnityEngine;

/*namespace Infrastructure.Common.Editor {
/// <summary>
/// SerializeHelper序列化工具全量测试
/// 编辑器菜单一键执行，验证所有接口功能正常
/// </summary>
public static class SerializeHelperTest {
    // 测试用配置结构体，模拟游戏配置表的字段写法
    [Serializable]
    public struct TestRoleConfig {
        public int Id;
        public string Name;
        public int Attack;
        public float Speed;
        public TestQuality Quality;
        public string Description;
    }

    // 测试用枚举
    public enum TestQuality {
        Common = 0,
        Rare = 1,
        Legend = 2
    }

    [MenuItem("Tools/序列化工具/功能全量测试")]
    public static void RunAllTests() {
        LogUtils.Info("=== 开始 SerializeHelper 全量测试 ===");

        try {
            TestSerialize();
            TestDeserializeStrict();
            TestTryFromJson();
            TestTryFromJsonOut();
            TestDeepClone();
            TestIsValidJson();
            TestNullAndEmpty();

            LogUtils.Info("=== 所有测试用例执行完成，全部通过 ===");
            EditorUtility.DisplayDialog("测试结果",
                                        "所有序列化测试用例执行通过！", "确定");
        } catch (Exception ex) {
            LogUtils.Error($"测试执行失败: {ex.Message}\n{ex.StackTrace}");
            EditorUtility.DisplayDialog("测试失败", $"测试执行异常: {ex.Message}",
                                        "确定");
        }
    }

    #region 1. 序列化测试
    private static void TestSerialize() {
        LogUtils.Info("[1/7] 测试序列化能力");

        var config = new TestRoleConfig {
            Id = 1001,
            Name = "漩涡鸣人",
            Attack = 150,
            Speed = 3.5f,
            Quality = TestQuality.Legend,
            Description = "七代目火影"
        };

        // 基础压缩序列化
        string compactJson = SerializeHelper.ToJson(config);
        LogUtils.Info($"压缩格式序列化结果:\n{compactJson}");

        // 格式化序列化
        string formattedJson = SerializeHelper.ToJsonFormatted(config);
        LogUtils.Info($"格式化序列化结果:\n{formattedJson}");

        if (string.IsNullOrEmpty(compactJson) || string.IsNullOrEmpty(formattedJson))
            throw new Exception("序列化结果为空，测试失败");

        LogUtils.Info("[1/7] 序列化测试通过");
    }
    #endregion

    #region 2. 严格模式反序列化测试
    private static void TestDeserializeStrict() {
        LogUtils.Info("[2/7] 测试严格模式反序列化");

        string json =
            "{\"Id\":1002,\"Name\":\"宇智波佐助\",\"Attack\":180,\"Speed\":3.8,\"Quality\":2}";
        TestRoleConfig config = SerializeHelper.FromJson<TestRoleConfig>(json);

        if (config.Id != 1002 || config.Name != "宇智波佐助" ||
                config.Attack != 180)
            throw new Exception(
                $"反序列化结果不符，预期Id=1002，实际Id={config.Id}");

        // 验证多余字段不报错（兼容热更增减字段）
        string jsonWithExtra =
            "{\"Id\":1003,\"Name\":\"春野樱\",\"ExtraField\":\"多余字段\",\"Attack\":120}";
        TestRoleConfig config2 = SerializeHelper.FromJson<TestRoleConfig>
                                 (jsonWithExtra);
        if (config2.Id != 1003)
            throw new Exception("多余字段导致反序列化失败");

        LogUtils.Info("[2/7] 严格模式反序列化测试通过");
    }
    #endregion

    #region 3. 容错反序列化（带默认值）测试
    private static void TestTryFromJson() {
        LogUtils.Info("[3/7] 测试容错式反序列化（带默认值）");

        // 合法JSON正常解析
        string validJson = "{\"Id\":2001,\"Name\":\"旗木卡卡西\"}";
        TestRoleConfig result = SerializeHelper.TryFromJson<TestRoleConfig>(validJson);
        if (result.Id != 2001)
            throw new Exception("合法JSON容错解析失败");

        // 非法JSON返回默认值，不抛异常
        string invalidJson = "{这是非法json";
        TestRoleConfig defaultResult = SerializeHelper.TryFromJson<TestRoleConfig>
                                       (invalidJson);
        if (defaultResult.Id != 0)
            throw new Exception("非法JSON未返回默认值");

        // 自定义默认值生效
        TestRoleConfig customDefault = new TestRoleConfig { Id = 9999 };
        TestRoleConfig result2 = SerializeHelper.TryFromJson(invalidJson,
                                 customDefault);
        if (result2.Id != 9999)
            throw new Exception("自定义默认值未生效");

        LogUtils.Info("[3/7] 容错反序列化测试通过");
    }
    #endregion

    #region 4. 布尔返回式反序列化测试
    private static void TestTryFromJsonOut() {
        LogUtils.Info("[4/7] 测试布尔返回式反序列化");

        string validJson = "{\"Id\":3001}";
        bool success = SerializeHelper.TryFromJson<TestRoleConfig>(validJson,
                       out var result);
        if (!success || result.Id != 3001)
            throw new Exception("合法JSON布尔解析失败");

        string invalidJson = "非法内容";
        bool fail = SerializeHelper.TryFromJson<TestRoleConfig>(invalidJson, out _);
        if (fail)
            throw new Exception("非法JSON布尔解析未返回false");

        LogUtils.Info("[4/7] 布尔返回式反序列化测试通过");
    }
    #endregion

    #region 5. 深拷贝测试
    private static void TestDeepClone() {
        LogUtils.Info("[5/7] 测试深拷贝能力");

        var source = new TestRoleConfig {
            Id = 4001,
            Name = "奈良鹿丸",
            Attack = 100
        };

        TestRoleConfig clone = SerializeHelper.DeepClone(source);
        // 修改拷贝对象，验证不影响原对象
        clone.Attack = 999;

        if (source.Attack != 100)
            throw new Exception("深拷贝失效，修改拷贝对象影响了原对象");

        if (clone.Attack != 999)
            throw new Exception("深拷贝修改失败");

        LogUtils.Info("[5/7] 深拷贝测试通过");
    }
    #endregion

    #region 6. JSON格式校验测试
    private static void TestIsValidJson() {
        LogUtils.Info("[6/7] 测试JSON格式校验");

        // 合法用例：预期返回true
        bool validResult1 = SerializeHelper.IsValidJson("{\"Id\":1}");
        bool validResult2 = SerializeHelper.IsValidJson("[1,2,3]");

        // 非法用例：预期返回false
        bool invalidResult1 = SerializeHelper.IsValidJson("abc");
        bool invalidResult2 = SerializeHelper.IsValidJson("");
        bool invalidResult3 = SerializeHelper.IsValidJson(null);

        // 合法用例被判定为非法 → 测试失败
        if (!validResult1 || !validResult2)
            throw new Exception("合法JSON校验失败，误判为非法");

        // 非法用例被判定为合法 → 测试失败
        if (invalidResult1 || invalidResult2 || invalidResult3)
            throw new Exception("非法JSON校验失败，误判为合法");

        LogUtils.Info("[6/7] 格式校验测试通过");
    }
    #endregion

    #region 7. 空值/null边界测试
    private static void TestNullAndEmpty() {
        LogUtils.Info("[7/7] 测试空值/null边界处理");

        // 严格模式：null和空字符串应抛出异常
        bool throwNull = false;
        try {
            SerializeHelper.FromJson<TestRoleConfig>(null);
        } catch (ArgumentException) {
            throwNull = true;
        }
        if (!throwNull)
            throw new Exception("严格模式null输入未抛异常");

        bool throwEmpty = false;
        try {
            SerializeHelper.FromJson<TestRoleConfig>(string.Empty);
        } catch (ArgumentException) {
            throwEmpty = true;
        }
        if (!throwEmpty)
            throw new Exception("严格模式空字符串输入未抛异常");

        // 容错模式：空值返回默认值
        var result = SerializeHelper.TryFromJson<TestRoleConfig>(string.Empty);
        if (result.Id != 0)
            throw new Exception("容错模式空字符串未返回默认值");

        LogUtils.Info("[7/7] 空值边界测试通过");
    }
    #endregion
}
}*/