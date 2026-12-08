using GpuManager.Models;

namespace GpuManager.Services.Abstractions;

public interface IGpuDiscoveryService
{
    IReadOnlyList<GpuDevice> Scan();
}

public interface IGpuNameService
{
    bool IsAdministrator();
    void LoadHardwareInfo(GpuDevice device);
    void Apply(GpuDevice device, string newName, BackupRecord backup);
    void Restore(GpuDevice device, BackupRecord backup);
}

public interface IBackupStore
{
    string DirectoryPath { get; }
    BackupRecord Create(GpuDevice device);
    IReadOnlyList<BackupRecord> ListForDevice(string deviceKey);
    BackupRecord? GetById(string id);
    void Delete(string id);
}

public interface IStateStore
{
    AppState Load();
    void Save(AppState state);
}

public interface IThemeService
{
    AppTheme Current { get; }
    AppTheme Effective { get; }
    void Apply();
    void SetOverride(AppTheme theme);
    event EventHandler<AppTheme>? Changed;
}

public interface IDialogService
{
    Task<bool> ConfirmAsync(string title, string message, string? detail, string confirmText, bool danger);
    void Notify(string message, bool success);
    void OpenFolder(string path);
}

/// <summary>系统级快捷操作：重启，让改名生效。</summary>
public interface ISystemActionService
{
    void Restart();
}

public enum AppTheme
{
    System,
    Light,
    Dark
}
