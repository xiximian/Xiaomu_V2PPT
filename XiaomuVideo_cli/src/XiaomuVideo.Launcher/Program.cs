using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace XiaomuVideo.Launcher;

internal static class Program
{
    private const string HostExeName = "XiaomuV2PPT.Host.exe";
    private const string AppFolderName = "app";

    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        using var splash = CreateSplash();
        splash.Show();
        Application.DoEvents();

        // Single-file launcher: BaseDirectory is extract dir; ProcessPath is the real exe location.
        var exeDir = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
        var appDir = Path.Combine(exeDir, AppFolderName);
        var hostPath = Path.Combine(appDir, HostExeName);
        if (!File.Exists(hostPath))
        {
            splash.Close();
            MessageBox.Show(
                $"未找到主程序：{AppFolderName}\\{HostExeName}\n请保持发布目录完整（启动器与 app 文件夹在一起）。",
                "小木视频工具",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        Process process;
        try
        {
            process = Process.Start(new ProcessStartInfo
            {
                FileName = hostPath,
                WorkingDirectory = appDir,
                UseShellExecute = true,
            }) ?? throw new InvalidOperationException("无法启动主程序");
        }
        catch (Exception ex)
        {
            splash.Close();
            MessageBox.Show(
                $"启动主程序失败：{ex.Message}",
                "小木视频工具",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        // Keep splash visible while Host extracts / initializes (first run can be slow).
        var deadline = DateTime.UtcNow.AddMinutes(3);
        while (DateTime.UtcNow < deadline)
        {
            Application.DoEvents();
            try
            {
                process.Refresh();
                if (process.HasExited)
                    break;
                if (process.MainWindowHandle != IntPtr.Zero)
                    break;
            }
            catch
            {
                break;
            }

            Thread.Sleep(100);
        }

        splash.Close();
        Application.DoEvents();
    }

    private static Form CreateSplash()
    {
        var form = new Form
        {
            Text = "小木视频工具",
            FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.CenterScreen,
            Size = new Size(420, 180),
            TopMost = true,
            ShowInTaskbar = true,
            BackColor = Color.FromArgb(0xD4, 0xE5, 0xD9),
        };

        var panel = new Panel
        {
            BackColor = Color.FromArgb(0xFD, 0xFB, 0xF7),
            Location = new Point(16, 16),
            Size = new Size(388, 148),
        };

        var title = new Label
        {
            Text = "小木视频工具",
            Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold),
            ForeColor = Color.FromArgb(0x2D, 0x3A, 0x2C),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Top,
            Height = 48,
        };

        var hint = new Label
        {
            Text = "正在启动…",
            Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Regular),
            ForeColor = Color.FromArgb(0x5C, 0x53, 0x44),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Top,
            Height = 36,
        };

        var bar = new ProgressBar
        {
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 30,
            Height = 14,
            Dock = DockStyle.Bottom,
        };

        panel.Controls.Add(bar);
        panel.Controls.Add(hint);
        panel.Controls.Add(title);
        form.Controls.Add(panel);
        return form;
    }
}
