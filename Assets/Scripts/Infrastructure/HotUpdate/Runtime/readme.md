# HotUpdateManager
一、StartUpdate 方法
问题点	详情
cdnRootUrl 参数未被使用	方法签名接收了 cdnRootUrl，但内部既没有传给 AddressablesUpdater，也没有用于设置 Addressables 的远程加载路径，导致 CDN 配置完全无效，更新永远走默认地址。

重复调用无反馈给调用方	如果 IsUpdating 为 true，直接 return，既不调 onError 也不调 onSuccess，调用方界面可能永远卡在等待状态。

参数 localVersion 仅保存未使用	localVersion 被存入 _currentVersion，但版本检查流程（CheckForUpdateAsync）没有利用这个值做比对或传给服务器，最终 CompletedEvent 显示的始终是本地旧版本，即使实际下载了新资源也不会更新版本号。

二、RunUpdateAsync 主流程
    无超时控制，健壮性优化，改造成本高，后续修复
    
三、事件与状态管理
问题点	详情
# HotUpdateCompletedEvent 版本号始终为旧本地版本
现状验证：_currentVersion 仅在 StartUpdate 入口处被赋值为传入的 localVersion（本地基准版本）。整个热更流程中，Addressables 更新 catalog 后，没有任何逻辑读取新版本号并更新 _currentVersion，因此完成事件里的 NewVersion 永远是启动时传入的旧版本。
深层原因：Addressables 的版本判定基于 catalog 内容哈希，和业务层的三段式版本号是两套独立体系，运行时没有原生 API 可以直接拿到业务语义的版本号；要打通需要额外做版本映射（比如把版本号写入 catalog 备注、或配套 version.json）。


失败事件中未附带当前进度和阶段	HotUpdateFailedEvent 缺少 HotUpdateState 信息，调用方难以知道在哪个步骤失败，只能依靠日志。
# 需自身却要正确使用
状态机跳转缺少保护	_currentState 可从 Failed 直接被 ClearAllHotfixCache 重置为 Idle，没有禁止某些不合理的转换。如果外部错误地在 Failed 后立刻再次调用 StartUpdate，状态会从 Failed 跳到 Checking，虽然可以工作，但可能遗漏清理工作。


四、ClearAllHotfixCache 方法
问题点	详情
# 机制限制无法突破，且正常调用链路下不会触发该问题。
清缓存后未释放已加载的资源/程序集	仅清理 Addressables 缓存，但可能已经加载到内存中的 DLL 程序集和资源不会卸载，回退并不彻底。

# 正常流程不会触发
状态重置过于简单	清缓存后直接设 _currentVersion = string.Empty，但若游戏正在运行中且已使用热更代码，可能导致后续逻辑访问版本号为空而出现异常。
五、其他隐性问题
问题点	详情
# 理论边界风险，正常调用链路完全不会触发
单例初始化线程安全	Singleton<HotUpdateManager> 的实现未知，如果第一次访问 Instance 时发生在非主线程，构造函数中的 LogUtils 或 EventBus 可能要求主线程，会导致异常。
# 正常流程下全程主线程，不存在多线程触发问题
EventBus.Publish 未做线程调度	热更流程在异步任务中执行，进度事件可能在非主线程触发，订阅者若直接操作 UI，将导致崩溃。
# 属于体验优化项，Demo 阶段优先级极低
重试过程中没有更新进度或状态	下载重试时 UI 只看到进度反复，但没有“正在重试”的提示，用户可能以为卡死。
onProgress 最后被调两次 1.0	RunUpdateAsync 结尾调了 onProgress?.Invoke(1.0f)，而 ExecuteUpdateAsync 内部也保证调过一次 1.0（甚至两次，之前已分析），可能造成 UI 闪烁或逻辑重复。
总结：需要立即修复的关键问题
cdnRootUrl 未使用，导致热更资源无法从正确 CDN 下载。

AddressablesUpdater 缺少 LoadDllBytesAsync 方法。

版本号从未更新，CompletedEvent 传递错误版本。

异常信息硬编码为“版本检查异常”，掩盖真正错误。

清缓存方法不可靠且未等待。



# 注意，测试阶段里，检查更新以及更新的逻辑在没有远端的情况下尝试了多种方法没办法进行测试，等需求来的时候再进行测试与更改。
