# ADR-0017: ProjectDefault 可选包与运行时适配器边界

- 状态：Accepted
- 日期：2026-09-02
- 最低实现提交：`678e202`

## 背景

旧结构把 `GameFramework.ProjectDefault`、Godot 原生适配器、FairyGUI 通用实现、Loading/Home/Guide 示例流程及其资源一并纳入主 Godot C# 项目。正式游戏即使不使用示例，也会编译示例类型并可能导出示例资源；删除目录又容易遗留项目设置或误删用户改动。

## 决策

框架采用三层职责：

1. `GameFramework.Runtime.Core` 只提供纯 C# 合同、服务生命周期及 Core-only 启动能力。
2. `GameFramework.Runtime.Godot` 和 `GameFramework.Runtime.FairyGui` 提供可复用引擎/中间件适配器，不引用任何 ProjectDefault 流程、配置键或资源路径。
3. `project_default` 包仅拥有 DefaultFlow、Loading/Home/Guide、示例配置、本地化、音频和绑定。

仓库中的可分发载荷集中在 `packages/<package-id>/payload`。`packages/.gdignore` 阻止 Godot 扫描包源，MSBuild 默认排除 `packages/**`，正式导出预设再排除包源和已安装的 `addons/game_framework_project_default/**`。默认不安装是主要隔离手段，编译和导出过滤只是第二道防线。

`game_framework/project_default_enabled` 在设置缺失时按 `false` 处理。安装器安装 `project_default` 后写为 `true`；卸载时写为 `false`。因此旧项目可显式保留开启状态，新项目不会因设置缺失意外启动示例。

安装器使用 manifest 依赖图和 Lock 文件中的逐文件 SHA-256 记录所有权。卸载只移除内容未变化的已拥有文件；用户修改过的拥有文件和目标目录中的用户文件会转移至 `.godot/gfg_preserved/<package-id>`，不会被删除，也不会继续参与 Godot 扫描或 C# 编译。共享依赖不会随 `project_default` 一并卸载。

## 后果

- 正式游戏可以只携带 Core/Godot 运行时，或按需安装 FairyGUI 运行时。
- ProjectDefault 不再是开包默认内容；需要演示流程时必须显式安装。
- 包源可在同一仓库维护，但不会进入主程序集或默认资源扫描。
- CLI 无法调用 Godot `EditorInterface` 启用插件；FairyGUI 插件启用应由编辑器内 Manager 完成。
- 下游已经修改或移动的示例资源必须先保留为游戏资产，再执行卸载/升级；安装器不会猜测游戏希望采用哪个自定义路径。

## 被否决方案

- 仅使用导出过滤：仍会让示例源码参与编辑器和正式程序集编译，无法满足未安装即不存在的边界。
- 依赖手工删除：不能可靠处理项目设置、共享依赖、用户改动和重复执行。
- 新建平行包管理器：会与现有 manifest、Lock、Manager 的状态来源产生冲突。
