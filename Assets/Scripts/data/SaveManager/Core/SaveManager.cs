using Infrastructure.Common;

namespace Data.SaveManager
{
    public sealed class SaveManager : Singleton<SaveManager>
    {
        //受 new() 泛型约束限制，构造函数必须是 public，有什么影响吗？
        public SaveManager()
        {
        }

        private SaveFileHandler _fileHandler;
        private SaveData _currentSaveData;
        private bool _isInitialized;
        private string _currentUserId;

        /// <summary>
        /// 初始化存档模块，加载指定账号的存档数据
        /// 必须在所有读写操作前调用，重复调用无效
        /// </summary>
        public void Initialize(string userId)
        {
            if (_isInitialized)
            {
                LogUtils.Warning("存档模块已初始化，请勿重复调用");
                return;
            }
            string safeUserId = string.IsNullOrEmpty(userId) ? "default" : userId;
            
            _fileHandler = new SaveFileHandler();
            _currentSaveData = _fileHandler.Load(safeUserId);
            _currentUserId = safeUserId;
            _isInitialized = true;

            LogUtils.Info($"存档模块初始化完成，账号：{safeUserId}");
        }
        /// <summary>
        /// 全量同步存盘：将当前内存存档完整写入磁盘
        /// </summary>
        public bool SaveAll()
        {
            if (!_isInitialized)
            {
                LogUtils.Warning("存档模块未初始化，无法保存");
                return false;
            }
           return  _fileHandler.Save(_currentUserId, _currentSaveData);
        }   

        /// <summary>
        /// 删除当前账号的本地存档，内存重置为默认值
        /// </summary>
        public void DeleteSave()
        {
            if (!_isInitialized)
            {
                LogUtils.Warning("存档模块未初始化，无法删除");
                return;
            }

            _fileHandler.Delete(_currentUserId);
            _currentSaveData = new SaveData();
            LogUtils.Info($"存档已删除，账号：{_currentUserId}");
        }

        /// <summary>
        /// 切换到指定账号，加载对应存档
        /// 切换前不会自动存盘，需上层主动调用SaveAll
        /// </summary>
        public void SwitchUser(string userId)
        {
            if (!_isInitialized)
            {
                LogUtils.Warning("存档模块未初始化，无法切换账号");
                return;
            }
            string safeUserId = string.IsNullOrEmpty(userId) ? "default" : userId;
            if (_currentUserId == safeUserId)
            {
                LogUtils.Warning("目标账号与当前账号一致，无需切换");
                return;
            }
            _currentSaveData = _fileHandler.Load(userId);
            _currentUserId = safeUserId;
            LogUtils.Info($"切换存档账号：{safeUserId}");
        }
        /// <summary>
        /// 获取当前全局设置
        /// </summary>
        public GameSettings GetSettings()
        {
            if (!_isInitialized)
            {
                LogUtils.Warning("存档模块未初始化，返回默认设置");
                return GameSettings.Default;
            }

            return _currentSaveData.Settings;
        }

        /// <summary>
        /// 更新全局设置，更新后立即存盘
        /// </summary>
        public void UpdateSettings(GameSettings newSettings)
        {
            if (!_isInitialized)
            {
                LogUtils.Warning("存档模块未初始化，无法更新设置");
                return;
            }

            _currentSaveData.Settings = newSettings;
            bool success = SaveAll();
            if (!success)
            {
                LogUtils.Error("设置更新后存盘失败，内存设置已生效，持久化未成功");
            }
        }
        /// <summary>
        /// 按key读取业务数据（纯字符串，上层自行序列化）
        /// </summary>
        public string GetBusinessData(string key)
        {
            if (!_isInitialized)
            {
                LogUtils.Warning("存档模块未初始化，无法读取业务数据");
                return null;
            }
            if (string.IsNullOrEmpty(key))
            {
                LogUtils.Warning("读取失败：业务数据key不能为空");
                return null;
            }
            return _currentSaveData.GetBusinessData(key);
        }

        // <summary>
        /// 按key写入业务数据（仅修改内存，需主动调用SaveAll持久化）
/// </summary>
        public void SetBusinessData(string key, string value)
        {
            if (!_isInitialized)
            {
                LogUtils.Warning("存档模块未初始化，无法写入业务数据");
                return;
            }

            if (string.IsNullOrEmpty(key))
            {
                LogUtils.Warning("写入失败：业务数据key不能为空");
                return;
            }

            _currentSaveData.SetBusinessData(key, value);
        }
        //设置不存盘移除存盘，
        /// <summary>
        /// 删除指定key的业务数据（仅修改内存，需主动调用SaveAll持久化）
        /// </summary>
        public void RemoveBusinessData(string key)
        {
            if (!_isInitialized)
            {   
                LogUtils.Warning("存档模块未初始化，无法删除业务数据");
                return;
            }
            if (string.IsNullOrEmpty(key))
            {
                LogUtils.Warning("删除失败：业务数据key不能为空");
                return;
            }
            _currentSaveData.RemoveBusinessData(key);
            //统一不存盘，真有问题就改这里。
             //SaveAll();
        }
    }
}