# GameFramework at Godot

面向 Godot 4.7 .NET 的 C# 游戏基础框架。仓库已经包含启动、主菜单、配置加载、场景切换、设置与存档等默认运行流程；`GameFramework Manager` 用于按需安装 Core、Project Default、Optional 和 Platform SDK 包。

## 环境要求

- Godot 4.7 stable **.NET x86_64**，不能使用 Standard 版本。
- .NET SDK 8.0，用于桌面开发与构建。
- Android C# 导出需要额外安装 .NET SDK 9.0，这是 Godot 4.5 及以上版本的官方要求。

Godot 4.7 .NET 官方下载：

- <https://godotengine.org/download/archive/4.7-stable/>
- Windows 请选择 `Windows - .NET - x86_64`，文件名包含 `mono_win64`。

## 首次启动

1. 克隆仓库，不要复制其他设备的 `.godot` 目录。
2. 使用 `Godot_v4.7-stable_mono_win64.exe` 导入并打开 `project.godot`。
3. 等待 Godot 完成首次扫描，然后执行一次 C# Build。
4. 打开顶部 `GameFramework` 主界面。
5. 在 Core 页面安装仍显示为 `Ready` 的本机工具。已随仓库提交的插件会直接显示为 `Installed`。
6. 执行 `Core Validation`，确认 `Core Bootable: yes`，并检查不存在阻断项。

如果误用 Standard 编辑器，面板会明确显示阻断信息，Core Validation 也会返回失败。标准版 Godot 无法加载本项目的 C# Autoload。

## 本机工具与 Lock

`framework.addons.lock.json` 只记录仓库当前确实携带的安装状态。安装到 `.godot/gfg_tools/` 的 Luban、GDScript Toolkit、GodotSize 等工具属于本机状态，不会在干净克隆中预先标记为已安装。

Luban 使用固定的官方 v4.7.0 Release 归档，并在解压前校验 SHA-256。生成入口：

```powershell
Luban\gen_client_bin.bat
```

```bash
bash Luban/gen_client_bin.sh
```

## 验证

Windows：

```powershell
.\tools\validate.ps1 -GodotBin "E:\Path\To\Godot_v4.7-stable_mono_win64.exe"
```

Linux/macOS：

```bash
GODOT_BIN=/path/to/godot-mono bash tools/validate.sh
```

默认测试会跳过缺失的本机 `ccgs-data` 证据文档。需要执行完整内部证据检查时：

```powershell
.\tools\validate.ps1 -GodotBin "E:\Path\To\Godot_v4.7-stable_mono_win64.exe" -IncludePrivateEvidence
```

也可以单独运行 Core Validation：

```powershell
dotnet run --project src\GameFrameworkManager.Cli\GameFrameworkManager.Cli.csproj -- . core-validate --godot-bin "E:\Path\To\Godot_v4.7-stable_mono_win64.exe"
```

## 包状态约定

- `Installed`：Lock 与目标目录都应存在。
- `Ready`：清单提供固定归档，可由 Manager 安装。
- `Manual`：需要项目账号、证书、商店后台或人工 SDK 配置。
- Optional/AI 插件只有在文件存在并完成安装后才应进入 `project.godot` 的启用列表。

Platform SDK 当前保持人工配置边界，不会自动写入 App ID、证书、密钥或商店后台配置。
