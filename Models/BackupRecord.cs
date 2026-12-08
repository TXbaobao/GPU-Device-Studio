namespace GpuManager.Models;

/// <summary>一次修改前的完整快照。恢复时按原始字符串写回，避免二次污染。</summary>
public sealed class BackupRecord
{
    public string Id { get; set; } = "";
    public string DeviceKey { get; set; } = "";
    public string HardwareId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string EnumKeyPath { get; set; } = "";
    public string EnumDeviceDescRaw { get; set; } = "";
    public string ClassKeyPath { get; set; } = "";
    public string? ClassDriverDescRaw { get; set; }
    public string? FriendlyNameRaw { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public string FilePath { get; set; } = "";

    public string TimeLabel => CreatedAt.LocalDateTime.ToString("MM-dd HH:mm:ss");
}
