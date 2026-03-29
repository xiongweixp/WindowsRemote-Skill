using Microsoft.Win32;
using System.Net;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Win11RemoteControl.Helpers;
using Win11RemoteControl.Services;

namespace Win11RemoteControl;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _statsTimer;
    private bool _suppressSave = true;

    public MainWindow()
    {
        InitializeComponent();
        LoadSettings();
        PopulateNetworkInfo();

        App.HttpSvc.StatusChanged += OnServiceStatusChanged;

        _statsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _statsTimer.Tick += UpdateStats;
        _statsTimer.Start();

        _suppressSave = false;
    }

    private void LoadSettings()
    {
        var cfg = App.Config.Current;
        TxtToken.Text = cfg.AuthToken;
        TxtPort.Text = cfg.Port.ToString();
        SliderQuality.Value = cfg.ScreenshotQuality;
        TxtRateLimit.Text = cfg.RateLimitPerSecond.ToString();
        ChkAutoStart.IsChecked = cfg.AutoStart;
        ChkStartMinimized.IsChecked = cfg.StartMinimized;
        ChkEnableLogging.IsChecked = cfg.EnableLogging;
        ChkAutoStartWindows.IsChecked = cfg.AutoStartWithWindows;
        UpdateServiceStatus(App.HttpSvc.IsRunning);
    }

    private void PopulateNetworkInfo()
    {
        var cfg = App.Config.Current;

        CmbBindAddr.Items.Add("127.0.0.1");
        CmbBindAddr.Items.Add("0.0.0.0");

        var localIps = new List<string>();
        try
        {
            var hostEntry = Dns.GetHostEntry(Dns.GetHostName());
            foreach (var ip in hostEntry.AddressList)
            {
                if (ip.AddressFamily == AddressFamily.InterNetwork)
                {
                    var ipStr = ip.ToString();
                    localIps.Add(ipStr);
                    if (!CmbBindAddr.Items.Contains(ipStr))
                        CmbBindAddr.Items.Add(ipStr);
                }
            }
        }
        catch { }

        CmbBindAddr.Text = cfg.BindAddress;

        if (localIps.Count > 0)
            TxtLocalIps.Text = "本机 IP: " + string.Join(", ", localIps);
    }

    private void UpdateServiceStatus(bool running)
    {
        Dispatcher.Invoke(() =>
        {
            TxtStatus.Text = running ? "运行中" : "已停止";
            TxtStatus.Foreground = running
                ? System.Windows.Media.Brushes.Green
                : System.Windows.Media.Brushes.Red;
            BtnStart.IsEnabled = !running;
            BtnStop.IsEnabled = running;
        });
    }

    private void UpdateStats(object? sender, EventArgs e)
    {
        if (!App.HttpSvc.IsRunning) return;
        var stats = App.HttpSvc.Stats;
        TxtRequests.Text = stats.Total.ToString();
        var uptime = DateTime.Now - stats.StartTime;
        TxtUptime.Text = $"{(int)uptime.TotalHours:D2}:{uptime.Minutes:D2}:{uptime.Seconds:D2}";
    }

    private void OnServiceStatusChanged(bool running)
    {
        UpdateServiceStatus(running);
        if (!running)
        {
            Dispatcher.Invoke(() =>
            {
                TxtUptime.Text = "-";
                TxtRequests.Text = "0";
            });
        }
    }

    private void BtnGenToken_Click(object sender, RoutedEventArgs e)
    {
        var result = System.Windows.MessageBox.Show(
            "重新生成授权码将使旧授权码失效。确认继续？",
            "确认", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result == MessageBoxResult.Yes)
        {
            var token = App.Auth.GenerateNewToken();
            TxtToken.Text = token;
        }
    }

    private void BtnCopyToken_Click(object sender, RoutedEventArgs e)
    {
        SetClipboardText(TxtToken.Text);
        System.Windows.MessageBox.Show("授权码已复制到剪贴板", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>
    /// 直接用 Win32 API 写剪贴板，绕过 OLE/COM 包装层，彻底解决 CLIPBRD_E_CANT_OPEN。
    /// 重试 10 次，每次间隔 100ms。
    /// </summary>
    private static void SetClipboardText(string text)
    {
        ClipboardHelper.SetText(text);
    }

    private async void BtnStart_Click(object sender, RoutedEventArgs e)
    {
        SaveSettings();
        BtnStart.IsEnabled = false;
        var ok = await App.HttpSvc.StartAsync();
        if (!ok)
        {
            BtnStart.IsEnabled = true;
            System.Windows.MessageBox.Show($"服务启动失败:\n{App.HttpSvc.LastError}", "错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void BtnStop_Click(object sender, RoutedEventArgs e)
    {
        BtnStop.IsEnabled = false;
        await App.HttpSvc.StopAsync();
    }

    private void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        SaveSettings();
        System.Windows.MessageBox.Show("设置已保存", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnMinimize_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void SaveSettings()
    {
        var cfg = App.Config.Current;

        if (int.TryParse(TxtPort.Text, out var port) && port is > 0 and < 65536)
            cfg.Port = port;

        cfg.BindAddress = CmbBindAddr.Text.Trim();

        if (int.TryParse(TxtRateLimit.Text, out var rate) && rate > 0)
            cfg.RateLimitPerSecond = rate;

        cfg.ScreenshotQuality = (int)SliderQuality.Value;
        cfg.AutoStart = ChkAutoStart.IsChecked == true;
        cfg.StartMinimized = ChkStartMinimized.IsChecked == true;
        cfg.EnableLogging = ChkEnableLogging.IsChecked == true;
        cfg.AutoStartWithWindows = ChkAutoStartWindows.IsChecked == true;

        App.Config.Save();
    }

    private void SliderQuality_ValueChanged(object sender, System.Windows.RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtQualityVal != null)
            TxtQualityVal.Text = ((int)e.NewValue).ToString();
    }

    private void NumericOnly(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);
    }

    private void ChkAutoStartWindows_Checked(object sender, RoutedEventArgs e)
    {
        if (_suppressSave) return;
        SetAutoStartWithWindows(true);
    }

    private void ChkAutoStartWindows_Unchecked(object sender, RoutedEventArgs e)
    {
        if (_suppressSave) return;
        SetAutoStartWithWindows(false);
    }

    private static void SetAutoStartWithWindows(bool enable)
    {
        const string keyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string valueName = "Win11RemoteControl";
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
            if (key == null) return;
            if (enable)
            {
                var exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
                key.SetValue(valueName, $"\"{exePath}\"");
            }
            else
            {
                key.DeleteValue(valueName, throwOnMissingValue: false);
            }
            App.Config.Current.AutoStartWithWindows = enable;
            App.Config.Save();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"设置开机自启失败:\n{ex.Message}", "错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        // Minimize to tray instead of closing
        e.Cancel = true;
        Hide();
    }
}
