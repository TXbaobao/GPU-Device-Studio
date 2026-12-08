using System.Security.Principal;
using GpuManager.Models;
using GpuManager.Services.Abstractions;
using Microsoft.Win32;

namespace GpuManager.Services;

/// <summary>
/// 注册表读写。修改同时覆盖 Enum\DeviceDesc 与 Class\DriverDesc，
/// 并在写入后回读校验；恢复时按快照原始值精确写回。
/// </summary>
public sealed class GpuRegistryService : IGpuNameService
{
    private const string DeviceDesc = "DeviceDesc";
    private const string DriverDesc = "DriverDesc";
    private const string FriendlyName = "FriendlyName";
    private const string DriverVersionValue = "DriverVersion";
    private const string MemoryValue = "HardwareInformation.qwMemorySize";

    public bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    public void LoadHardwareInfo(GpuDevice device)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(device.ClassKeyPath))
            {
                using var key = Registry.LocalMachine.OpenSubKey(device.ClassKeyPath);
                if (key is not null)
                {
                    device.DriverVersion = DriverVersionFormatter.Format(
                        device.Brand, key.GetValue(DriverVersionValue)?.ToString());
                    device.Memory = ReadMemory(key);
                    return;
                }
            }
        }
        catch
        {
            // 读取失败时给出明确降级值，不让界面停在“检测中”。
        }

        device.DriverVersion = "未知";
        device.Memory = "未知";
    }

    public void Apply(GpuDevice device, string newName, BackupRecord backup)
    {
        using var enumKey = OpenWritable(device.EnumKeyPath);

        // INF 引用只保留一层，避免多次修改造成字符串污染。
        var enumTarget = GpuNamePolicy.RebuildWithSinglePrefix(backup.EnumDeviceDescRaw, newName);
        enumKey.SetValue(DeviceDesc, enumTarget, RegistryValueKind.String);
        Verify(enumKey, DeviceDesc, enumTarget);

        if (!string.IsNullOrWhiteSpace(backup.ClassKeyPath))
        {
            using var classKey = OpenWritable(backup.ClassKeyPath);
            classKey.SetValue(DriverDesc, newName, RegistryValueKind.String);
            Verify(classKey, DriverDesc, newName);
        }

        // 旧工具遗留的 FriendlyName 会覆盖设备管理器显示，必须清除。
        enumKey.DeleteValue(FriendlyName, throwOnMissingValue: false);

        device.RawDeviceDesc = enumTarget;
        device.RawClassDriverDesc = newName;
        device.RawFriendlyName = null;
        device.DisplayName = newName;
        device.ModifiedName = newName;
        device.IsModified = true;
    }

    public void Restore(GpuDevice device, BackupRecord backup)
    {
        using var enumKey = OpenWritable(string.IsNullOrWhiteSpace(backup.EnumKeyPath)
            ? device.EnumKeyPath
            : backup.EnumKeyPath);

        enumKey.SetValue(DeviceDesc, backup.EnumDeviceDescRaw, RegistryValueKind.String);
        Verify(enumKey, DeviceDesc, backup.EnumDeviceDescRaw);

        if (!string.IsNullOrWhiteSpace(backup.ClassKeyPath) && backup.ClassDriverDescRaw is not null)
        {
            using var classKey = OpenWritable(backup.ClassKeyPath);
            classKey.SetValue(DriverDesc, backup.ClassDriverDescRaw, RegistryValueKind.String);
        }

        if (backup.FriendlyNameRaw is null)
        {
            enumKey.DeleteValue(FriendlyName, throwOnMissingValue: false);
        }
        else
        {
            enumKey.SetValue(FriendlyName, backup.FriendlyNameRaw, RegistryValueKind.String);
        }

        device.RawDeviceDesc = backup.EnumDeviceDescRaw;
        device.RawClassDriverDesc = backup.ClassDriverDescRaw;
        device.RawFriendlyName = backup.FriendlyNameRaw;
        device.DisplayName = GpuNamePolicy.Clean(backup.EnumDeviceDescRaw);
        device.OriginalName = device.DisplayName;
        device.ModifiedName = "";
        device.IsModified = false;
    }

    private static RegistryKey OpenWritable(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException("设备注册表路径为空，无法操作。");
        }

        return Registry.LocalMachine.OpenSubKey(path, writable: true)
            ?? throw new InvalidOperationException(
                "无法以写入方式打开注册表项。请以管理员身份运行本程序。");
    }

    private static void Verify(RegistryKey key, string valueName, string expected)
    {
        var actual = key.GetValue(valueName) as string;
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"写入校验失败：{valueName} 未正确更新。");
        }
    }

    private static string ReadMemory(RegistryKey key)
    {
        var value = key.GetValue(MemoryValue);
        ulong bytes = value switch
        {
            ulong u => u,
            long l when l > 0 => (ulong)l,
            int i when i > 0 => (ulong)i,
            byte[] raw when raw.Length >= 8 => BitConverter.ToUInt64(raw, 0),
            _ => 0
        };

        if (bytes == 0)
        {
            return "未知";
        }

        var gb = bytes / 1024d / 1024d / 1024d;
        return gb >= 1
            ? Math.Round(gb, MidpointRounding.AwayFromZero) + " GB"
            : bytes / 1024 / 1024 + " MB";
    }
}
