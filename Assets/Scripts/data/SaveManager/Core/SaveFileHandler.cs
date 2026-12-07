using System.IO;
using System.Collections.Generic;
using UnityEngine;
using Infrastructure.Common;
//引入标准工具后，暂时只修改两个序列化与反序列化对齐，其他的不修改其实也没大问题，真要改以后改。
namespace Data.SaveManager {
internal class SaveFileHandler {


    private string GetSaveFilePath(string userId) {
        string saveRootDir = Path.Combine(Application.persistentDataPath, "Saves");
        if (!Directory.Exists(saveRootDir)) {
            Directory.CreateDirectory(saveRootDir);
        }
        return Path.Combine(saveRootDir, $"save_{userId}.json");
    }


    public SaveData Load(string userId) {
        string filePath = GetSaveFilePath(userId);

        // 文件不存在：直接返回默认存档
        if (!File.Exists(filePath)) {
            return new SaveData();
        }

        try {
            string jsonText = File.ReadAllText(filePath);
            // 直接容错反序列化：成功则用存档数据，失败则返回空白存档
// 内部自动输出错误日志，无需手动捕获
            var saveData = SerializeHelper.TryFromJson(jsonText, new SaveData());
            return saveData;
        } catch (System.Exception e) {
            LogUtils.Error($"加载存档失败，使用默认存档：{e.Message}");
            return new SaveData();
        }
    }
    /// <summary>
    /// 将内存存档全量写入磁盘文件，覆盖式同步写入
    /// </summary>
    public bool Save(string userId, SaveData saveData) {
        if (saveData == null) {
            LogUtils.Error("保存存档失败：传入的存档对象为null");
            return false;
        }
        string filePath = GetSaveFilePath(userId);

        try {
            // 直接序列化存档对象，格式化输出便于调试
            string jsonText = SerializeHelper.ToJsonFormatted(saveData);
            File.WriteAllText(filePath, jsonText);
            return true;
        } catch (System.Exception e) {
            LogUtils.Error($"保存存档失败：{e.Message}");
            return false;
        }

    }
    /// <summary>
    /// 检查指定账号的存档文件是否存在
    /// </summary>
    public bool Exists(string userId) {
        return File.Exists(GetSaveFilePath(userId));
    }

    /// <summary>
    /// 删除指定账号的本地存档文件
    /// </summary>
    public void Delete(string userId) {
        string filePath = GetSaveFilePath(userId);
        try {
            if (File.Exists(filePath)) {
                File.Delete(filePath);
            }
        } catch (System.Exception e) {
            LogUtils.Error($"删除存档失败：{e.Message}");
        }
    }
}

}