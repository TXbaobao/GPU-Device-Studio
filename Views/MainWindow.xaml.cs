using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using GpuManager.Services;
using GpuManager.Services.Abstractions;
using GpuManager.ViewModels;

namespace GpuManager.Views;

/// <summary>窗口负责呈现与系统对话框，业务逻辑全部在 ViewModel。</summary>
public partial class MainWindow : Window, IDialogService, ISystemActionService
{
    private const int WmSysCommand = 0x0112;
    private const int ScMaximize = 0xF030;
    private const int GwlStyle = -16;
    private const long WsThickFrame = 0x00040000L;

    private readonly MainViewModel _viewModel;

    private bool _switchingState;

    public MainWindow()
    {
        InitializeComponent();
        Icon = AppIcon.Load();
        AppLogo.Source = Icon;

        _viewModel = new MainViewModel(
            new GpuDiscoveryService(),
            new GpuRegistryService(),
            new BackupStore(),
            new StateStore(),
            new ThemeService(),
            this,
            this);

        DataContext = _viewModel;
        StateChanged += OnWindowStateChanged;
        Loaded += async (_, _) => await _viewModel.InitializeAsync();
        SizeChanged += (_, args) => _viewModel.IsCompact = args.NewSize.Width < 900;
        PreviewKeyDown += (_, args) =>
        {
            if (args.Key == Key.Escape && _viewModel.ShowBackups)
            {
                _viewModel.ShowBackups = false;
                args.Handled = true;
            }
        };
    }

    public Task<bool> ConfirmAsync(string title, string message, string? detail, string confirmText, bool danger)
    {
        var dialog = new ConfirmDialog(title, message, detail, confirmText, danger)
        {
            Owner = this
        };
        return Task.FromResult(dialog.ShowDialog() == true);
    }

    public void Notify(string message, bool success)
    {
        Dispatcher.Invoke(() =>
        {
            ToastText.Text = message;
            ToastText.Foreground = Brushes.White;
            ToastHost.Background = FindResource(success ? "SuccessBrush" : "DangerBrush") as Brush;
            ToastHost.BeginAnimation(UIElement.OpacityProperty, null);
            ToastHost.Opacity = 1;

            var fade = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(0.5))
            {
                BeginTime = TimeSpan.FromSeconds(2.6)
            };
            ToastHost.BeginAnimation(UIElement.OpacityProperty, fade);
        });
    }

    public void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Notify("打开目录失败：" + ex.Message, false);
        }
    }

    public void Restart() => RunSystemCommand("shutdown.exe", "-r -t 3");

    private void RunSystemCommand(string file, string args)
    {
        try
        {
            Process.Start(new ProcessStartInfo(file, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        catch (Exception ex)
        {
            Notify("系统操作失败：" + ex.Message, false);
        }
    }

    private void BackupOverlay_Click(object sender, MouseButtonEventArgs e) => _viewModel.ShowBackups = false;

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is Button || e.ButtonState != MouseButtonState.Pressed)
        {
            return;
        }

        DragMove();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (PresentationSource.FromVisual(this) is HwndSource source)
        {
            source.AddHook(WndProc);
        }
    }

    /// <summary>拦截系统菜单/快捷键的"最大化"（Win+↑、标题栏右键菜单）。</summary>
    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmSysCommand && (wParam.ToInt64() & 0xFFF0) == ScMaximize)
        {
            handled = true;
        }

        return IntPtr.Zero;
    }

    /// <summary>
    /// 兜底：拖到屏幕顶端吸附等路径不会走 WM_SYSCOMMAND，
    /// 一旦真的进入最大化状态立即回退到普通状态。
    /// </summary>
    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (_switchingState)
        {
            return;
        }

        if (WindowState == WindowState.Maximized)
        {
            _switchingState = true;
            WindowState = WindowState.Normal;
            _switchingState = false;
        }
    }

    /// <summary>诊断：输出物理窗口矩形与当前窗口状态。</summary>
    public string DescribeBounds()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return "NO_HANDLE";
        }

        GetWindowRect(handle, out var r);
        var style = GetWindowLong(handle, GwlStyle).ToInt64();
        return $"PHYS=({r.Left},{r.Top})-({r.Right},{r.Bottom}) {r.Right - r.Left}x{r.Bottom - r.Top}"
             + $"  STATE={WindowState}"
             + $"  THICKFRAME={(style & WsThickFrame) != 0}  RESIZE={ResizeMode}";
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowLong(IntPtr hwnd, int index);
}
