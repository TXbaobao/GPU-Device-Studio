namespace GpuManager.Models;

/// <summary>跨进程持久化：每台设备的修改状态 + 界面偏好。</summary>
public sealed class AppState
{
    public Dictionary<string, DeviceState> Devices { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string ThemeOverride { get; set; } = "System";
}

public sealed class DeviceState
{
    public string ModifiedName { get; set; } = "";
    public string BackupId { get; set; } = "";
    public DateTimeOffset ModifiedAt { get; set; }
}
