using System.ComponentModel;
using System.Runtime.CompilerServices;
using GpuManager.Services;

namespace GpuManager.Models;

/// <summary>一块物理显示适配器的完整运行时状态。</summary>
public sealed class GpuDevice : INotifyPropertyChanged
{
    public string InstanceId { get; init; } = "";
    public string HardwareId { get; init; } = "";
    public string DriverKeyPath { get; init; } = "";
    public string EnumKeyPath { get; init; } = "";
    public string ClassKeyPath { get; init; } = "";

    /// <summary>Enum 键的原始 DeviceDesc（可能带 INF 引用前缀）。</summary>
    public string RawDeviceDesc { get; set; } = "";

    /// <summary>Class 键的原始 DriverDesc。</summary>
    public string? RawClassDriverDesc { get; set; }

    /// <summary>Enum 键的原始 FriendlyName；null 表示原本不存在。</summary>
    public string? RawFriendlyName { get; set; }

    public GpuBrand Brand { get; set; } = GpuBrand.Unknown;

    public bool IsVirtual { get; set; }

    private string _displayName = "";
    public string DisplayName
    {
        get => _displayName;
        set => Set(ref _displayName, value);
    }

    private string _originalName = "";
    public string OriginalName
    {
        get => _originalName;
        set => Set(ref _originalName, value);
    }

    private string _driverVersion = "检测中…";
    public string DriverVersion
    {
        get => _driverVersion;
        set => Set(ref _driverVersion, value);
    }

    private string _memory = "检测中…";
    public string Memory
    {
        get => _memory;
        set => Set(ref _memory, value);
    }

    private bool _isModified;
    public bool IsModified
    {
        get => _isModified;
        set
        {
            if (Set(ref _isModified, value))
            {
                OnPropertyChanged(nameof(StateLabel));
            }
        }
    }

    private string _modifiedName = "";
    public string ModifiedName
    {
        get => _modifiedName;
        set => Set(ref _modifiedName, value);
    }

    public string StateLabel => IsModified ? "已改名" : (IsVirtual ? "虚拟设备" : "原始");

    public string BrandLabel => GpuNamePolicy.BrandLabel(Brand);

    public string ShortId => HardwareId.Length > 34 ? HardwareId.Substring(0, 34) + "…" : HardwareId;

    public override string ToString() => DisplayName;

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
