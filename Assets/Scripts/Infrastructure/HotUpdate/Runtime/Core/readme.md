#  AddressablesUpdater.cs
---

### 整体结构

- `internal class` 合理，内嵌 `CheckResult` 结构体。
- 方法返回 `Task` 或 `Task<(Code, ErrorMsg)>`，符合异步设计。
- 进度回调使用 `Action<float>`，可以接受，但需注意线程问题（见后文）。

---

### 1. `CheckForUpdateAsync()` 潜在问题

| 问题 | 详情 |
|------|------|
| **检查失败时未释放 handle** | 当 `checkHandle.Status != Succeeded` 时直接返回，没有调用 `Addressables.Release(checkHandle)`，会导致资源泄漏。 |
| **获取大小失败时同样未释放 sizeHandle** | `GetDownloadSizeAsync` 返回的 `sizeHandle` 在失败分支也没有释放。 |
| **检查失败返回“无更新”误导调用方** | 检查失败（如网络错误）会返回 `HasUpdate = false, TotalSizeBytes = 0`，上游无法区分“真的没更新”和“检查出错”。这可能让启动流程直接跳过更新，而实际上应该报错或重试。 |
| **重复释放风险低，但需确认** | 成功路径正确释放了两个 handle；但如果后续修改代码，需要注意不要重复释放。 |

---

### 2. `ExecuteUpdateAsync()` 潜在问题

. 未应用超时常量
问题存在，属于功能未完全落地，和之前结论一致
验证：DownloadTimeoutSeconds 仅做了常量定义，没有对应的 CancellationToken 超时包装逻辑，当前下载没有超时机制，网络挂起会一直等待。
现阶段建议：不需要修改。Addressables 原生没有内置超时，实现起来需要额外封装一层取消逻辑，复杂度不低；Demo 阶段优先保证主流程闭环，超时属于上线前的健壮性优化，现在做收益极低。

---

### 3. `ClearAllCache()` 潜在问题

| 问题 | 详情 |
|------|------|
| **`ClearDependencyCacheAsync(string.Empty, true)` 可能无效** | Addressables 的 `ClearDependencyCacheAsync` 第一个参数是 `object key`。传入 `string.Empty` 大概率不会清除所有缓存，甚至可能报错。正确的全清操作应使用 `Caching.ClearCache()` 或 `Addressables.CleanBundleCache()`。 |
| **直接赋值 `InternalIdTransformFunc = null` 会破坏自定义 Transform** | 如果项目中有人设置了 `InternalIdTransformFunc`（例如做 CDN 替换），此操作会意外重置，导致后续资源加载失败。即便当前没有，这也是隐藏风险。 |
| **未等待异步清理完成** | `ClearDependencyCacheAsync` 是异步的，此处 fire-and-forget，调用后立刻返回，缓存可能还没清完。如果后续立即加载资源，可能仍使用旧缓存。 |

---

### 4. `ConvertExceptionToResultCode()` 潜在问题

| 问题 | 详情 |
|------|------|
| **依赖字符串匹配，脆弱且不可靠** | 不同平台、不同 Unity 版本的异常消息关键字可能不同。`hash`/`crc`/`integrity` 未必出现，可能误判为 `UnknownError`。建议优先使用异常类型（如 `UnityWebRequestException`）或 Addressables 提供的 `OperationException` 具体类型判断。 |
| **`not enough` 可能误匹配** | 如果异常消息包含 “not enough” 但不是磁盘空间问题，会误报。 |

---

### 5. 其它综合问题

- **所有异步方法都没有考虑 CancellationToken**，外部无法主动取消，可能导致应用退出时仍在等待，造成挂起。
- **没有处理线程切换**：虽然 `await handle.Task` 会在主线程恢复（假设由主线程启动），但在某些边缘情况（如一开始不在主线程）可能出错。建议在方法开头添加 `await UniTask.SwitchToMainThread()`（如果使用 UniTask）或确保入口在主线程。
# 就确保入口在主线程，第一个问题暂时等待有需求再改。

---


# hybridclrloader

一、LoadHotfixCode 方法
问题点	详情

元数据加载失败的错误码固定为 VerifyFailed	LoadMetadataErrorCode 有不同含义（如 NotHomologousAssembly 等），直接套用 VerifyFailed 可能掩盖真实原因。建议映射更精确的错误码或在 error 中保留原始码。
没有检查 RuntimeApi 初始化状态	HybridCLR 要求在调用 LoadMetadataForAOTAssembly 前已正确初始化，此处未做任何断言或初始化检查。
多个元数据文件处理	参数 aotMetadataBytes 是单个字节数组，如果项目需要多个补充元数据文件（如按模块拆分），该方法无法支持。
二、InvokeEntryMethod 方法
问题点	详情
# 已修
没有对入口方法签名做验证	只查找无参静态方法，若方法有参数会引发 TargetParameterCountException，被外层捕获且错误码为 UnknownError。建议事先验证参数个数。
# 已修
异常捕获范围过大	所有异常都返回 UnknownError，如果反射调用时内部抛出业务异常，会掩盖真实错误。建议区分 TargetInvocationException 并提取其 InnerException 信息。

方法未验证 hotfixAssembly 有效性	如果传入 null 程序集，GetType 将抛出 ArgumentNullException，同样被转化为 UnknownError，调用方难以发现错误来源。
三、整体设计问题
问题点	说明
两个方法强依赖执行顺序，但无强制约束	InvokeEntryMethod 需要上一个方法产出的 Assembly，目前却分别独立暴露，容易误用。
HotUpdateResultCode.VerifyFailed 被滥用	元数据加载、DLL 字节为空、程序集加载失败、找不到入口类/方法等，全部报 VerifyFailed，而实际有些可能是配置错误或版本不匹配。
缺乏程序集缓存机制	如果加载后希望后续其他模块也能使用该 Assembly，目前没有提供缓存或获取接口。
未适配 HybridCLR 的 RuntimeApi 版本差异	不同 HybridCLR 版本 LoadMetadataForAOTAssembly 签名可能不同（如是否需要 byte[] 等），需确认与项目实际引用版本一致。
