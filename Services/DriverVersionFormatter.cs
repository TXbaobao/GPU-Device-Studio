using System.Globalization;
using GpuManager.Models;

namespace GpuManager.Services;

/// <summary>把 Windows 四段版本号格式化为各品牌习惯的显示形式。</summary>
public static class DriverVersionFormatter
{
    public static string Format(GpuBrand brand, string? rawVersion)
    {
        if (string.IsNullOrWhiteSpace(rawVersion))
        {
            return "未知";
        }

        var value = rawVersion.Trim();
        if (!TryParseTail(value, out var third, out var fourth))
        {
            return value;
        }

        return brand switch
        {
            GpuBrand.Nvidia => ToNvidia(third, fourth) ?? value,
            GpuBrand.Intel => $"{third}.{fourth}",
            _ => value
        };
    }

    /// <summary>NVIDIA: Windows 32.0.15.9621 → 官方 596.21。</summary>
    private static string? ToNvidia(int third, int fourth)
    {
        if (fourth < 0 || fourth > 9999 || third < 0)
        {
            return null;
        }

        var official = fourth / 100.0 + 500 + (third - 15) * 100;
        return official < 100 ? null : official.ToString("0.00", CultureInfo.InvariantCulture);
    }

    private static bool TryParseTail(string raw, out int third, out int fourth)
    {
        third = 0;
        fourth = 0;
        var parts = raw.Split('.');
        return parts.Length >= 4
            && int.TryParse(parts[2], out third)
            && int.TryParse(parts[3], out fourth);
    }
}
