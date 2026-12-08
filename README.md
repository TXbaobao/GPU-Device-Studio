# GPU Device Studio

> 一个用来改显卡显示名字的小工具 —— 让设备管理器、任务管理器里显示的型号，变成你想要的文字。

[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6?logo=windows)](https://github.com/TXbaobao/GPU-Device-Studio/releases)
[![.NET](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Size](https://img.shields.io/badge/单个%20exe-117%20KB-success)](https://github.com/TXbaobao/GPU-Device-Studio/releases/latest)
[![License](https://img.shields.io/badge/license-MIT-green)](LICENSE)

![界面预览](docs/screenshots/ui-dark.png)

## 简介

Windows 里显卡显示的名字，存在系统最底层的地方。想改它，一般得手动翻注册表、改好几个键，
一不小心改错，设备管理器就会认不出显卡，最后只能重装驱动。

**GPU Device Studio** 把这件事变成点两下：

1. 打开软件，它会自动列出你电脑上的显卡
2. 输入想要的名字（或者直接点一个预设型号）
3. 点「应用修改」，完成

改之前它会**自动存一份原来的名字**，随时能一键还原；写进去之后会**立刻读回来核对**，
确认真的改成功了才告诉你完成 —— 不会出现"显示成功其实没生效"的情况。

就算改坏了也不用慌：点「恢复默认」，回到最初的样子。

## 功能

| 功能 | 说明 |
|---|---|
| 自动识别显卡 | 打开就能看到电脑上有哪些显卡，以及驱动版本、显存等基本信息 |
| 一键改名 | 自己输入名字，或用内置预设（RX 550 / RTX 5090 / GTX 750 / Arc A770） |
| 自动备份 | 每次修改前存一份原始名字，可以按显卡查看历史记录 |
| 一键还原 | 选一条备份点「恢复此版本」，或直接「恢复默认」 |
| 改完就核对 | 写完立刻读回来比对，不一致就报错，不会骗你说成功 |
| 深浅色主题 | 浅色 / 深色 / 跟随系统，下次打开记得你的选择 |
| 绿色单文件 | 只有一个 exe，免安装；运行时用系统自带的 .NET Framework 4.8 |

## 系统要求

- Windows 10 1903 及以上 / Windows 11
- .NET Framework 4.8 —— 上述系统**默认自带**，一般无需另外安装（极少数精简版系统若缺失，去微软官网装一次即可）
- **需要管理员权限** —— 启动时会弹 UAC 提示，点「是」即可（修改系统设置必需）

## 快速开始

### 直接使用

到 [Releases](https://github.com/TXbaobao/GPU-Device-Studio/releases/latest) 下载 `GpuManager.exe`，
双击运行，允许管理员权限。

**就这一个文件**，不用安装、不用解压，放哪都能跑，想卸载直接删掉它。

运行时用的是系统自带的 .NET Framework 4.8 —— Windows 10 1903 及以上、Windows 11 默认就有，不需要另外下载安装。

### 从源码构建

```powershell
git clone https://github.com/TXbaobao/GPU-Device-Studio.git
cd GPU-Device-Studio

# 可选：重新生成图标（需要 Python 3，只用标准库）
python Assets/make_icon.py

dotnet build -c Release
# 产物：bin\Release\net48\GpuManager.exe
```

也可以直接运行 `./publish.ps1` 一键构建。

## 使用说明

1. 启动后自动扫描显卡，顶部卡片可切换要改的那一张
2. 在「修改显示名称」里输入新名字，或点右侧预设快速填入
3. 点 **应用修改** —— 会先备份原始名字，再写入并核对
4. 部分界面有缓存，没立刻变化的话：重启「Windows 资源管理器」，或者重启电脑
5. 想撤销：点 **备份记录** → 选一条 → **恢复此版本**

## 常见问题

**改了名字但没生效？**
显示名在好几个地方有缓存。最快是重启电脑；也可以打开任务管理器，右键「Windows 资源管理器」→ 重新启动。

**提示"无法以写入方式打开注册表项"？**
没有管理员权限。右键 exe → 以管理员身份运行。

**杀毒软件报毒？**
它会修改系统设置并申请管理员权限，容易被启发式规则误判。源码全部公开，可以自己编译。

**支持笔记本的双显卡吗？**
支持。它只改显示的名字，不碰驱动也不碰硬件，集显独显都能改。

**会把显卡改坏吗？**
不会。改的只是"显示的文字"，不影响性能、驱动和功能。而且改之前自动备份，随时能还原。

## 免责声明

本工具只修改**显示名称**，不改变任何硬件性能、驱动行为或设备功能。
修改系统注册表本身存在风险，请保留备份（工具已自动完成）。使用本工具造成的一切后果由使用者自行承担。

## 许可证

[MIT](LICENSE) © 2026 TXbaobao

---

<details>
<summary><b>开发者参考</b>（普通使用无需阅读）</summary>

### 修改的位置

| 位置 | 值 | 作用 |
|---|---|---|
| `SYSTEM\CurrentControlSet\Enum\<实例ID>` | `DeviceDesc` | 设备管理器 / 任务管理器显示名 |
| `SYSTEM\CurrentControlSet\Control\Class\{4d36e968-...}\<NNNN>` | `DriverDesc` | 驱动层记录的设备描述 |

`DeviceDesc` 通常是 `@oem12.inf,%amd7550.72%;AMD Radeon RX 550` 这种 INF 引用格式，
本工具只替换最后一段显示名，前缀原样保留一层：

```
@oem12.inf,%amd7550.72%;我的显卡
```

### 备份格式

`%APPDATA%\GpuManager\Backups\<名称>_<时间戳>_<hash>.json`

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

### 目录结构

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
│  ├─ GpuDiscoveryService.cs     设备枚举（SetupAPI + 注册表兜底）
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

架构为 MVVM：`View` 只负责呈现与系统对话框，业务全部在 `ViewModel` 与 `Services`；
`MainWindow` 同时实现 `IDialogService` / `ISystemActionService` 注入给 ViewModel，避免静态依赖。

### 诊断命令

不带参数即正常启动；以下参数供调试（控制台输出）：

| 命令 | 作用 |
|---|---|
| `GpuManager.exe --scan` | 打印扫描到的显卡及硬件信息 |
| `GpuManager.exe --selftest` | 无界面自测，输出 `SELFTEST OK` |
| `GpuManager.exe --backups` | 打印备份目录、设备 Key、匹配到的快照与解析结果 |
| `GpuManager.exe --rects` | 打印窗口物理矩形与窗口样式 |
| `GpuManager.exe --shot out.png [--dark\|--light] [--open-backups]` | 离屏渲染界面成 PNG |
| `GpuManager.exe --dump-icon out.png` | 导出 exe 内嵌图标 |

</details>
