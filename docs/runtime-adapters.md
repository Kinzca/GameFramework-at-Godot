# 通用运行时适配器

## 模块边界

| 模块 / 包 ID | 默认状态 | 依赖 | 职责 |
| --- | --- | --- | --- |
| `GameFramework.Runtime.Core` | 内置 | 无外向运行时依赖 | 纯 C# 合同、服务、启动扩展发现、Core-only 启动 |
| `runtime_godot` | 内置 | Core | `GameFrameworkRoot`、资源加载、场景切换、节点池、Godot 原生音频/输入/相机 host 与 adapter |
| `fairygui` | 可选 | 无 | FairyGUI Godot 中间件本体 |
| `runtime_fairygui` | 可选 | `fairygui`、Core、Godot runtime | `IUiService` FairyGUI 实现、通用 UIForm 生命周期、layer、stack、route、modal、surface host |
| `project_default` | 可选示例 | `runtime_godot`、`runtime_fairygui`、`fairygui` | DefaultFlow 与 Loading/Home/Guide 示例 |

`runtime_godot` 不包含 FrameworkLoading、FrameworkHome、FrameworkGuide、DefaultFlow 或 ProjectDefault 配置。`runtime_fairygui` 不知道示例包名、示例 UI URL、示例本地化键或示例资源路径。

## 按需安装

只使用 Godot 原生 UI 的正式游戏无需安装 FairyGUI。使用 FairyGUI 的游戏安装：

```powershell
dotnet run --project src\GameFrameworkManager.Cli\GameFrameworkManager.Cli.csproj -- . install-addon runtime_fairygui
```

依赖解析器会先安装 `fairygui`。在 Godot 编辑器内使用 GameFramework Manager 安装时，Manager 还会启用该编辑器插件；使用 CLI 后应打开编辑器执行一次 Manager Validation。

## 独立编译检查

```powershell
dotnet build src\GameFramework.Runtime.Core\GameFramework.Runtime.Core.csproj
dotnet build src\GameFramework.Runtime.Godot\GameFramework.Runtime.Godot.csproj
dotnet build packages\runtime_fairygui\GameFramework.Runtime.FairyGui.Package.csproj
```

主项目也提供两个显式验证开关：

```powershell
dotnet build GameFramework-at-Godot.csproj -p:GF_INCLUDE_FAIRYGUI_RUNTIME=true
dotnet build GameFramework-at-Godot.csproj -p:GF_INCLUDE_PROJECT_DEFAULT=true
```

第一个开关只加入 FairyGUI 中间件和通用适配器；第二个开关用于仓库测试和示例包验证，不应成为正式游戏的默认构建参数。

## 游戏启动扩展

正式游戏在自己的源码目录实现 `IFrameworkStartupExtension`，通过现有扩展发现机制注册。游戏扩展不应放入 `packages/project_default`，也不应使用 `FrameworkPackageCategory.ProjectDefault`，否则会被 `game_framework/project_default_enabled=false` 门禁跳过。通常使用游戏现有模块约定的 Optional/游戏模块类别，并在扩展内组合所需适配器。
