# DisableWinShortcuts

> 屏蔽所有 Win+ 组合键，保留单独按 Win 打开开始菜单。

轻量级 Windows 工具，通过低级键盘钩子（`WH_KEYBOARD_LL`）拦截所有 Win 键组合快捷键，同时保留单独按 Win 键打开开始菜单的功能。纯 C# 实现，零运行时依赖（.NET Framework 4.8 自带），无需安装 AutoHotkey 或 PowerToys。

## 功能特性

- **屏蔽所有 Win+ 组合键**：Win+D / Win+E / Win+R / Win+L / Win+Tab / Win+Ctrl+方向键（虚拟桌面切换）等全部失效
- **保留开始菜单**：单独按 Win 键仍可正常打开开始菜单
- **可选托盘模式**：可显示托盘图标，也可完全后台运行。自 v2.0.1 起，无托盘模式不再创建主窗体，Alt+Tab 不会多出空白窗口。
- **开机自启**：安装时可选开机自动启动
- **命令行控制**：支持 `--quit` / `--status` / `--no-tray` 等参数远程控制运行中的实例
- **单实例 + 管道通信**：运行中实例可通过命名管道接收控制指令
- **向导式安装器**：单文件 GUI 安装包，内嵌主程序，支持从系统「应用」列表卸载

## 快速开始

### 方式一：使用安装包（推荐）

1. 从 [GitHub 下载当前安装包](https://github.com/MOS-ink/DisableWinShortcuts/raw/refs/heads/main/releases/latest/DisableWinShortcutsSetup.exe)（或前往[墨溟工坊](https://mosink.top/workshop/)）
2. 双击运行安装向导
3. 选择安装位置、托盘模式、开机自启等选项
4. 完成

### 方式二：独立运行

1. 从 [GitHub 下载当前便携版](https://github.com/MOS-ink/DisableWinShortcuts/raw/refs/heads/main/releases/latest/DisableWinShortcuts.exe)，或从[墨溟工坊](https://mosink.top/workshop/)下载对应版本
2. 直接双击运行（默认托盘模式）

## 使用方法

### 托盘模式

右键托盘红色 ⊘ 图标可：

- **暂停/恢复屏蔽** — 临时恢复所有 Win 快捷键
- **切换为无托盘模式** — 后台静默运行（重启生效）
- **退出** — 立即恢复所有 Win 快捷键

### 无托盘模式

无托盘模式下通过命令行控制：

```powershell
# 退出运行中的实例
DisableWinShortcuts.exe --quit

# 查询运行状态
DisableWinShortcuts.exe --status

# 强制无托盘模式启动
DisableWinShortcuts.exe --no-tray

# 强制托盘模式启动
DisableWinShortcuts.exe --tray

# 查看帮助
DisableWinShortcuts.exe --help
```

### 配置文件

与 exe 同目录的 `config.txt`：

```ini
tray=1
# 1=显示托盘图标  0=无托盘后台运行
```

## 从源码构建

### 依赖

- .NET Framework 4.8（Windows 自带，无需额外安装）
- `csc.exe`（C# 编译器，随 .NET Framework 提供）

### 一键构建

```powershell
.\scripts\build.ps1
```

构建产物输出到 `releases\latest\`。

### 手动编译

```powershell
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

# 编译主程序
& $csc /target:winexe /platform:anycpu `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    /codepage:65001 /out:"releases\latest\DisableWinShortcuts.exe" `
    "src\ReleaseInfo.cs" "src\DisableWinShortcuts.cs"

# 编译安装器（内嵌主程序）
& $csc /target:winexe /platform:anycpu `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    /resource:"releases\latest\DisableWinShortcuts.exe,DisableWinShortcuts.exe" `
    /codepage:65001 /out:"releases\latest\DisableWinShortcutsSetup.exe" `
    "src\ReleaseInfo.cs" "src\Installer.cs"
```

### 窗口回归测试

在交互式 Windows 桌面退出已有实例，然后运行 `.\scripts\test-background.ps1`。测试用 Win32 枚举检查无托盘进程没有可见顶层窗口，并对两种模式验证状态查询、暂停、恢复和退出；不会向其他正在运行的实例发送控制命令。

### 工坊部署

`releases/workshop-v2.0.1/workshop/` 是 v2.0.1 的四文件增量包，不是整站备份。安装包和便携版与 `releases/latest/` 相同；公开下载地址保持兼容，新链接按文件 SHA-256 刷新缓存。

后续发布先取工坊当前的 `tools.json`、`index.html` 到同一目录，再用已验证的本次构建生成增量包（输出目录必须尚不存在）：

```powershell
.\scripts\stage-workshop.ps1 -Workshop C:\staging\current-workshop -Output C:\staging\next\workshop
```

上线前确认域名实际映射的 `/workshop/` 目录，并备份对应的四个文件。如线上清单或页面在打包后有变化，应以新的线上文件重新生成。先替换 `files/` 下的两个 exe，再更新 `index.html` 和 `tools.json`。不要清空或同步删除整个工坊；其他工具的文件不在此包内。最后从公网下载两份 exe，对照清单校验完整 SHA-256。

## 工作原理

通过 `SetWindowsHookEx` 安装 `WH_KEYBOARD_LL` 低级键盘钩子。在钩子回调中：

1. 跟踪 Win 键的按下/抬起状态
2. 当 Win 键被按住期间，吞掉其他所有按键（返回非零值阻止传递给系统）
3. Win 键单独按下并抬起时（无其他按键），正常传递给系统打开开始菜单

这种方法比注册表 `DisabledHotkeys` 更彻底——后者只能禁用 `Win+字母/数字`，无法禁用 `Win+Tab`、`Win+Ctrl+方向键` 等组合。

## 卸载

- **通过安装包**：运行 `DisableWinShortcutsSetup.exe --uninstall`
- **通过系统设置**：设置 → 应用 → 已安装的应用 → 找到「DisableWinShortcuts」卸载
- **手动卸载**：运行 `scripts\revert.ps1`

卸载后所有 Win 组合键立即恢复。

## 系统要求

- Windows 10 / 11（x64）
- .NET Framework 4.8（系统自带）

## 许可证

[MIT License](LICENSE)
