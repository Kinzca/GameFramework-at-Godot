# Project Default 可选示例包

`project_default` 用于验证框架默认 Loading -> Home -> Guide 流程，不是正式游戏的必需运行时。包源位于 `packages/project_default/payload`，安装目标为 `addons/game_framework_project_default`。

## 安装

推荐在 Godot 编辑器的 GameFramework Manager 中安装 `Project Default`，以便同时启用 FairyGUI 插件。命令行等价操作为：

```powershell
dotnet run --project src\GameFrameworkManager.Cli\GameFrameworkManager.Cli.csproj -- . install-addon project_default
```

安装器按依赖顺序处理：

```text
runtime_godot
fairygui
runtime_fairygui
project_default
```

安装完成后应满足：

- `addons/game_framework_project_default/src/GameFramework.ProjectDefault` 存在；
- Loading、Home、Guide 字节资源和示例场景存在；
- `game_framework/project_default_enabled=true`；
- `framework.addons.lock.json` 记录依赖、拥有文件及 SHA-256；
- 重复安装不会改变稳定 Lock 内容。

CLI 不能通过 Godot 编辑器 API 启用 `addons/fairygui/plugin.cfg`。使用 CLI 后，在编辑器中打开 Manager 执行安装/验证，或在 Project Settings > Plugins 明确启用 FairyGUI。

## 运行

完成 C# Build 后运行示例入口。启动扩展会注册 DefaultFlow，并使用包内配置、音频和 FairyGUI 资源完成 Loading -> Home -> Guide。设置为 `false`、源码缺失或依赖缺失时，`GameFrameworkRoot` 不会实例化示例扩展。

## 卸载

```powershell
dotnet run --project src\GameFrameworkManager.Cli\GameFrameworkManager.Cli.csproj -- . uninstall-addon project_default
```

卸载会将 `game_framework/project_default_enabled` 写为 `false`，删除未修改的包文件并保留 `runtime_godot`、`runtime_fairygui` 和 `fairygui`。若拥有文件被修改，或目标目录中存在游戏自行创建的文件，安装器会将这些内容移至 `.godot/gfg_preserved/project_default`，而不是删除。

卸载前不要手工删除目标目录。手工删除会失去基于 Lock 的所有权核对和用户文件保护。

## 验证

```powershell
dotnet build GameFramework-at-Godot.csproj
dotnet run --project tests\GameFrameworkManager.Tests\GameFrameworkManager.Tests.csproj
dotnet build GameFramework-at-Godot.csproj -c ExportRelease
```

正式构建不得设置 `GF_INCLUDE_PROJECT_DEFAULT=true`。Release 导出预设还应排除 `packages/**` 和 `addons/game_framework_project_default/**`。
