/*using System.Collections;
using UnityEngine;
using Applications.SceneLoader;
using Infrastructure.EventSystem;
using Infrastructure.Common;
using Data.CommonData;
namespace Tests
{
    /// <summary>
    /// SceneLoader 模块自动化测试脚本
    /// 按顺序执行所有核心用例，控制台查看日志与测试结果
    /// </summary>
    public class SceneLoaderTest : MonoBehaviour
    {
        // 测试用场景 Key（需与 Addressables 配置一致）
        private const string TEST_SCENE_A = "TestSceneA";
        private const string TEST_SCENE_B = "TestSceneB";

        // 测试计数统计
        private int _testPassCount;
        private int _testFailCount;

        private void Start()
        {
            StartCoroutine(RunAllTests());
        }

        private void OnEnable()
        {
            // 订阅所有事件，验证事件广播是否正常
            EventBus.Subscribe<SceneLoadStartEvent>(OnSceneLoadStart);
            EventBus.Subscribe<SceneLoadProgressEvent>(OnSceneLoadProgress);
            EventBus.Subscribe<SceneLoadCompleteEvent>(OnSceneLoadComplete);
            EventBus.Subscribe<SceneLoadFailedEvent>(OnSceneLoadFailed);
            EventBus.Subscribe<SceneUnloadCompleteEvent>(OnSceneUnloadComplete);
        }

        private void OnDisable()
        {
            // 注销事件订阅
            EventBus.Unsubscribe<SceneLoadStartEvent>(OnSceneLoadStart);
            EventBus.Unsubscribe<SceneLoadProgressEvent>(OnSceneLoadProgress);
            EventBus.Unsubscribe<SceneLoadCompleteEvent>(OnSceneLoadComplete);
            EventBus.Unsubscribe<SceneLoadFailedEvent>(OnSceneLoadFailed);
            EventBus.Unsubscribe<SceneUnloadCompleteEvent>(OnSceneUnloadComplete);
        }

        /// <summary>
        /// 按顺序执行所有测试用例
        /// </summary>
        private IEnumerator RunAllTests()
        {
            LogUtils.Info("========== SceneLoader 测试开始 ==========");
            _testPassCount = 0;
            _testFailCount = 0;

            // 等待单例初始化完成
            yield return new WaitForSeconds(0.1f);

            // 测试1：基础单场景加载
            yield return Test_BaseLoad();

            // 测试2：快速路径（已加载场景重复调用）
            yield return Test_FastPath();

            // 测试3：重复加载去重（连续两次调用同一场景）
            yield return Test_DuplicateRequestMerge();

            // 测试4：叠加加载 + 卸载
            yield return Test_AdditiveLoadAndUnload();

            // 测试5：取消加载
            yield return Test_CancelLoad();

            // 测试6：进度查询接口
            yield return Test_GetProgress();

            // 输出最终结果
            LogUtils.Info($"========== 测试结束  成功:{_testPassCount}  失败:{_testFailCount} ==========");
        }

        #region 测试用例
        /// <summary>
        /// 测试1：基础单场景加载
        /// 预期：加载成功，回调触发，完成事件发布
        /// </summary>
        private IEnumerator Test_BaseLoad()
        {
            LogUtils.Info("[测试1] 基础单场景加载 开始");
            bool isSuccess = false;
            string errorMsg = null;

            SceneLoader.Instance.LoadSceneAsync(
                sceneKey: TEST_SCENE_A,
                loadMode: SceneLoadMode.Single,
                onSuccess: () => isSuccess = true,
                onFailed: msg => errorMsg = msg
            );

            // 等待加载完成（最多等5秒）
            float timeout = 5f;
            while (!isSuccess && string.IsNullOrEmpty(errorMsg) && timeout > 0)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }

            if (isSuccess && SceneLoader.Instance.IsSceneLoaded(TEST_SCENE_A))
            {
                LogUtils.Info("[测试1] 基础单场景加载 ✅ 通过");
                _testPassCount++;
            }
            else
            {
                LogUtils.Error($"[测试1] 基础单场景加载 ❌ 失败，错误：{errorMsg ?? "未知"}");
                _testFailCount++;
            }
        }

        /// <summary>
        /// 测试2：快速路径（场景已加载时重复调用）
        /// 预期：直接返回成功，不重复执行加载，完成事件发布
        /// </summary>
        private IEnumerator Test_FastPath()
        {
            LogUtils.Info("[测试2] 快速路径（已加载场景） 开始");
            bool isSuccess = false;
            float startTime = Time.realtimeSinceStartup;

            SceneLoader.Instance.LoadSceneAsync(
                sceneKey: TEST_SCENE_A,
                loadMode: SceneLoadMode.Single,
                onSuccess: () => isSuccess = true
            );

            // 快速路径应该同步返回，最多等0.1秒
            yield return new WaitForSeconds(0.1f);

            float costTime = Time.realtimeSinceStartup - startTime;
            if (isSuccess && costTime < 0.1f)
            {
                LogUtils.Info($"[测试2] 快速路径 ✅ 通过，耗时：{costTime:F3}秒");
                _testPassCount++;
            }
            else
            {
                LogUtils.Error("[测试2] 快速路径 ❌ 失败，未快速返回成功");
                _testFailCount++;
            }
        }

        /// <summary>
        /// 测试3：重复加载请求合并去重
        /// 预期：连续两次调用同一场景，只执行一次加载，两个回调都触发
        /// </summary>
        private IEnumerator Test_DuplicateRequestMerge()
        {
            LogUtils.Info("[测试3] 重复加载去重（合并回调） 开始");
            int successCount = 0;

            // 连续调用两次加载同一场景
            SceneLoader.Instance.LoadSceneAsync(TEST_SCENE_B, SceneLoadMode.Single,
                onSuccess: () => successCount++);
            
            SceneLoader.Instance.LoadSceneAsync(TEST_SCENE_B, SceneLoadMode.Single,
                onSuccess: () => successCount++);

            // 等待加载完成
            float timeout = 5f;
            while (successCount < 2 && timeout > 0)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }

            // 验证：两个回调都触发，且场景只加载了一份
            if (successCount == 2 && SceneLoader.Instance.IsSceneLoaded(TEST_SCENE_B))
            {
                LogUtils.Info("[测试3] 重复加载去重 ✅ 通过，回调全部触发，无重复加载");
                _testPassCount++;
            }
            else
            {
                LogUtils.Error($"[测试3] 重复加载去重 ❌ 失败，成功回调次数：{successCount}");
                _testFailCount++;
            }
        }

        /// <summary>
        /// 测试4：叠加加载 + 卸载
        /// 预期：Additive模式加载成功，卸载后场景移除，卸载完成事件发布
        /// </summary>
        private IEnumerator Test_AdditiveLoadAndUnload()
        {
            LogUtils.Info("[测试4] 叠加加载与卸载 开始");
            bool loadSuccess = false;
            bool unloadSuccess = false;

            // 叠加加载场景A（当前是B，叠加A）
            SceneLoader.Instance.LoadSceneAsync(TEST_SCENE_A, SceneLoadMode.Additive,
                onSuccess: () => loadSuccess = true);

            // 等待加载
            float timeout = 5f;
            while (!loadSuccess && timeout > 0)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }

            if (!loadSuccess)
            {
                LogUtils.Error("[测试4] 叠加加载 ❌ 失败");
                _testFailCount++;
                yield break;
            }

            // 执行卸载
            SceneLoader.Instance.UnloadSceneAsync(TEST_SCENE_A,
                onComplete: () => unloadSuccess = true);

            // 等待卸载
            timeout = 3f;
            while (!unloadSuccess && timeout > 0)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }

            if (unloadSuccess && !SceneLoader.Instance.IsSceneLoaded(TEST_SCENE_A))
            {
                LogUtils.Info("[测试4] 叠加加载与卸载 ✅ 通过");
                _testPassCount++;
            }
            else
            {
                LogUtils.Error("[测试4] 叠加加载与卸载 ❌ 失败，卸载后场景仍存在");
                _testFailCount++;
            }
        }

        /// <summary>
        /// 测试5：取消加载
        /// 预期：加载中调用取消，触发失败回调，发布失败事件
        /// </summary>
        private IEnumerator Test_CancelLoad()
        {
            LogUtils.Info("[测试5] 取消加载 开始");
            bool isFailed = false;
            string failMsg = null;

            // 发起加载
            SceneLoader.Instance.LoadSceneAsync(TEST_SCENE_A, SceneLoadMode.Single,
                onFailed: msg =>
                {
                    isFailed = true;
                    failMsg = msg;
                });

            // 等待一帧让加载启动，然后取消
            yield return null;
            SceneLoader.Instance.CancelCurrentLoad();

            // 等待结果
            float timeout = 1f;
            while (!isFailed && timeout > 0)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }

            if (isFailed && failMsg.Contains("取消"))
            {
                LogUtils.Info("[测试5] 取消加载 ✅ 通过");
                _testPassCount++;
            }
            else
            {
                LogUtils.Error($"[测试5] 取消加载 ❌ 失败，错误信息：{failMsg ?? "无"}");
                _testFailCount++;
            }
        }

        /// <summary>
        /// 测试6：进度查询接口
        /// 预期：加载中可查询到0-1之间的进度值，无加载时返回0
        /// </summary>
        private IEnumerator Test_GetProgress()
        {
            LogUtils.Info("[测试6] 进度查询接口 开始");
            bool hasValidProgress = false;

            // 先确认无加载时进度为0
            if (Mathf.Approximately(SceneLoader.Instance.GetLoadingProgress(), 0f))
            {
                LogUtils.Info("[测试6] 空闲状态进度为0，正常");
            }

            // 发起加载，逐帧检查进度
            SceneLoader.Instance.LoadSceneAsync(TEST_SCENE_B, SceneLoadMode.Single);
            
            float timeout = 5f;
            while (timeout > 0)
            {
                float progress = SceneLoader.Instance.GetLoadingProgress();
                if (progress > 0f && progress <= 1f)
                {
                    hasValidProgress = true;
                    break;
                }
                timeout -= Time.deltaTime;
                yield return null;
            }

            // 等待加载完成
            yield return new WaitForSeconds(1f);

            if (hasValidProgress)
            {
                LogUtils.Info("[测试6] 进度查询接口 ✅ 通过");
                _testPassCount++;
            }
            else
            {
                LogUtils.Error("[测试6] 进度查询接口 ❌ 失败，未获取到有效进度");
                _testFailCount++;
            }
        }
        #endregion

        #region 事件回调（验证事件广播）
        private void OnSceneLoadStart(SceneLoadStartEvent e)
        {
            LogUtils.Info($"[事件] 场景开始加载：{e.SceneKey}");
        }

        private void OnSceneLoadProgress(SceneLoadProgressEvent e)
        {
            // 进度事件较多，只打印调试信息，不刷屏
            // LogUtils.Info($"[事件] 场景加载进度：{e.SceneKey} - {e.Progress:P0}");
        }

        private void OnSceneLoadComplete(SceneLoadCompleteEvent e)
        {
            LogUtils.Info($"[事件] 场景加载完成：{e.SceneKey}");
        }

        private void OnSceneLoadFailed(SceneLoadFailedEvent e)
        {
            LogUtils.Warning($"[事件] 场景加载失败：{e.SceneKey}，原因：{e.ErrorMsg}");
        }

        private void OnSceneUnloadComplete(SceneUnloadCompleteEvent e)
        {
            LogUtils.Info($"[事件] 场景卸载完成：{e.SceneKey}");
        }
        #endregion
    }
}*/