# LittleOrganizer 迁移：可选 ProjectDefault

本指南只描述框架结构迁移，不包含 LittleOrganizer 的 GDD、UI、图片、音频、配置或业务代码。

## 目标版本

- 远程分支：`origin/codex/project-default-optional-package`
- 最低架构与安装器提交：`678e202`
- 建议使用本次交付报告列出的最终提交 SHA，因为它还包含 ADR 和操作文档。

## 迁移步骤

1. 在 LittleOrganizer 中先提交或备份当前改动，尤其是自定义启动扩展、配置和音频目录。

```powershell
git status --short
git fetch origin codex/project-default-optional-package
```

如果 LittleOrganizer 使用另一个远程名保存框架仓库，把上面的 `origin` 替换为该远程名。将交付分支合并到游戏自己的迁移分支，不要直接改正式主分支：

```powershell
git switch -c codex/adopt-optional-project-default
git merge --no-ff origin/codex/project-default-optional-package
```

2. 选择正式游戏依赖。只使用 Godot 原生运行时无需安装 ProjectDefault；使用 FairyGUI 时安装通用适配器：

```powershell
dotnet run --project src\GameFrameworkManager.Cli\GameFrameworkManager.Cli.csproj -- . install-addon runtime_fairygui
```

只有需要保留框架 Loading -> Home -> Guide 演示时才安装：

```powershell
dotnet run --project src\GameFrameworkManager.Cli\GameFrameworkManager.Cli.csproj -- . install-addon project_default
```

3. 正式游戏确认 `project.godot` 使用：

```ini
[game_framework]
project_default_enabled=false
```

若刚安装了演示包，安装器会暂时写为 `true`。演示结束后执行：

```powershell
dotnet run --project src\GameFrameworkManager.Cli\GameFrameworkManager.Cli.csproj -- . uninstall-addon project_default
```

4. 处理旧内置结构。合并提交会由 Git 移走框架原有的 `src/GameFramework.ProjectDefault`、`assets/audio/default_ui_ready.tres`、`scenes/default` 和 FrameworkLoading/Home/Guide 文件，不需要手工删除。若这些旧路径仍有 LittleOrganizer 自己的未跟踪文件或合并冲突，先把它们移动到游戏拥有且不会被框架安装器管理的目录，再完成合并；不要用安装器 Lock 声称拥有这些旧文件。

5. 注册游戏启动扩展。建议放在类似 `src/LittleOrganizer/Runtime/LittleOrganizerStartupExtension.cs` 的游戏源码目录，实现 `IFrameworkStartupExtension`，并遵循游戏模块的 Optional/自有类别约定。不要使用 `FrameworkPackageCategory.ProjectDefault`，也不要放进 `addons/game_framework_project_default`。

6. 处理 `default_ui_ready.tres` 路径差异。新示例包的规范安装路径是：

```text
addons/game_framework_project_default/assets/audio/default_ui_ready.tres
```

已经移动到 `assets/default-project/audio/default_ui_ready.tres` 或仍在 `assets/audio/default_ui_ready.tres` 的下游自定义文件不属于新包，不会被卸载器删除。保留该文件并让 LittleOrganizer 自己的音频目录/资源清单引用它；若希望采用示例版本，应先比较内容，再显式复制到游戏拥有的目标，不能用覆盖式安装替代人工取舍。

7. 验证编译和包边界：

```powershell
dotnet build src\GameFramework.Runtime.Core\GameFramework.Runtime.Core.csproj
dotnet build src\GameFramework.Runtime.Godot\GameFramework.Runtime.Godot.csproj
dotnet build GameFramework-at-Godot.csproj
dotnet build GameFramework-at-Godot.csproj -c ExportRelease
dotnet run --project tests\GameFrameworkManager.Tests\GameFrameworkManager.Tests.csproj
```

确认正式构建没有设置 `GF_INCLUDE_PROJECT_DEFAULT=true`，并检查：

```powershell
Test-Path addons\game_framework_project_default
rg -n "GameFramework\.ProjectDefault|FrameworkLoading|FrameworkHome|FrameworkGuide|default_ui_ready" src addons scenes assets project.godot
```

未安装示例包时，第一个命令应为 `False`，第二个命令不应在正式运行目录发现示例引用。生成 Release PCK 后，使用 Godot PCK 工具或发布流水线的资源清单检查确认不包含：

```text
assets/default-project/**
FrameworkLoading
FrameworkHome
FrameworkGuide
default_ui_ready.tres
```

8. 在 Godot 4.7 .NET 编辑器中打开项目，等待首次导入并执行 C# Build。若使用 FairyGUI，通过 GameFramework Manager 或 Project Settings > Plugins 启用并验证 `addons/fairygui/plugin.cfg`，最后运行 LittleOrganizer 自己的启动场景。
