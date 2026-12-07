# Mission: HybridCLR + Addressables 热更新

## Why
理解当前 Tnaruto 项目的 HybridCLR 与 Addressables 热更新链路，能够判断一次更新为什么成功或失败，并能设计、实现和优化可发布的代码与资源热更新方案。

## Success looks like
- 能从启动入口追踪到 catalog 检查、资源下载、DLL 加载和热更入口执行。
- 能区分 AOT 程序集、Hotfix 程序集、AOT 元数据和 Addressables 资源包的职责。
- 能为一个新玩法设计程序集边界、稳定接口、资源分组、版本和回滚策略。
- 能发现当前项目中阻塞正式热更的配置、构建和运行时问题。

## Constraints
- 教学必须以当前 Unity 2022.3 项目源码和配置为依据。
- 优先学习能直接用于本项目的设计、排障和验证方法。
- 先理解和验证，再进行代码级优化。

## Out of scope
- 暂不深入 Unity 原生平台补丁、商店整包更新和服务器部署运维。
- 暂不把网络战斗同步设计混入热更基础课程。
