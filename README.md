# Avalonia-Todo 待办事项

基于 **Avalonia UI 12 + .NET 10（C#）** 的任务清单工具，使用三大类功能与多页表单，支持任务勾选、顺序执行与命令构建。

> 当前版本：**v1.0.0**　|　目标框架：`net10.0-windows`　|　平台：Windows 10/11 x64

## 功能特性

- **任务清单管理**：新增、编辑、删除、勾选完成任务，数据以 JSON 持久化（`todo.json`）。
- **顺序执行**：按清单顺序依次执行任务/命令，支持执行状态展示。
- **命令构建器**：通过表单组装常用命令与参数，降低手写命令行的门槛。
- **多分类 / 多表单**：按 AutoIt 原版的三大类功能组织，包含多页表单，交互与布局尽量与原版保持一致。
- **单实例唤醒**：重复启动时不开启新实例，而是激活并前置已有窗口。
- **PE 兼容降级**：在无 PowerShell 的 Windows PE 环境下，相关脚本调用会自动降级或跳过，不影响清单与基础功能。

## 技术栈

- .NET 10（`net10.0-windows`）、C#、Avalonia UI 12.1.5
- `System.Text.Json` 持久化
- 单文件自包含发布（`PublishSingleFile` + 裁剪）

## 环境要求

- Windows 10 / 11（x64）；部分命令执行能力依赖 PowerShell（缺失时自动降级）。
- 开发构建需安装 [.NET 10 SDK](https://dotnet.microsoft.com/download)。

## 构建

```powershell
dotnet restore
dotnet build -c Release
```

```powershell
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true `
  -o publish
```

## 目录结构

```
Avalonia-Todo/
├─ Assets/        # 图标等资源
├─ Core/          # 任务模型、JSON 存储、命令执行/构建、PowerShell 宿主等
├─ Views/         # 主窗口与各分类表单页面
├─ App.axaml(.cs)
├─ Program.cs
├─ app.manifest
├─ Todo.csproj
└─ 发布.ps1
```

## 配置与数据

- `todo.json`：任务清单数据（首次运行可自动生成，默认空列表）。
- 如需在 PE 中执行 PowerShell 脚本，可按程序的查找链放置精简版 PowerShell（`pwsh-min`），缺失时自动使用系统 PowerShell 或降级。

## 免责声明

- 本项目仅供学习与技术交流，按“现状”提供。
- 顺序执行命令可能修改系统或文件，请在执行前确认每条命令的含义与目标路径；因误执行命令造成的损失由操作者自行承担。
- 第三方软件与商标版权归各自权利人所有。


<!-- SCREENSHOTS:START -->
## 界面预览

![待办任务与顺序执行](docs/screenshots/01-main.png)

<!-- SCREENSHOTS:END -->

## 许可
本项目基于 [MIT License](LICENSE) 开源，版权所有 © 2026 RiceFlyme。

> 第三方组件（如 Avalonia 等 NuGet 依赖）遵循其各自许可证，具体以各依赖包内的 LICENSE 为准。
