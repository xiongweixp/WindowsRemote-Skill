using System.Drawing;
using System.Windows;
using Win11RemoteControl.Services;
using Forms = System.Windows.Forms;

namespace Win11RemoteControl;

public partial class App : System.Windows.Application
{
    public static ConfigService Config { get; private set; } = null!;
    public static AuthService Auth { get; private set; } = null!;
    public static LogService Log { get; private set; } = null!;
    public static HttpService HttpSvc { get; private set; } = null!;
    public static ScreenCaptureService ScreenCapture { get; private set; } = null!;
    public static MouseService Mouse { get; private set; } = null!;
    public static KeyboardService Keyboard { get; private set; } = null!;

    private Forms.NotifyIcon? _trayIcon;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Initialize services
        Config = new ConfigService();
        Auth = new AuthService(Config);
        Log = new LogService(Config);
        ScreenCapture = new ScreenCaptureService();
        Mouse = new MouseService();
        Keyboard = new KeyboardService();
        HttpSvc = new HttpService(Config, Auth, Log, ScreenCapture, Mouse, Keyboard);

        HttpSvc.StatusChanged += OnServiceStatusChanged;

        SetupTrayIcon();

        _mainWindow = new MainWindow();

        if (Config.Current.StartMinimized)
        {
            _mainWindow.Hide();
        }
        else
        {
            _mainWindow.Show();
        }

        if (Config.Current.AutoStart)
        {
            _ = HttpSvc.StartAsync();
        }
    }

    private void SetupTrayIcon()
    {
        _trayIcon = new Forms.NotifyIcon
        {
            Visible = true,
            Text = "Win11 Remote Control Agent",
            Icon = CreateIcon(Color.Gray)
        };

        var menu = new Forms.ContextMenuStrip();

        var settingsItem = new Forms.ToolStripMenuItem("设置 / Settings");
        settingsItem.Click += (_, _) => ShowMainWindow();

        var startItem = new Forms.ToolStripMenuItem("启动服务 / Start Service");
        startItem.Click += async (_, _) => await HttpSvc.StartAsync();

        var stopItem = new Forms.ToolStripMenuItem("停止服务 / Stop Service");
        stopItem.Click += async (_, _) => await HttpSvc.StopAsync();

        var separator = new Forms.ToolStripSeparator();

        var exitItem = new Forms.ToolStripMenuItem("退出 / Exit");
        exitItem.Click += async (_, _) =>
        {
            await HttpSvc.StopAsync();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            Shutdown();
        };

        menu.Items.AddRange(new Forms.ToolStripItem[]
        {
            settingsItem, startItem, stopItem, separator, exitItem
        });

        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => ShowMainWindow();
    }

    private void ShowMainWindow()
    {
        if (_mainWindow == null)
            _mainWindow = new MainWindow();

        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    private void OnServiceStatusChanged(bool running)
    {
        Dispatcher.Invoke(() =>
        {
            if (_trayIcon != null)
            {
                _trayIcon.Icon = CreateIcon(running ? Color.LimeGreen : Color.Gray);
                _trayIcon.Text = running
                    ? $"Win11 Remote Control - Running on port {Config.Current.Port}"
                    : "Win11 Remote Control - Stopped";
            }
        });
    }

    private static System.Drawing.Icon CreateIcon(Color color)
    {
        using var bmp = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, 1, 1, 13, 13);
            using var pen = new System.Drawing.Pen(Color.FromArgb(100, Color.Black), 1);
            g.DrawEllipse(pen, 1, 1, 13, 13);
        }
        return System.Drawing.Icon.FromHandle(bmp.GetHicon());
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        base.OnExit(e);
    }
}
