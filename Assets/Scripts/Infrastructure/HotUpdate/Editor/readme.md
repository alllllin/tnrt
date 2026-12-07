# HotUpdateBuildTool
一、BuildHotfixPackageMenu 入口
接入 CI 自动化构建 可能有问题，但是我又不会接入

二、ExecuteFullBuildPipeline 主流程
问题点	详情
 注意环境配置
 注意输出路径：现状：HybridCLR 当前所有主流稳定版本，默认输出路径都是HybridCLRData/HotUpdateDlls/{平台名}，硬编码和官方默认路径完全一致，正常使用不会出错。
 仅清空.dll，残留 pdb、meta 等文件，不太重要没有很大影响。



三、错误处理与健壮性
问题点	详情
File.Copy 没有异常捕获	拷贝文件时若目标文件只读或被占用，会直接抛异常中断流程，但中间已生成的文件和状态未回滚。
Directory.Delete(versionOutputDir, true) 删除失败未处理	如果目录被占用或权限不足，会抛异常，导致流程终止。
GetCurrentVersion 读取空文件可能返回空字符串	若文件存在但内容为空，Trim() 返回空串，后续 IncrementVersion 会因格式错误抛异常。

未考虑 AOT 补充元数据 DLL 的生成	HybridCLR 的 BuildHelper.BuildHotUpdateDlls 可能只生成热更 DLL，AOT 补充元数据需要额外调用 HybridCLR.Editor.AOT.AOTMetadataGenerator 或类似 API。当前脚本未生成它们，导致 aotMetadataBytes 可能永远为空。
Demo 阶段如果热更逻辑简单、不涉及复杂泛型，暂时不需要补充；如果后续热更代码出现泛型相关的运行时错误，再补充「生成元数据 → 拷贝到资源目录」的步骤即可。

六、CI 与自动化友好性
问题点	详情
菜单入口强制 UI 交互	EditorUtility.DisplayDialog 在批处理模式会卡住。需提供无 UI 的静态方法供 CI 调用。
使用相对路径	所有路径均为相对工程根目录，需确保执行目录正确，否则会找不到文件。建议使用 Application.dataPath 拼接绝对路径。
AssetDatabase.Refresh 后未确认资源导入完成	CI 环境可能需额外调用 AssetDatabase.SaveAssets() 或等待导入完成。
总结必须修复的问题
AOT 补充元数据未生成 → HybridCLR 加载热更代码可能失败。

AddressableAssetSettings.BuildPlayerContent 签名可能错误 → 编译问题。

构建输出目录（ServerData）硬编码 → 与 Addressables 配置不匹配时打包失败。

未生成远程版本清单文件 → 客户端无法检测更新。

异常处理不充分 → 构建失败后残留脏数据。

自动化构建不支持 → 需提供非 UI 入口