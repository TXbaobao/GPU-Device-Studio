namespace GpuManager.Models;

/// <summary>显卡品牌，仅依据显示名称推断，不读取驱动内部信息。</summary>
public enum GpuBrand
{
    Unknown,
    Nvidia,
    Amd,
    Intel
}
