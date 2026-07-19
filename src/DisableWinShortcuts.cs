// DisableWinShortcuts v2.0 — 屏蔽所有 Win+ 组合键，保留单独按 Win 打开开始菜单
// 新增：--no-tray 无托盘模式 / --tray 强制托盘 / --quit 退出运行中的实例 / --status 查询
//       config.txt 配置文件 / 单实例 + 命名管道控制
// 兼容 C# 5 (csc 4.8) — 不使用字符串插值/表达式体成员/null 条件
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace DisableWinShortcuts
{
    internal static class Program
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYUP = 0x0105;
        private const int VK_LWIN = 0x5B;
        private const int VK_RWIN = 0x5C;

        private const string MutexName = "DisableWinShortcuts_SingleInstance_v2";
        private const string PipeName = "DisableWinShortcuts_Control_v2";

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        private static IntPtr _hookID = IntPtr.Zero;
        private static readonly LowLevelKeyboardProc _proc = HookCallback;

        private static volatile bool _winDown = false;
        private static volatile bool _enabled = true;
        private static volatile bool _trayMode = true;
        private static volatile bool _running = true;
        private static NotifyIcon _notifyIcon;
        private static ToolStripMenuItem _toggleItem;
        private static Thread _pipeThread;
        private static Mutex _mutex;
        private static string _configPath;
        private static string _exePath;

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int vkCode = Marshal.ReadInt32(lParam);
                int msg = wParam.ToInt32();
                bool isDown = (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN);
                bool isUp = (msg == WM_KEYUP || msg == WM_SYSKEYUP);

                if (vkCode == VK_LWIN || vkCode == VK_RWIN)
                {
                    if (isDown) _winDown = true;
                    else if (isUp) _winDown = false;
                }
                else if (_enabled && isDown && _winDown)
                {
                    return (IntPtr)1;
                }
            }
            return CallNextHookEx(_hookID, nCode, wParam, lParam);
        }

        private static IntPtr SetHook()
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                return SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(curModule.ModuleName), 0);
            }
        }

        private static Icon MakeIcon()
        {
            try
            {
                using (var bmp = new Bitmap(16, 16))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    using (var brush = new SolidBrush(Color.FromArgb(200, 30, 30)))
                    using (var pen = new Pen(Color.White, 2f))
                    {
                        g.FillEllipse(brush, 1, 1, 14, 14);
                        g.DrawLine(pen, 4, 4, 12, 12);
                        g.DrawLine(pen, 12, 4, 4, 12);
                    }
                    var handle = bmp.GetHicon();
                    return Icon.FromHandle(handle);
                }
            }
            catch
            {
                return SystemIcons.Warning;
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            _exePath = Application.ExecutablePath;
            _configPath = Path.Combine(Path.GetDirectoryName(_exePath), "config.txt");

            bool forceTray = false, forceNoTray = false, quitMode = false, statusMode = false, helpMode = false;
            foreach (string a in args)
            {
                string lower = a.ToLowerInvariant();
                if (lower == "--tray" || lower == "/tray") forceTray = true;
                else if (lower == "--no-tray" || lower == "/no-tray") forceNoTray = true;
                else if (lower == "--quit" || lower == "/quit") quitMode = true;
                else if (lower == "--status" || lower == "/status") statusMode = true;
                else if (lower == "--help" || lower == "/?" || lower == "/help") helpMode = true;
            }

            if (helpMode)
            {
                MessageBox.Show(
                    "DisableWinShortcuts v2.0 命令行参数：\n\n" +
                    "  (无参数)      使用 config.txt 配置启动\n" +
                    "  --tray        强制显示托盘图标\n" +
                    "  --no-tray     强制无托盘模式（后台运行）\n" +
                    "  --quit        退出正在运行的实例\n" +
                    "  --status      查询运行中实例的状态\n" +
                    "  --help        显示此帮助\n\n" +
                    "配置文件 config.txt（与 exe 同目录）：\n" +
                    "  tray=1   显示托盘图标（默认）\n" +
                    "  tray=0   无托盘模式，后台运行\n\n" +
                    "无托盘模式下的退出方式：\n" +
                    "  • 再次运行本程序，选择退出\n" +
                    "  • 或运行 DisableWinShortcuts.exe --quit",
                    "帮助", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }

            if (statusMode)
            {
                string resp = SendPipeCommand("STATUS", false);
                if (resp == null)
                    MessageBox.Show("未找到运行中的实例。", "状态", MessageBoxButtons.OK, MessageBoxIcon.Information);
                else
                    MessageBox.Show("实例状态：\n" + resp, "状态", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }

            if (quitMode)
            {
                string resp = SendPipeCommand("QUIT", false);
                if (resp != null && resp.StartsWith("OK"))
                    MessageBox.Show("已退出运行中的实例，Win 组合键已恢复。", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
                else
                    MessageBox.Show("未找到运行中的实例。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }

            // 单实例检测
            bool createdNew;
            _mutex = new Mutex(true, MutexName, out createdNew);
            if (!createdNew)
            {
                DialogResult r = MessageBox.Show(
                    "DisableWinShortcuts 已在运行。\n\n是否退出当前运行的实例？\n（选择\"否\"则不做任何操作）",
                    "已在运行", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r == DialogResult.Yes)
                {
                    SendPipeCommand("QUIT", false);
                    Thread.Sleep(400);
                }
                return 0;
            }

            // 读配置
            _trayMode = ReadConfigTray();
            if (forceTray) _trayMode = true;
            if (forceNoTray) _trayMode = false;

            _winDown = ((GetAsyncKeyState(VK_LWIN) & 0x8000) != 0) ||
                       ((GetAsyncKeyState(VK_RWIN) & 0x8000) != 0);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 启动管道监听
            _pipeThread = new Thread(new ThreadStart(PipeServerLoop));
            _pipeThread.IsBackground = true;
            _pipeThread.Start();

            // 安装钩子
            _hookID = SetHook();
            if (_hookID == IntPtr.Zero)
            {
                MessageBox.Show("安装键盘钩子失败，错误码: " + Marshal.GetLastWin32Error(),
                    "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                ReleaseMutex();
                return 1;
            }

            Application.ApplicationExit += new EventHandler(delegate(object s, EventArgs e)
            {
                _running = false;
                if (_hookID != IntPtr.Zero) UnhookWindowsHookEx(_hookID);
            });

            if (_trayMode)
            {
                SetupTray();
                Application.Run();
            }
            else
            {
                // 无托盘模式：用一个隐藏窗口维持消息循环，让钩子能工作
                var hiddenForm = new Form();
                hiddenForm.Width = 0;
                hiddenForm.Height = 0;
                hiddenForm.WindowState = FormWindowState.Minimized;
                hiddenForm.ShowInTaskbar = false;
                hiddenForm.Opacity = 0;
                hiddenForm.FormClosing += new FormClosingEventHandler(delegate(object s, FormClosingEventArgs e)
                {
                    _running = false;
                    if (_hookID != IntPtr.Zero) UnhookWindowsHookEx(_hookID);
                });
                Application.Run(hiddenForm);
            }

            ReleaseMutex();
            return 0;
        }

        private static bool ReadConfigTray()
        {
            try
            {
                if (!File.Exists(_configPath)) return true;
                foreach (string line in File.ReadAllLines(_configPath))
                {
                    string trimmed = line.Trim();
                    if (trimmed.Length == 0 || trimmed.StartsWith("#")) continue;
                    int eq = trimmed.IndexOf('=');
                    if (eq < 0) continue;
                    string key = trimmed.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = trimmed.Substring(eq + 1).Trim().ToLowerInvariant();
                    if (key == "tray")
                    {
                        return !(val == "0" || val == "false" || val == "no" || val == "off");
                    }
                }
            }
            catch { }
            return true;
        }

        private static void WriteConfigTray(bool tray)
        {
            try
            {
                File.WriteAllText(_configPath, "tray=" + (tray ? "1" : "0") + "\r\n# 1=显示托盘图标  0=无托盘后台运行\r\n");
            }
            catch { }
        }

        private static void PipeServerLoop()
        {
            while (_running)
            {
                NamedPipeServerStream server = null;
                try
                {
                    server = new NamedPipeServerStream(PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.None);
                    server.WaitForConnection();
                    using (StreamReader reader = new StreamReader(server))
                    using (StreamWriter writer = new StreamWriter(server))
                    {
                        writer.AutoFlush = true;
                        string cmd = reader.ReadLine();
                        if (cmd == null) continue;
                        cmd = cmd.Trim().ToUpperInvariant();

                        if (cmd == "QUIT")
                        {
                            writer.WriteLine("OK QUITTING");
                            writer.Flush();
                            _running = false;
                            if (_notifyIcon != null) _notifyIcon.Visible = false;
                            if (_hookID != IntPtr.Zero) UnhookWindowsHookEx(_hookID);
                            Application.Exit();
                        }
                        else if (cmd == "STATUS")
                        {
                            writer.WriteLine("RUNNING tray=" + (_trayMode ? "1" : "0") + " enabled=" + (_enabled ? "1" : "0"));
                        }
                        else if (cmd == "PAUSE")
                        {
                            _enabled = false;
                            UpdateTrayState();
                            writer.WriteLine("OK PAUSED");
                        }
                        else if (cmd == "RESUME")
                        {
                            _enabled = true;
                            UpdateTrayState();
                            writer.WriteLine("OK RESUMED");
                        }
                        else if (cmd.StartsWith("SWITCHTRAY"))
                        {
                            bool newMode = cmd.Contains("1");
                            WriteConfigTray(newMode);
                            writer.WriteLine("OK RESTARTING");
                            writer.Flush();
                            RestartSelf(newMode);
                        }
                        else
                        {
                            writer.WriteLine("UNKNOWN");
                        }
                    }
                }
                catch
                {
                    // 忽略，继续等待
                }
                finally
                {
                    if (server != null) { try { server.Dispose(); } catch { } }
                }
            }
        }

        private static string SendPipeCommand(string cmd, bool silent)
        {
            try
            {
                using (NamedPipeClientStream client = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut))
                {
                    client.Connect(2000);
                    using (StreamReader reader = new StreamReader(client))
                    using (StreamWriter writer = new StreamWriter(client))
                    {
                        writer.AutoFlush = true;
                        writer.WriteLine(cmd);
                        return reader.ReadLine();
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private static void RestartSelf(bool trayMode)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = _exePath;
                psi.Arguments = trayMode ? "--tray" : "--no-tray";
                psi.UseShellExecute = false;
                Process.Start(psi);
                _running = false;
                if (_notifyIcon != null) _notifyIcon.Visible = false;
                if (_hookID != IntPtr.Zero) UnhookWindowsHookEx(_hookID);
                Application.Exit();
            }
            catch { }
        }

        private static void ReleaseMutex()
        {
            try { if (_mutex != null) _mutex.ReleaseMutex(); } catch { }
        }

        private static void UpdateTrayState()
        {
            if (_notifyIcon == null || _toggleItem == null) return;
            _toggleItem.Checked = _enabled;
            _toggleItem.Text = _enabled ? "屏蔽已启用（点击暂停）" : "屏蔽已暂停（点击启用）";
            _notifyIcon.Text = _enabled ? "Win键屏蔽 - 已启用" : "Win键屏蔽 - 已暂停";
        }

        private static void SetupTray()
        {
            var contextMenu = new ContextMenuStrip();

            _toggleItem = new ToolStripMenuItem("屏蔽已启用（点击暂停）");
            _toggleItem.Checked = true;
            _toggleItem.Click += new EventHandler(delegate(object s, EventArgs e)
            {
                _enabled = !_enabled;
                UpdateTrayState();
                _notifyIcon.ShowBalloonTip(1000, "Win键屏蔽",
                    _enabled ? "已恢复屏蔽所有 Win+ 组合键" : "已暂停，Win+ 组合键恢复正常",
                    ToolTipIcon.Info);
            });

            var switchTrayItem = new ToolStripMenuItem("切换为无托盘模式（重启生效）");
            switchTrayItem.Click += new EventHandler(delegate(object s, EventArgs e)
            {
                DialogResult r = MessageBox.Show(
                    "切换为无托盘模式后，程序将在后台运行，不显示托盘图标。\n\n" +
                    "退出方式：\n" +
                    "  • 再次运行本程序，选择\"退出\"\n" +
                    "  • 或运行 DisableWinShortcuts.exe --quit\n\n" +
                    "是否切换？",
                    "切换模式", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r == DialogResult.Yes)
                {
                    WriteConfigTray(false);
                    RestartSelf(false);
                }
            });

            var aboutItem = new ToolStripMenuItem("关于 DisableWinShortcuts…");
            aboutItem.Click += new EventHandler(delegate(object s, EventArgs e)
            {
                MessageBox.Show(
                    "Win键屏蔽工具 v2.0\n\n" +
                    "功能：\n" +
                    "  • 禁用所有 Win+ 组合键（Win+D/E/L/Tab/Ctrl+方向键 等）\n" +
                    "  • 保留单独按 Win 打开开始菜单\n\n" +
                    "命令行参数：\n" +
                    "  --no-tray   无托盘后台运行\n" +
                    "  --tray      强制显示托盘\n" +
                    "  --quit      退出运行中的实例\n" +
                    "  --status    查询状态\n\n" +
                    "配置文件：config.txt (tray=1 或 tray=0)\n\n" +
                    "退出后所有 Win 组合键立即恢复。",
                    "关于", MessageBoxButtons.OK, MessageBoxIcon.Information);
            });

            var exitItem = new ToolStripMenuItem("退出（恢复所有 Win 快捷键）");
            exitItem.Click += new EventHandler(delegate(object s, EventArgs e)
            {
                _running = false;
                if (_hookID != IntPtr.Zero) UnhookWindowsHookEx(_hookID);
                if (_notifyIcon != null) _notifyIcon.Visible = false;
                Application.Exit();
            });

            contextMenu.Items.Add(_toggleItem);
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add(switchTrayItem);
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add(aboutItem);
            contextMenu.Items.Add(exitItem);

            _notifyIcon = new NotifyIcon();
            _notifyIcon.Icon = MakeIcon();
            _notifyIcon.Visible = true;
            _notifyIcon.Text = "Win键屏蔽 - 已启用";
            _notifyIcon.ContextMenuStrip = contextMenu;
            _notifyIcon.ShowBalloonTip(2000, "Win键屏蔽已启动",
                "所有 Win+ 组合键已禁用。右键托盘图标可暂停、切换模式或退出。",
                ToolTipIcon.Info);
        }
    }
}
