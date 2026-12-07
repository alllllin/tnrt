using UnityEngine;
using Data.SaveManager;
using Infrastructure.Common;

public class SaveModuleTest : MonoBehaviour
{
    private const string TEST_USER_A = "test_user_01";
    private const string TEST_USER_B = "test_user_02";
    private const string TEST_KEY = "test_player_data";
    private const string TEST_VALUE_A = "{\"level\":10,\"score\":999}";

    void Start()
    {
        LogUtils.Info("========== 存档模块主流程测试开始 ==========");
        RunMainFlowTest();
    }

    private void RunMainFlowTest()
    {
        // 1. 初始化账号A
        SaveManager.Instance.Initialize(TEST_USER_A);
        LogUtils.Info($"1. 初始化账号完成：{TEST_USER_A}");

        // 2. 读取默认设置，验证初始值是否与约定一致
        GameSettings defaultSettings = SaveManager.Instance.GetSettings();
        bool isDefaultCorrect = 
            Mathf.Approximately(defaultSettings.musicVolume, 1.0f) &&
            Mathf.Approximately(defaultSettings.sfxVolume, 1.0f) &&
            defaultSettings.isFullScreen == true;
        LogUtils.Info($"2. 默认设置校验：{(isDefaultCorrect ? "通过" : "失败")}");
        LogUtils.Info($"  主音量：{defaultSettings.musicVolume}, 音效音量：{defaultSettings.sfxVolume}, 全屏：{defaultSettings.isFullScreen}");

        // 3. 读取不存在的业务数据，预期返回 null
        string nullData = SaveManager.Instance.GetBusinessData(TEST_KEY);
        LogUtils.Info($"3. 不存在的业务数据：{(nullData == null ? "null（符合预期）" : "异常")}");

        // 4. 写入业务数据，读回验证一致性
        SaveManager.Instance.SetBusinessData(TEST_KEY, TEST_VALUE_A);
        string readBack = SaveManager.Instance.GetBusinessData(TEST_KEY);
        bool writeCorrect = readBack == TEST_VALUE_A;
        LogUtils.Info($"4. 业务数据读写校验：{(writeCorrect ? "通过" : "失败")}");

        // 5. 更新全局设置，验证生效
        var newSettings = GameSettings.Default;
        newSettings.musicVolume = 0.5f;
        newSettings.sfxVolume = 0.7f;
        newSettings.isFullScreen = false;
        SaveManager.Instance.UpdateSettings(newSettings);
        
        GameSettings updatedSettings = SaveManager.Instance.GetSettings();
        bool updateCorrect = 
            Mathf.Approximately(updatedSettings.musicVolume, 0.5f) &&
            Mathf.Approximately(updatedSettings.sfxVolume, 0.7f) &&
            updatedSettings.isFullScreen == false;
        LogUtils.Info($"5. 设置更新校验：{(updateCorrect ? "通过" : "失败")}");

        // 6. 全量同步存盘
        SaveManager.Instance.SaveAll();
        LogUtils.Info("6. 全量存盘执行完成");

        // 7. 切换到账号B，验证数据隔离
        SaveManager.Instance.SwitchUser(TEST_USER_B);
        string userBData = SaveManager.Instance.GetBusinessData(TEST_KEY);
        GameSettings userBSettings = SaveManager.Instance.GetSettings();
        bool isolateCorrect = 
            userBData == null && 
            Mathf.Approximately(userBSettings.musicVolume, 1.0f);
        LogUtils.Info($"7. 账号数据隔离校验：{(isolateCorrect ? "通过" : "失败")}");

        // 8. 切回账号A，验证数据保留
        SaveManager.Instance.SwitchUser(TEST_USER_A);
        string userAData = SaveManager.Instance.GetBusinessData(TEST_KEY);
        bool retainCorrect = userAData == TEST_VALUE_A;
        LogUtils.Info($"8. 切回账号数据保留校验：{(retainCorrect ? "通过" : "失败")}");

        // 9. 删除存档，验证重置
        SaveManager.Instance.DeleteSave();
        string afterDeleteData = SaveManager.Instance.GetBusinessData(TEST_KEY);
        GameSettings afterDeleteSettings = SaveManager.Instance.GetSettings();
        bool deleteCorrect = 
            afterDeleteData == null && 
            Mathf.Approximately(afterDeleteSettings.musicVolume, 1.0f);
        LogUtils.Info($"9. 存档删除重置校验：{(deleteCorrect ? "通过" : "失败")}");

        LogUtils.Info("========== 存档模块主流程测试结束 ==========");
    }
}