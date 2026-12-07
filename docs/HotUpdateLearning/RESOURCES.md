# HybridCLR + Addressables 热更新 Resources

## Knowledge

- [Microsoft C# 泛型类型](https://learn.microsoft.com/zh-cn/dotnet/csharp/fundamentals/types/generics)
  用简单例子解释泛型类型、类型参数和类型安全，作为理解 `List<T>` 与 `Func<T>` 的前置材料。
- [HybridCLR 官方文档](https://hybridclr.doc.code-philosophy.com/)
  解释 HybridCLR 的工作模式、热更新程序集、AOT 泛型元数据和 Unity 集成。用于核对运行时限制与构建步骤。
- [HybridCLR Unity GitHub 仓库](https://github.com/focus-creative-games/hybridclr_unity)
  提供 Unity 包、编辑器命令和版本实现。用于核对项目实际引用版本对应的 API。
- [Unity Addressables 1.22 手册](https://docs.unity3d.com/Packages/com.unity.addressables@1.22/manual/index.html)
  解释 catalog、group、bundle、异步加载和依赖下载。用于核对资源定位、缓存和句柄生命周期。
- [Unity Addressables Content Update Workflow](https://docs.unity3d.com/Packages/com.unity.addressables@1.22/manual/ContentUpdateWorkflow.html)
  解释内容更新构建、内容状态文件和远程资源发布。用于设计增量资源发布流程。
- [Unity Addressables Remote Content Distribution](https://docs.unity3d.com/Packages/com.unity.addressables@1.22/manual/RemoteContentDistribution.html)
  解释远程 catalog、远程 bundle 和运行时更新。用于核对 CDN、LoadPath 与构建产物之间的关系。

## Project evidence

- `ProjectSettings/HybridCLRSettings.asset`
  当前只声明 `Hotfix` 为热更新程序集，并配置了 HybridCLR 生成目录。
- `Assets/Scripts/Infrastructure/HotUpdate/Runtime/HotUpdateManager.cs`
  当前运行时编排器，串联 catalog 检查、下载、DLL 加载和入口调用。
- `Assets/Scripts/Infrastructure/HotUpdate/Runtime/Core/AddressablesUpdater.cs`
  当前 Addressables 更新和 DLL 字节读取实现。
- `Assets/Scripts/Infrastructure/HotUpdate/Runtime/Core/HybridCLRLoader.cs`
  当前 AOT 元数据加载、程序集加载和反射入口调用实现。
- `Assets/Scripts/Infrastructure/HotUpdate/Editor/HotUpdateBuildTool.cs`
  当前 DLL 编译与复制脚本；Addressables 构建和归档部分仍被注释。
