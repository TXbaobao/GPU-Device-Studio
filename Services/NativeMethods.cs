using System.Runtime.InteropServices;
using System.Text;

namespace GpuManager.Services;

/// <summary>SetupAPI 最小封装：只读取显示适配器，不修改系统。</summary>
internal static class NativeMethods
{
    internal const int DigcfPresent = 0x00000002;
    internal const int SpdrpDeviceDesc = 0x00000000;
    internal const int SpdrpHardwareId = 0x00000001;
    internal const int SpdrpDriver = 0x00000009;
    internal const int SpdrpFriendlyName = 0x0000000C;

    internal static readonly IntPtr InvalidHandle = new(-1);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr parent, int flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetupDiEnumDeviceInfo(IntPtr set, int index, ref SpDevInfoData data);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetupDiGetDeviceRegistryProperty(
        IntPtr set,
        ref SpDevInfoData data,
        int property,
        out int regType,
        byte[]? buffer,
        int bufferSize,
        out int requiredSize);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetupDiGetDeviceInstanceId(
        IntPtr set,
        ref SpDevInfoData data,
        StringBuilder buffer,
        int bufferSize,
        out int requiredSize);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
}

[StructLayout(LayoutKind.Sequential)]
internal struct SpDevInfoData
{
    internal int cbSize;
    internal Guid ClassGuid;
    internal int DevInst;
    internal IntPtr Reserved;
}
