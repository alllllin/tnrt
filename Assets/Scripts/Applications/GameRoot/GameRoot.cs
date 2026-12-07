using UnityEngine;
using Infrastructure.Network;
using Applications.Procedure;
using Data.CommonData;
using Applications.Auth;
using Applications.PlayerAsset;
using Applications.MatchModule;

using System.Net;
namespace Applications.GameRoot
{
    /// <summary>
    /// 游戏全局Mono入口，引擎生命周期唯一锚点
    /// 仅负责接收Unity生命周期事件并向下转发，不实现具体业务逻辑
    /// 手动挂载到入口场景的根物体上，全局唯一
    /// </summary>
    public class GameRoot : MonoBehaviour
    {
        // 清理守卫：防止重复执行销毁逻辑
        private bool _isCleaned;
        private void Awake()
        {
            // 标记跨场景常驻，切主菜单场景不销毁
            DontDestroyOnLoad(gameObject);
            
            // 第一步：应用全局引擎环境配置
            GameAppSettings.Apply();
        }


        private void Start()
        {
            // 初始化流程状态管理器，启动首个启动态
            // 底层初始化调用由 ProcedureLaunch 状态内部负责
            ProcedureManager.Instance.Init();
            ProcedureManager.Instance.StartProcedure(ProcedureType.Launch);
        }


        private void Update()
        {
            // ⚠️ 契约要求：必须主线程每帧调用，驱动网络消息收发队列
            NetworkManager.Instance.Update();
        }
        /// <summary>
        /// 统一退出清理入口
        /// 严格按初始化逆序执行销毁，上层先销毁，底层后销毁
        /// </summary>
        private void ExecuteCleanup()
        {
            if (_isCleaned) return;
            _isCleaned = true;

            // 1. 上层流程框架销毁
            ProcedureManager.Instance.Dispose();
            AuthController.Instance.Destroy();
            PlayerAssetController.Instance.Destroy();
            MatchManager.Instance.Dispose();
            // 2. 底层网络层销毁
            NetworkManager.Instance.Destroy();
            
        }
        private void OnApplicationPause(bool isPaused)
        {
            // TODO: 真机上线前补充：前后台切换时的网络暂停、存档落盘逻辑
            // Demo阶段不实现
        }


        private void OnApplicationQuit()
        {
            // 退出清理：销毁网络层
            // ⚠️ Demo策略：编辑器退出不自动落盘存档，避免污染默认存档
            ExecuteCleanup();
        }


        private void OnDestroy()
        {
            // 编辑器停止/场景销毁时的兜底清理
            ExecuteCleanup();
        }
    }
}
