using System.Windows;
using GpuManager.Models;
using GpuManager.Services;

namespace GpuManager;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 窗口矩形诊断：--rects
        if (e.Args.Any(a => a == "--rects"))
        {
            var probe = new Views.MainWindow
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = 40,
                Top = 40
            };
            probe.Show();

            if (e.Args.Any(a => a == "--try-max"))
            {
                probe.WindowState = WindowState.Maximized;
            }

            probe.Dispatcher.BeginInvoke(new Action(() =>
            {
                Console.WriteLine(probe.DescribeBounds());
                Shutdown();
            }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            return;
        }

        // 离屏渲染：dotnet GpuManager.dll --shot out.png [--dark]
        var shotIndex = Array.IndexOf(e.Args, "--shot");
        if (shotIndex >= 0)
        {
            var target = shotIndex + 1 < e.Args.Length ? e.Args[shotIndex + 1] : "shot.png";
            var dark = e.Args.Any(a => a == "--dark");
            var light = e.Args.Any(a => a == "--light");

            // 主题切换会写盘，截图后要还原，避免污染用户偏好
            var themePath = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "GpuManager", "theme.txt");
            byte[]? themeBackup = null;
            try
            {
                if (System.IO.File.Exists(themePath))
                {
                    themeBackup = System.IO.File.ReadAllBytes(themePath);
                }
            }
            catch
            {
                themeBackup = null;
            }

            var window = new Views.MainWindow
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -6000,
                Top = 0,
                ShowInTaskbar = false
            };
            window.Show();
            Console.WriteLine(window.Icon == null ? "WINDOW_ICON=null" : "WINDOW_ICON=" + window.Icon.Width + "px");

            var timer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(1600)
            };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                try
                {
                    if ((dark || light) && window.DataContext is ViewModels.MainViewModel vm)
                    {
                        vm.ThemeSelection = dark
                            ? Services.Abstractions.AppTheme.Dark
                            : Services.Abstractions.AppTheme.Light;
                        window.UpdateLayout();
                    }

                    if (e.Args.Any(a => a == "--open-backups") && window.DataContext is ViewModels.MainViewModel vmb)
                    {
                        vmb.ShowBackups = true;
                        window.UpdateLayout();
                    }

                    window.UpdateLayout();
                    var width = (int)Math.Ceiling(window.ActualWidth);
                    var height = (int)Math.Ceiling(window.ActualHeight);
                    var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
                        width, height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    bitmap.Render(window);

                    var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                    using (var stream = System.IO.File.Create(target))
                    {
                        encoder.Save(stream);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("SHOT FAIL: " + ex);
                }
                finally
                {
                    // 还原主题偏好
                    try
                    {
                        if (themeBackup != null)
                        {
                            System.IO.File.WriteAllBytes(themePath, themeBackup);
                        }
                        else if (System.IO.File.Exists(themePath))
                        {
                            System.IO.File.Delete(themePath);
                        }
                    }
                    catch
                    {
                        // 忽略
                    }
                }

                Shutdown();
            };
            timer.Start();
            return;
        }

        // 图标导出：dotnet GpuManager.dll --dump-icon out.png
        var iconIndex = Array.IndexOf(e.Args, "--dump-icon");
        if (iconIndex >= 0)
        {
            var target = iconIndex + 1 < e.Args.Length ? e.Args[iconIndex + 1] : "icon.png";
            if (Views.AppIcon.Load() is System.Windows.Media.Imaging.BitmapSource source)
            {
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(source));
                using (var stream = System.IO.File.Create(target))
                {
                    encoder.Save(stream);
                }
                Console.WriteLine("ICON=" + source.PixelWidth + "x" + source.PixelHeight);
            }
            Shutdown();
            return;
        }

        // 备份诊断：dotnet GpuManager.dll --backups
        if (e.Args.Any(a => a == "--backups"))
        {
            var store = new BackupStore();
            Console.WriteLine("DIR=" + store.DirectoryPath);
            foreach (var device in new GpuDiscoveryService().Scan())
            {
                Console.WriteLine("DEVICE.InstanceId=" + device.InstanceId);
                var list = store.ListForDevice(device.InstanceId);
                Console.WriteLine("  ListForDevice=" + list.Count);
                foreach (var item in list)
                {
                    Console.WriteLine("  HIT " + item.Id + " " + item.DisplayName);
                }
            }

            foreach (var file in System.IO.Directory.GetFiles(store.DirectoryPath, "*.json"))
            {
                var bytes = System.IO.File.ReadAllBytes(file);
                Console.WriteLine("FILE=" + System.IO.Path.GetFileName(file) + " bytes=" + bytes.Length
                                  + " bom=" + (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF));
                try
                {
                    var serializer = new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(BackupRecord));
                    var off = bytes.Length >= 3 && bytes[0] == 0xEF ? 3 : 0;
                    using (var ms = new System.IO.MemoryStream(bytes, off, bytes.Length - off))
                    {
                        var rec = serializer.ReadObject(ms) as BackupRecord;
                        Console.WriteLine("  PARSE_OK key=" + rec?.DeviceKey);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("  PARSE_FAIL " + ex.GetType().Name + ": " + ex.Message);
                }
            }

            Shutdown();
            return;
        }

        // 无界面自测：dotnet GpuManager.dll --selftest
        if (e.Args.Any(a => a == "--selftest"))
        {
            var failures = new List<string>();

            void Check(bool ok, string name)
            {
                if (!ok)
                {
                    failures.Add(name);
                }
            }

            const string dirty = "@oem2.inf,%amd7550.72%;@oem2.inf,%amd7550.72%;AMD Radeon RX 9070";
            Check(GpuNamePolicy.Clean(dirty) == "AMD Radeon RX 9070", "clean");
            Check(
                GpuNamePolicy.RebuildWithSinglePrefix(dirty, "AMD Radeon RX 550")
                == "@oem2.inf,%amd7550.72%;AMD Radeon RX 550", "single-prefix");
            Check(GpuNamePolicy.Validate("NVIDIA GeForce RTX 5090", out _), "valid-name");
            Check(!GpuNamePolicy.Validate("My Gaming PC", out _), "invalid-name");
            Check(GpuNamePolicy.DetectBrand("AMD Radeon RX 550") == GpuBrand.Amd, "brand");
            Check(DriverVersionFormatter.Format(GpuBrand.Nvidia, "32.0.15.9621") == "596.21", "nvidia-version");
            Check(DriverVersionFormatter.Format(GpuBrand.Intel, "31.0.101.5387") == "101.5387", "intel-version");

            // 备份序列化往返（DataContractJsonSerializer + DateTimeOffset）
            var probe = new BackupRecord
            {
                Id = "probe",
                DeviceKey = "k",
                DisplayName = "AMD Radeon RX 550",
                CreatedAt = new DateTimeOffset(2026, 12, 8, 11, 0, 0, TimeSpan.FromHours(8))
            };
            var json = SerializeProbe(probe);
            var back = DeserializeProbe(json);
            Check(back != null
                  && back.DisplayName == probe.DisplayName
                  && back.CreatedAt.ToUnixTimeSeconds() == probe.CreatedAt.ToUnixTimeSeconds(),
                "backup-json-roundtrip");

            Environment.ExitCode = failures.Count == 0 ? 0 : 1;
            Console.WriteLine(failures.Count == 0
                ? "SELFTEST OK"
                : "SELFTEST FAIL: " + string.Join(", ", failures));
            Shutdown();
            return;
        }

        // 扫描诊断：dotnet GpuManager.dll --scan
        if (e.Args.Any(a => a == "--scan"))
        {
            foreach (var device in new GpuDiscoveryService().Scan())
            {
                new GpuRegistryService().LoadHardwareInfo(device);
                Console.WriteLine(
                    $"NAME={device.DisplayName} | BRAND={device.Brand} | DRIVER={device.DriverVersion} | MEM={device.Memory} | HWID={device.HardwareId}");
            }
            Shutdown();
            return;
        }

        // 正常启动
        if (MainWindow == null)
        {
            var main = new Views.MainWindow();
            MainWindow = main;
            main.Show();
        }
    }

    private static string SerializeProbe(BackupRecord record)
    {
        var serializer = new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(BackupRecord));
        using (var stream = new System.IO.MemoryStream())
        {
            serializer.WriteObject(stream, record);
            return System.Text.Encoding.UTF8.GetString(stream.ToArray());
        }
    }

    private static BackupRecord DeserializeProbe(string json)
    {
        var serializer = new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(BackupRecord));
        using (var stream = new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)))
        {
            return serializer.ReadObject(stream) as BackupRecord;
        }
    }
}
