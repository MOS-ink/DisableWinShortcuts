// DisableWinShortcutsSetup — 向导式 GUI 安装器 / 卸载器
// 内嵌主程序 exe（编译时通过 /resource 嵌入）
// 用法：
//   无参数     → 安装向导
//   --uninstall → 静默卸载（带确认对话框）
// 兼容 C# 5 (csc 4.8)
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DisableWinShortcutsSetup
{
    internal static class Native
    {
        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();
    }

    internal class SetupForm : Form
    {
        // 状态
        private string _installDir;
        private bool _autoStart = true;
        private bool _trayMode = true;
        private bool _launchNow = true;
        private int _page = 0;

        // 控件
        private Panel _contentPanel;
        private Button _btnBack, _btnNext, _btnCancel;
        private Label _titleLabel;

        // 页面 0: 欢迎
        private Panel _pageWelcome;
        // 页面 1: 选项
        private Panel _pageOptions;
        private TextBox _dirBox;
        private Button _browseBtn;
        private CheckBox _chkAutoStart;
        private RadioButton _rbTray, _rbNoTray;
        private CheckBox _chkLaunch;
        // 页面 2: 进度
        private Panel _pageProgress;
        private ProgressBar _progress;
        private Label _statusLabel;
        // 页面 3: 完成
        private Panel _pageDone;
        private Label _doneLabel;

        public SetupForm()
        {
            Native.SetProcessDPIAware();
            this.Text = "DisableWinShortcuts 安装向导";
            this.Width = 540;
            this.Height = 400;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Font = new Font("Segoe UI", 9F);
            this.BackColor = Color.White;

            _installDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DisableWinShortcuts");

            BuildLayout();
            BuildPageWelcome();
            BuildPageOptions();
            BuildPageProgress();
            BuildPageDone();

            ShowPage(0);
        }

        private void BuildLayout()
        {
            // 标题
            _titleLabel = new Label();
            _titleLabel.Dock = DockStyle.Top;
            _titleLabel.Height = 50;
            _titleLabel.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
            _titleLabel.ForeColor = Color.FromArgb(60, 60, 60);
            _titleLabel.TextAlign = ContentAlignment.MiddleLeft;
            _titleLabel.Padding = new Padding(20, 0, 0, 0);
            _titleLabel.BackColor = Color.FromArgb(245, 245, 245);
            this.Controls.Add(_titleLabel);

            // 分隔线
            var sep = new Label();
            sep.Dock = DockStyle.Top;
            sep.Height = 1;
            sep.BackColor = Color.FromArgb(220, 220, 220);
            this.Controls.Add(sep);

            // 内容区
            _contentPanel = new Panel();
            _contentPanel.Dock = DockStyle.Fill;
            this.Controls.Add(_contentPanel);
            _contentPanel.BringToFront();

            // 底部按钮区
            var bottomPanel = new Panel();
            bottomPanel.Dock = DockStyle.Bottom;
            bottomPanel.Height = 50;
            bottomPanel.BackColor = Color.FromArgb(245, 245, 245);
            this.Controls.Add(bottomPanel);

            var bottomSep = new Label();
            bottomSep.Dock = DockStyle.Top;
            bottomSep.Height = 1;
            bottomSep.BackColor = Color.FromArgb(220, 220, 220);
            bottomPanel.Controls.Add(bottomSep);

            _btnCancel = new Button();
            _btnCancel.Text = "取消";
            _btnCancel.Size = new Size(85, 30);
            _btnCancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _btnCancel.DialogResult = DialogResult.Cancel;
            _btnCancel.Click += new EventHandler(delegate(object s, EventArgs e) { this.Close(); });

            _btnNext = new Button();
            _btnNext.Text = "下一步 >";
            _btnNext.Size = new Size(100, 30);
            _btnNext.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _btnNext.Click += new EventHandler(OnNext);

            _btnBack = new Button();
            _btnBack.Text = "< 上一步";
            _btnBack.Size = new Size(85, 30);
            _btnBack.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _btnBack.Click += new EventHandler(delegate(object s, EventArgs e) { if (_page > 0) ShowPage(_page - 1); });

            bottomPanel.Controls.Add(_btnCancel);
            bottomPanel.Controls.Add(_btnNext);
            bottomPanel.Controls.Add(_btnBack);
            LayoutButtons();

            this.AcceptButton = _btnNext;
        }

        private void LayoutButtons()
        {
            if (_btnCancel == null || _btnNext == null || _btnBack == null) return;
            int y = 10;
            _btnCancel.Location = new Point(this.ClientSize.Width - _btnCancel.Width - 20, y);
            _btnNext.Location = new Point(_btnCancel.Left - _btnNext.Width - 8, y);
            _btnBack.Location = new Point(_btnNext.Left - _btnBack.Width - 8, y);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutButtons();
        }

        private void BuildPageWelcome()
        {
            _pageWelcome = new Panel();
            _pageWelcome.Dock = DockStyle.Fill;

            var icon = new Label();
            icon.Text = "W";
            icon.Font = new Font("Segoe UI", 40F, FontStyle.Bold);
            icon.ForeColor = Color.FromArgb(200, 30, 30);
            icon.Location = new Point(30, 25);
            icon.Size = new Size(70, 70);
            icon.TextAlign = ContentAlignment.MiddleCenter;
            _pageWelcome.Controls.Add(icon);

            var title = new Label();
            title.Text = "DisableWinShortcuts v" + DisableWinShortcuts.ReleaseInfo.Version;
            title.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
            title.Location = new Point(110, 35);
            title.Size = new Size(380, 30);
            _pageWelcome.Controls.Add(title);

            var subtitle = new Label();
            subtitle.Text = "屏蔽所有 Win+ 组合键，保留单独按 Win 打开开始菜单";
            subtitle.Font = new Font("Segoe UI", 9F);
            subtitle.ForeColor = Color.Gray;
            subtitle.Location = new Point(110, 68);
            subtitle.Size = new Size(390, 25);
            _pageWelcome.Controls.Add(subtitle);

            var desc = new Label();
            desc.Text =
                "本工具将安装到您的计算机，安装后可：\n\n" +
                "  • 禁用所有 Win+ 组合键（Win+D/E/R/L/Tab、Win+Ctrl+方向键 等）\n" +
                "  • 保留单独按 Win 键打开开始菜单\n" +
                "  • 可选显示托盘图标或完全后台运行\n" +
                "  • 开机自动启动\n\n" +
                "点击「下一步」继续，或点击「取消」退出。";
            desc.Font = new Font("Segoe UI", 9F);
            desc.Location = new Point(30, 120);
            desc.Size = new Size(460, 160);
            _pageWelcome.Controls.Add(desc);

            _contentPanel.Controls.Add(_pageWelcome);
        }

        private void BuildPageOptions()
        {
            _pageOptions = new Panel();
            _pageOptions.Dock = DockStyle.Fill;

            var dirLabel = new Label();
            dirLabel.Text = "安装位置：";
            dirLabel.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            dirLabel.Location = new Point(30, 25);
            dirLabel.Size = new Size(100, 20);
            _pageOptions.Controls.Add(dirLabel);

            _dirBox = new TextBox();
            _dirBox.Text = _installDir;
            _dirBox.Location = new Point(30, 48);
            _dirBox.Size = new Size(380, 25);
            _dirBox.TextChanged += new EventHandler(delegate(object s, EventArgs e) { _installDir = _dirBox.Text; });
            _pageOptions.Controls.Add(_dirBox);

            _browseBtn = new Button();
            _browseBtn.Text = "浏览…";
            _browseBtn.Location = new Point(418, 46);
            _browseBtn.Size = new Size(75, 28);
            _browseBtn.Click += new EventHandler(delegate(object s, EventArgs e)
            {
                using (var dlg = new FolderBrowserDialog())
                {
                    dlg.Description = "选择安装位置";
                    dlg.SelectedPath = _installDir;
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        _dirBox.Text = dlg.SelectedPath;
                        _installDir = dlg.SelectedPath;
                    }
                }
            });
            _pageOptions.Controls.Add(_browseBtn);

            _chkAutoStart = new CheckBox();
            _chkAutoStart.Text = "开机自动启动";
            _chkAutoStart.Checked = true;
            _chkAutoStart.Location = new Point(30, 95);
            _chkAutoStart.Size = new Size(200, 25);
            _chkAutoStart.CheckedChanged += new EventHandler(delegate(object s, EventArgs e) { _autoStart = _chkAutoStart.Checked; });
            _pageOptions.Controls.Add(_chkAutoStart);

            var modeLabel = new Label();
            modeLabel.Text = "运行模式：";
            modeLabel.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            modeLabel.Location = new Point(30, 130);
            modeLabel.Size = new Size(120, 20);
            _pageOptions.Controls.Add(modeLabel);

            _rbTray = new RadioButton();
            _rbTray.Text = "显示托盘图标（推荐）— 右键托盘可暂停/退出/切换模式";
            _rbTray.Checked = true;
            _rbTray.Location = new Point(50, 155);
            _rbTray.Size = new Size(440, 25);
            _rbTray.CheckedChanged += new EventHandler(delegate(object s, EventArgs e) { if (_rbTray.Checked) _trayMode = true; });
            _pageOptions.Controls.Add(_rbTray);

            _rbNoTray = new RadioButton();
            _rbNoTray.Text = "无托盘后台运行 — 隐蔽运行，通过 --quit 命令退出";
            _rbNoTray.Location = new Point(50, 182);
            _rbNoTray.Size = new Size(440, 25);
            _rbNoTray.CheckedChanged += new EventHandler(delegate(object s, EventArgs e) { if (_rbNoTray.Checked) _trayMode = false; });
            _pageOptions.Controls.Add(_rbNoTray);

            _chkLaunch = new CheckBox();
            _chkLaunch.Text = "安装完成后立即启动";
            _chkLaunch.Checked = true;
            _chkLaunch.Location = new Point(30, 220);
            _chkLaunch.Size = new Size(250, 25);
            _chkLaunch.CheckedChanged += new EventHandler(delegate(object s, EventArgs e) { _launchNow = _chkLaunch.Checked; });
            _pageOptions.Controls.Add(_chkLaunch);

            _contentPanel.Controls.Add(_pageOptions);
        }

        private void BuildPageProgress()
        {
            _pageProgress = new Panel();
            _pageProgress.Dock = DockStyle.Fill;

            _statusLabel = new Label();
            _statusLabel.Text = "准备安装…";
            _statusLabel.Font = new Font("Segoe UI", 9F);
            _statusLabel.Location = new Point(30, 40);
            _statusLabel.Size = new Size(460, 25);
            _pageProgress.Controls.Add(_statusLabel);

            _progress = new ProgressBar();
            _progress.Location = new Point(30, 75);
            _progress.Size = new Size(460, 25);
            _progress.Minimum = 0;
            _progress.Maximum = 100;
            _progress.Value = 0;
            _pageProgress.Controls.Add(_progress);

            var note = new Label();
            note.Text = "请稍候，正在安装文件…";
            note.Font = new Font("Segoe UI", 8.5F);
            note.ForeColor = Color.Gray;
            note.Location = new Point(30, 115);
            note.Size = new Size(460, 25);
            _pageProgress.Controls.Add(note);

            _contentPanel.Controls.Add(_pageProgress);
        }

        private void BuildPageDone()
        {
            _pageDone = new Panel();
            _pageDone.Dock = DockStyle.Fill;

            var okIcon = new Label();
            okIcon.Text = "OK";
            okIcon.Font = new Font("Segoe UI", 28F, FontStyle.Bold);
            okIcon.ForeColor = Color.FromArgb(0, 160, 0);
            okIcon.Location = new Point(30, 30);
            okIcon.Size = new Size(80, 60);
            okIcon.TextAlign = ContentAlignment.MiddleCenter;
            _pageDone.Controls.Add(okIcon);

            _doneLabel = new Label();
            _doneLabel.Text = "安装完成！";
            _doneLabel.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            _doneLabel.Location = new Point(120, 45);
            _doneLabel.Size = new Size(370, 30);
            _pageDone.Controls.Add(_doneLabel);

            var detail = new Label();
            detail.Text =
                "DisableWinShortcuts 已成功安装到：\n  " + _installDir + "\n\n" +
                "管理方式：\n" +
                "  • 托盘模式：右键红色 ⊘ 图标可暂停/退出/切换模式\n" +
                "  • 无托盘模式：运行 DisableWinShortcuts.exe --quit 退出\n" +
                "  • 卸载：通过「设置 → 应用」或运行安装器选择卸载\n\n" +
                "点击「完成」退出向导。";
            detail.Font = new Font("Segoe UI", 9F);
            detail.Location = new Point(30, 110);
            detail.Size = new Size(460, 170);
            _pageDone.Controls.Add(detail);

            _contentPanel.Controls.Add(_pageDone);
        }

        private void ShowPage(int idx)
        {
            _page = idx;
            _pageWelcome.Visible = (idx == 0);
            _pageOptions.Visible = (idx == 1);
            _pageProgress.Visible = (idx == 2);
            _pageDone.Visible = (idx == 3);

            _btnBack.Visible = (idx >= 1 && idx <= 1);
            _btnCancel.Visible = (idx <= 1);
            _btnNext.Visible = (idx != 2);

            switch (idx)
            {
                case 0:
                    _titleLabel.Text = "  欢迎";
                    _btnNext.Text = "下一步 >";
                    break;
                case 1:
                    _titleLabel.Text = "  安装选项";
                    _btnNext.Text = "安装";
                    break;
                case 2:
                    _titleLabel.Text = "  正在安装";
                    break;
                case 3:
                    _titleLabel.Text = "  安装完成";
                    _btnNext.Text = "完成";
                    break;
            }
            LayoutButtons();
        }

        private void OnNext(object sender, EventArgs e)
        {
            if (_page == 0)
            {
                ShowPage(1);
            }
            else if (_page == 1)
            {
                // 校验
                if (string.IsNullOrWhiteSpace(_installDir))
                {
                    MessageBox.Show("请指定安装位置。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                ShowPage(2);
                // 开始安装
                DoInstall();
            }
            else if (_page == 3)
            {
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
        }

        private void SetProgress(int pct, string status)
        {
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action(delegate { SetProgress(pct, status); }));
                return;
            }
            _progress.Value = Math.Min(100, Math.Max(0, pct));
            _statusLabel.Text = status;
            Application.DoEvents();
        }

        private void DoInstall()
        {
            var thread = new Thread(new ThreadStart(delegate
            {
                try
                {
                    // 1. 停止运行中的实例
                    SetProgress(5, "停止现有实例…");
                    TryStopRunning();

                    // 2. 创建目录
                    SetProgress(15, "创建安装目录…");
                    Directory.CreateDirectory(_installDir);

                    // 3. 释放主程序
                    SetProgress(35, "释放程序文件…");
                    string exePath = Path.Combine(_installDir, "DisableWinShortcuts.exe");
                    ExtractResource("DisableWinShortcuts.exe", exePath);

                    // 4. 写 config.txt
                    SetProgress(50, "写入配置…");
                    string configPath = Path.Combine(_installDir, "config.txt");
                    File.WriteAllText(configPath,
                        "tray=" + (_trayMode ? "1" : "0") + "\r\n" +
                        "# 1=显示托盘图标  0=无托盘后台运行\r\n");

                    // 5. 复制安装器到安装目录（作为卸载器）
                    SetProgress(65, "创建卸载程序…");
                    string setupPath = Path.Combine(_installDir, "DisableWinShortcutsSetup.exe");
                    try { File.Copy(Application.ExecutablePath, setupPath, true); }
                    catch { /* 可能是从安装目录直接运行的，忽略 */ }

                    // 6. 创建开机自启快捷方式
                    if (_autoStart)
                    {
                        SetProgress(75, "创建启动项…");
                        CreateShortcut(
                            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                                "DisableWinShortcuts.lnk"),
                            exePath, _installDir,
                            _trayMode ? "" : "--no-tray");
                    }
                    else
                    {
                        // 删除可能存在的旧快捷方式
                        TryDeleteShortcut();
                    }

                    // 7. 写注册表卸载项
                    SetProgress(85, "注册卸载信息…");
                    WriteUninstallRegistry(setupPath, exePath);

                    // 8. 启动
                    if (_launchNow)
                    {
                        SetProgress(95, "启动程序…");
                        Process.Start(new ProcessStartInfo(exePath)
                        {
                            WorkingDirectory = _installDir,
                            UseShellExecute = true
                        });
                    }

                    SetProgress(100, "完成！");
                    System.Threading.Thread.Sleep(300);
                    this.BeginInvoke(new Action(delegate
                    {
                        ShowPage(3);
                        _doneLabel.Text = _launchNow ? "安装完成，程序已启动！" : "安装完成！";
                    }));
                }
                catch (Exception ex)
                {
                    this.BeginInvoke(new Action(delegate
                    {
                        MessageBox.Show("安装失败：\n" + ex.Message, "错误",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        this.Close();
                    }));
                }
            }));
            thread.IsBackground = true;
            thread.Start();
        }

        private void ExtractResource(string resourceName, string destPath)
        {
            var asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                    throw new Exception("内嵌资源未找到: " + resourceName);
                using (FileStream fs = new FileStream(destPath, FileMode.Create, FileAccess.Write))
                {
                    byte[] buffer = new byte[8192];
                    int read;
                    while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        fs.Write(buffer, 0, read);
                    }
                }
            }
        }

        private void TryStopRunning()
        {
            // 通过管道发送 QUIT
            try
            {
                using (var client = new NamedPipeClientStream(".", "DisableWinShortcuts_Control_v2", PipeDirection.InOut))
                {
                    client.Connect(800);
                    using (StreamReader reader = new StreamReader(client))
                    using (StreamWriter writer = new StreamWriter(client))
                    {
                        writer.AutoFlush = true;
                        writer.WriteLine("QUIT");
                        reader.ReadLine();
                    }
                }
                System.Threading.Thread.Sleep(400);
            }
            catch { /* 没在运行 */ }

            // 也尝试旧版 v1 的进程名
            try
            {
                foreach (var p in Process.GetProcessesByName("DisableWinShortcuts"))
                {
                    try { p.Kill(); p.WaitForExit(1000); } catch { }
                }
            }
            catch { }
        }

        private void CreateShortcut(string lnkPath, string targetPath, string workingDir, string arguments)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(t);
                object shortcut = t.InvokeMember("CreateShortcut",
                    BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type st = shortcut.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir });
                st.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "DisableWinShortcuts - Win键屏蔽工具" });
                st.InvokeMember("WindowStyle", BindingFlags.SetProperty, null, shortcut, new object[] { 7 });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            catch { }
        }

        private void TryDeleteShortcut()
        {
            try
            {
                string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                    "DisableWinShortcuts.lnk");
                if (File.Exists(lnk)) File.Delete(lnk);
            }
            catch { }
        }

        private void WriteUninstallRegistry(string setupPath, string exePath)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DisableWinShortcuts"))
                {
                    key.SetValue("DisplayName", "DisableWinShortcuts - Win键屏蔽工具");
                    key.SetValue("DisplayVersion", DisableWinShortcuts.ReleaseInfo.Version);
                    key.SetValue("Publisher", "Custom Build");
                    key.SetValue("InstallLocation", _installDir);
                    key.SetValue("DisplayIcon", exePath);
                    key.SetValue("UninstallString", "\"" + setupPath + "\" --uninstall");
                    key.SetValue("QuietUninstallString", "\"" + setupPath + "\" --uninstall --quiet");
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }
            catch { }
        }
    }

    internal static class Uninstaller
    {
        public static void Run(bool quiet)
        {
            if (!quiet)
            {
                DialogResult r = MessageBox.Show(
                    "即将卸载 DisableWinShortcuts。\n\n" +
                    "卸载将：\n" +
                    "  • 停止运行中的程序（恢复 Win 快捷键）\n" +
                    "  • 删除程序文件和配置\n" +
                    "  • 移除开机自启项\n" +
                    "  • 清理注册表卸载信息\n\n" +
                    "是否继续？",
                    "卸载确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return;
            }

            // 1. 停止运行中的实例
            try
            {
                using (var client = new NamedPipeClientStream(".", "DisableWinShortcuts_Control_v2", PipeDirection.InOut))
                {
                    client.Connect(1000);
                    using (StreamReader reader = new StreamReader(client))
                    using (StreamWriter writer = new StreamWriter(client))
                    {
                        writer.AutoFlush = true;
                        writer.WriteLine("QUIT");
                        reader.ReadLine();
                    }
                }
                System.Threading.Thread.Sleep(500);
            }
            catch { }

            // 强制结束进程
            try
            {
                foreach (var p in Process.GetProcessesByName("DisableWinShortcuts"))
                {
                    try { p.Kill(); p.WaitForExit(1500); } catch { }
                }
            }
            catch { }

            // 2. 读取安装位置
            string installDir = null;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DisableWinShortcuts"))
                {
                    if (key != null)
                        installDir = (string)key.GetValue("InstallLocation");
                }
            }
            catch { }

            if (string.IsNullOrEmpty(installDir))
                installDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "DisableWinShortcuts");

            // 3. 删除启动快捷方式
            try
            {
                string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                    "DisableWinShortcuts.lnk");
                if (File.Exists(lnk)) File.Delete(lnk);
            }
            catch { }

            // 4. 删除安装目录
            try
            {
                if (Directory.Exists(installDir))
                    Directory.Delete(installDir, true);
            }
            catch (Exception ex)
            {
                if (!quiet)
                    MessageBox.Show("部分文件未能删除（可能被占用）：\n" + ex.Message + "\n\n请手动删除：" + installDir,
                        "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            // 5. 删除注册表项
            try
            {
                Registry.CurrentUser.DeleteSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DisableWinShortcuts", false);
            }
            catch { }

            if (!quiet)
            {
                MessageBox.Show("DisableWinShortcuts 已成功卸载。\n所有 Win 组合键快捷键已恢复。",
                    "卸载完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool uninstall = false, quiet = false;
            foreach (string a in args)
            {
                string lower = a.ToLowerInvariant();
                if (lower == "--uninstall" || lower == "/uninstall") uninstall = true;
                else if (lower == "--quiet" || lower == "/quiet" || lower == "/s") quiet = true;
            }

            if (uninstall)
            {
                Uninstaller.Run(quiet);
                return 0;
            }

            var form = new SetupForm();
            Application.Run(form);
            return 0;
        }
    }
}
