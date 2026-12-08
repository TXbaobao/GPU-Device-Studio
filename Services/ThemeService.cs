using System.IO;
using GpuManager.Services.Abstractions;
using Microsoft.Win32;

namespace GpuManager.Services;

/// <summary>主题服务：跟随系统或强制浅/深色，切换 ResourceDictionary 即时生效。</summary>
public sealed class ThemeService : IThemeService
{
    private readonly string _settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GpuManager", "theme.txt");

    public AppTheme Current { get; private set; } = AppTheme.System;

    public AppTheme Effective => Current == AppTheme.System
        ? (IsSystemDark() ? AppTheme.Dark : AppTheme.Light)
        : Current;

    public event EventHandler<AppTheme> Changed;

    public ThemeService()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                var saved = File.ReadAllText(_settingsPath).Trim();
                if (Enum.TryParse(saved, out AppTheme parsed))
                {
                    Current = parsed;
                }
            }
        }
        catch
        {
            Current = AppTheme.System;
        }
    }

    public void SetOverride(AppTheme theme)
    {
        Current = theme;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath));
            File.WriteAllText(_settingsPath, theme.ToString());
        }
        catch
        {
            // 偏好保存失败不影响本次切换。
        }

        Apply();
    }

    /// <summary>在 App 启动后调用一次，加载对应主题字典。</summary>
    public void Apply()
    {
        var resources = System.Windows.Application.Current.Resources;
        var uri = new Uri(
            Effective == AppTheme.Dark ? "Themes/Dark.xaml" : "Themes/Light.xaml",
            UriKind.Relative);
        var dictionary = new System.Windows.ResourceDictionary { Source = uri };

        var index = -1;
        for (var i = 0; i < resources.MergedDictionaries.Count; i++)
        {
            if (resources.MergedDictionaries[i].Contains("ThemeKey"))
            {
                index = i;
                break;
            }
        }

        if (index >= 0)
        {
            resources.MergedDictionaries[index] = dictionary;
        }
        else
        {
            resources.MergedDictionaries.Add(dictionary);
        }

        Changed?.Invoke(this, Effective);
    }

    private static bool IsSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key != null && key.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch
        {
            return false;
        }
    }
}
