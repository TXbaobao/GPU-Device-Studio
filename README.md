# GPU Device Studio

> 现代化的 Windows 显卡显示名称管理工具 —— 改个名字，让任务管理器 / 设备管理器显示你想要的型号。

[![Platform](https://img.shields.io/badge/platform-Windows%2010%201903%2B%20%7C%2011-0078D6?logo=windows)](https://github.com/TXbaobao/GPU-Device-Studio/releases)
[![.NET](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Size](https://img.shields.io/badge/exe-118%20KB-success)](#体积与依赖)
[![License](https://img.shields.io/badge/license-MIT-green)](LICENSE)

![界面预览](docs/screenshots/ui-dark.png)

## 简介

Windows 的显卡名称来自注册表：`Enum\<实例ID>\DeviceDesc` 与 `Control\Class\{4d36e968-...}\<NNNN>\DriverDesc`。
手动改这两个键既容易改错，也容易把 INF 前缀（`@oem12.inf,%amd7550.72%;AMD Radeon RX 550`）越叠越长，最后设备管理器直接认不出显卡。

**GPU Device Studio** 把这套流程做成一个安全、可回滚的小工具：

- 修改前**自动快照**原始值（含 INF 前缀原文），随时一键还原
- 写入后**立即回读校验**，杜绝"显示成功其实没写进去"
- 前缀只保留一层，反复修改也不会污染字符串
- 同时清理旧工具遗留的 `FriendlyName`（它会覆盖设备管理器显示）

## 功能

| 功能 | 说明 |
|---|---|
| 设备自动发现 | SetupAPI 枚举显示适配器，SetupAPI 读取失败时自动回退读 `Enum` 键 |
| 硬件信息 | 驱动版本、显存、硬件 ID、设备实例路径 |
| 名称修改 | 自定义名称 + 内置预设（RX 550 / RTX 5090 / GTX 750 / Arc A770） |
| 备份与恢复 | 每次修改生成 JSON 快照，可按设备列出、逐个还原 |
| 写入校验 | 写注册表后回读比对，不一致直接报错而不是静默失败 |
| 主题 | 浅色 / 深色 / 跟随系统，偏好本地记忆 |
| 零依赖 | 单文件 exe，仅需系统自带的 .NET Framework 4.8 |

## 系统要求

- Windows 10 1903+ / Windows 11（.NET Framework 4.8 系统自带，无需安装运行时）
- **管理员权限**（写 `HKLM` 注册表必需，清单已声明 `requireAdministrator`）

## 快速开始

### 方式一：下载发行版

到 [Releases](https://github.com/TXbaobao/GPU-Device-Studio/releases) 下载 `GpuManager.exe`，双击运行（会弹 UAC）。
绿色单文件，无需安装。

### 方式二：从源码构建

```powershell
git clone https://github.com/TXbaobao/GPU-Device-Studio.git
cd GPU-Device-Studio

# 可选：生成应用图标（需要 Python 3，仅用标准库）
python Assets/make_icon.py

dotnet build -c Release
# 产物：bin\Release\net48\GpuManager.exe
```

或直接运行 `./publish.ps1`（会先检查图标、结束占用进程、再编译并打印产物信息）。

## 使用

1. 启动后自动扫描显卡，顶部卡片可切换设备
2. 在"修改显示名称"里输入新名称，或点右侧预设快速填入
3. 点 **应用修改** —— 会先备份原始值，再写入并回读校验
4. 需要生效：部分场景需重启资源管理器或重启系统
5. 想撤销：点 **备份记录** → 选一条 → **恢复此版本**

## 工作原理

### 双写两处注册表

| 位置 | 值 | 作用 |
|---|---|---|
| `SYSTEM\CurrentControlSet\Enum\<实例ID>` | `DeviceDesc` | 设备管理器 / 任务管理器显示名 |
| `SYSTEM\CurrentControlSet\Control\Class\{4d36e968-...}\<NNNN>` | `DriverDesc` | 驱动层记录的设备描述 |

`DeviceDesc` 通常是 `@oem12.inf,%amd7550.72%;AMD Radeon RX 550` 这种 INF 引用格式。
本工具只替换最后一段显示名，前缀原样保留一层：

```
@oem12.inf,%amd7550.72%;我的显卡
```

### 三个关键坑（都已处理）

1. **只读句柄写不进去**：`Registry.GetItem(...)` 返回的 key 只读，`SetValue` 会抛异常或静默失败。
   本工具统一用 `OpenSubKey(path, writable: true)`，并在写后回读校验。
2. **前缀层层叠加**：每次修改都追加一层 `@oemN.inf,%x%;`，几轮后设备管理器认不出设备。
   `GpuNamePolicy.RebuildWithSinglePrefix` 用循环剥净所有前缀，只写回一层。
3. **SetupAPI 两阶段调用**：`SetupDiGetDeviceRegistryProperty` 首次调用按约定返回 `false` 只为取长度，
   把它当失败就会导致设备列表全空。本工具忽略首次返回值，只看 `requiredSize`。

### 备份格式

`%APPDATA%\GpuManager\Backups\<名称>_<时间戳>_<hash>.json`，字段包含：

```json
{
  "id": "b7873c2f",
  "deviceKey": "PCI\\VEN_1002&DEV_7550&...\\6&12E40B5&0&00000009",
  "displayName": "AMD Radeon RX 550",
  "enumKeyPath": "SYSTEM\\CurrentControlSet\\Enum\\PCI\\...",
  "classKeyPath": "SYSTEM\\CurrentControlSet\\Control\\Class\\{4d36e968-...}\\0000",
  "enumDeviceDescRaw": "@oem12.inf,%amd7550.72%;AMD Radeon RX 550",
  "classDriverDescRaw": "AMD Radeon RX 550",
  "friendlyNameRaw": null,
  "createdAt": "2026-12-08T11:53:06+08:00"
}
```

> 写文件使用无 BOM 的 UTF-8；读取时兼容带 BOM 的旧文件（`DataContractJsonSerializer` 遇 BOM 会抛异常）。

## 目录结构

```
GPUDeviceManager-Next/
├─ App.xaml / App.xaml.cs        应用入口 + 命令行诊断入口
├─ GpuManager.csproj             net48 / WPF / 零依赖
├─ app.manifest                  requireAdministrator
├─ publish.ps1                   一键构建脚本
├─ Assets/
│  └─ make_icon.py               纯标准库 ICO 生成器（含 PNG 预览导出）
├─ Models/                       GpuDevice / BackupRecord / AppState / GpuBrand
├─ Services/
│  ├─ GpuDiscoveryService.cs     SetupAPI 枚举 + 注册表兜底
│  ├─ GpuRegistryService.cs      注册表读写 + 回读校验
│  ├─ GpuNamePolicy.cs           INF 前缀处理、品牌识别、预设
│  ├─ BackupStore.cs             JSON 快照存取
│  ├─ StateStore.cs              轻量状态持久化
│  ├─ ThemeService.cs            主题切换
│  └─ NativeMethods.cs           P/Invoke 声明
├─ ViewModels/                   MainViewModel / RelayCommand / ViewModelBase
├─ Views/                        MainWindow / ConfirmDialog / AppIcon
└─ Themes/                       Tokens（设计令牌）+ Light / Dark
```

架构为 MVVM：`View` 只负责呈现与系统对话框，业务全部在 `ViewModel` 与 `Services`，
`MainWindow` 同时实现 `IDialogService` / `ISystemActionService` 注入给 ViewModel，避免静态依赖。

## 体积与依赖

| 方案 | 体积 | 依赖 |
|---|---|---|
| **当前（.NET Framework 4.8）** | **118 KB** | 系统自带，Win10 1903+ / Win11 默认启用 |
| .NET 10 框架依赖 | 247 KB | 需另装 .NET Desktop Runtime |
| .NET 10 自包含 | 55 MB | 无 |

为了"零安装"，最终选择 net48。为压到 118 KB 做的取舍：
`DebugType=none`、`DataContractJsonSerializer` 替代 `System.Text.Json`、
手写 `IsExternalInit` polyfill 支持 `record`/`init`、图标用 `PrivateExtractIcons` 运行时提取而不是再打包一份 ico。

## 开发者诊断命令

不带参数即正常启动；以下参数供调试（控制台输出，仅开发使用）：

| 命令 | 作用 |
|---|---|
| `GpuManager.exe --scan` | 打印扫描到的显卡及硬件信息 |
| `GpuManager.exe --selftest` | 无界面自测，输出 `SELFTEST OK` |
| `GpuManager.exe --backups` | 打印备份目录、设备 Key、匹配到的快照与解析结果 |
| `GpuManager.exe --rects` | 打印窗口物理矩形与窗口样式（核对 DPI / 边框） |
| `GpuManager.exe --shot out.png [--dark\|--light] [--open-backups]` | 离屏渲染界面成 PNG，改 UI 不用手动截图 |
| `GpuManager.exe --dump-icon out.png` | 导出 exe 内嵌图标，核对图标是否生效 |

## 常见问题

**改了名字但没生效？**
显示名缓存于多个位置，最快是重启。也可在任务管理器里重启"Windows 资源管理器"。

**提示"无法以写入方式打开注册表项"？**
没有管理员权限。右键 exe → 以管理员身份运行。

**杀毒软件报毒？**
工具会写 `HKLM` 注册表并声明管理员权限，容易被启发式规则误判。源码全部公开，可自行编译。

**支持笔记本双显卡切换吗？**
只改显示名称，不涉及驱动或硬件。集显 / 独显都可改名。

## 免责声明

本工具仅修改**显示名称**，不改变任何硬件性能、驱动行为或设备功能。
修改注册表存在风险，请务必保留备份（工具已自动完成）。使用本工具造成的一切后果由使用者自行承担。

## 许可证

[MIT](LICENSE) © 2026 TXbaobao
