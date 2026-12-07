using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace Data.SaveManager
{
    internal class SaveData
    {
        // ==============================================
        // 扩展点预留：版本化数据迁移机制
        // 未来存档结构发生不兼容变更时，新增独立 SaveMigrationProcessor 处理器
        // 基于该版本号执行增量迁移链，此处仅保留版本标识，不包含任何迁移逻辑
        // 版本号规则：整数递增，每次不兼容结构变更 +1
        // ==============================================
        [JsonProperty] 
        private int _saveVersion;
        [JsonProperty]
        private GameSettings _settings;
        //unity下可用，真机可能有问题？但是我又不打包仅演示demo
        [JsonProperty]
        private readonly Dictionary<string, string> _businessData = new Dictionary<string, string>();

        public int SaveVersion => _saveVersion;
        public GameSettings Settings
        {
            get => _settings;
            set => _settings = value;
        }

        public SaveData()
        {
            _saveVersion = 1;
            _settings = GameSettings.Default;
        }

        public string GetBusinessData(string key, string defaultValue = null)
        {
            return _businessData.TryGetValue(key, out var value) ? value : defaultValue;
        }

        public void SetBusinessData(string key, string value)
        {
            _businessData[key] = value;
        }

        public void RemoveBusinessData(string key)
        {
            if (_businessData.ContainsKey(key))
            {
                _businessData.Remove(key);
            }
        }

        public void ClearAllBusinessData()
        {
            _businessData.Clear();
        }
        /// <summary>
        /// 获取全量业务数据的内存快照
        /// </summary>
        /// <returns>独立的字典副本，用于全量存盘序列化</returns>
        /// <remarks>
        /// 设计说明：返回副本而非原引用，保证写盘过程中内存数据被修改时，不会写入半更新脏数据
        /// 扩展点预留：未来数据量膨胀后，可替换为双缓冲方案或 ImmutableDictionary 优化拷贝性能
        /// </remarks>
        public Dictionary<string, string> GetAllBusinessData()
        {
            return new Dictionary<string, string>(_businessData);
        }

        /// <summary>
        /// 设置存档版本号（仅内部加载/迁移时调用）
        /// </summary>
        internal void SetVersion(int version)
        {
            _saveVersion = version;
        }
    }
}