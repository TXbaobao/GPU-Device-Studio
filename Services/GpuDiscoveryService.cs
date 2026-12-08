using System.Runtime.InteropServices;
using System.Text;
using GpuManager.Models;
using GpuManager.Services.Abstractions;

namespace GpuManager.Services;

/// <summary>通过 SetupAPI 枚举当前存在的显示适配器。只读，不触碰注册表写操作。</summary>
public sealed class GpuDiscoveryService : IGpuDiscoveryService
{
    private static readonly Guid DisplayClass = new("4d36e968-e325-11ce-bfc1-08002be10318");

    public IReadOnlyList<GpuDevice> Scan()
    {
        var devices = new List<GpuDevice>();
        var classGuid = DisplayClass;
        var set = NativeMethods.SetupDiGetClassDevs(
            ref classGuid, IntPtr.Zero, IntPtr.Zero, NativeMethods.DigcfPresent);

        if (set == NativeMethods.InvalidHandle || set == IntPtr.Zero)
        {
            return devices;
        }

        try
        {
            for (var index = 0; ; index++)
            {
                var data = new SpDevInfoData { cbSize = Marshal.SizeOf<SpDevInfoData>() };
                if (!NativeMethods.SetupDiEnumDeviceInfo(set, index, ref data))
                {
                    break;
                }

                var instanceId = ReadInstanceId(set, ref data);
                if (string.IsNullOrWhiteSpace(instanceId))
                {
                    continue;
                }

                // SetupAPI 属性读取失败时，直接从 Enum 键读取同名值兜底。
                var desc = ReadProperty(set, ref data, NativeMethods.SpdrpDeviceDesc)
                           ?? ReadEnumValue(instanceId, "DeviceDesc") ?? "";
                var hardwareIds = ReadProperty(set, ref data, NativeMethods.SpdrpHardwareId)
                                  ?? ReadEnumValue(instanceId, "HardwareId");
                var driverKey = ReadProperty(set, ref data, NativeMethods.SpdrpDriver)
                                ?? ReadEnumValue(instanceId, "Driver") ?? "";
                var friendly = ReadProperty(set, ref data, NativeMethods.SpdrpFriendlyName)
                               ?? ReadEnumValue(instanceId, "FriendlyName");

                var hardwareId = hardwareIds?
                    .Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries)
                    .FirstOrDefault() ?? "";

                var displayName = GpuNamePolicy.Clean(desc);
                var device = new GpuDevice
                {
                    InstanceId = instanceId,
                    HardwareId = hardwareId,
                    DriverKeyPath = driverKey,
                    EnumKeyPath = @"SYSTEM\CurrentControlSet\Enum\" + instanceId,
                    ClassKeyPath = @"SYSTEM\CurrentControlSet\Control\Class\" + driverKey,
                    RawDeviceDesc = desc,
                    RawClassDriverDesc = ReadClassDriverDesc(driverKey),
                    RawFriendlyName = friendly,
                    DisplayName = displayName,
                    OriginalName = displayName,
                    Brand = GpuNamePolicy.DetectBrand(displayName),
                    IsVirtual = GpuNamePolicy.LooksVirtual(displayName)
                };

                devices.Add(device);
            }
        }
        finally
        {
            NativeMethods.SetupDiDestroyDeviceInfoList(set);
        }

        return devices;
    }

    private static string? ReadClassDriverDesc(string driverKey)
    {
        if (string.IsNullOrWhiteSpace(driverKey))
        {
            return null;
        }

        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\" + driverKey);
            return key?.GetValue("DriverDesc") as string;
        }
        catch
        {
            return null;
        }
    }

    private static string? ReadInstanceId(IntPtr set, ref SpDevInfoData data)
    {
        var buffer = new StringBuilder(1024);
        return NativeMethods.SetupDiGetDeviceInstanceId(set, ref data, buffer, buffer.Capacity, out _)
            ? buffer.ToString()
            : null;
    }

    private static string? ReadProperty(IntPtr set, ref SpDevInfoData data, int property)
    {
        // 第一次调用仅取长度：按 SetupAPI 约定必然返回 false / ERROR_INSUFFICIENT_BUFFER，
        // 不能用返回值判失败，只看 requiredSize。
        NativeMethods.SetupDiGetDeviceRegistryProperty(
            set, ref data, property, out _, null, 0, out var size);
        if (size <= 0)
        {
            return null;
        }

        var buffer = new byte[size];
        if (!NativeMethods.SetupDiGetDeviceRegistryProperty(set, ref data, property, out _, buffer, size, out _))
        {
            return null;
        }

        return Encoding.Unicode.GetString(buffer).TrimEnd('\0').Trim();
    }

    /// <summary>从 Enum 设备实例的注册表键直接读取属性值，作为 SetupAPI 失败时的兜底。</summary>
    private static string? ReadEnumValue(string instanceId, string valueName)
    {
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            return null;
        }

        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Enum\" + instanceId);
            var value = key?.GetValue(valueName);
            return value switch
            {
                string s => s,
                string[] arr when arr.Length > 0 => string.Join("\0", arr),
                _ => null
            };
        }
        catch
        {
            return null;
        }
    }
}
