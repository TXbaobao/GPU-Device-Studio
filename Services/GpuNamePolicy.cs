using System.IO;
using System.Text.RegularExpressions;
using GpuManager.Models;

namespace GpuManager.Services;

/// <summary>名称校验、INF 前缀处理、品牌识别与预设型号。纯逻辑，无系统依赖。</summary>
public static class GpuNamePolicy
{
    public const int MaxLength = 64;

    private static readonly Regex InfPrefixRegexInstance = new(
        @"^@[^,;]*,[^;]*;", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly string[] OfficialKeywords =
    {
        "NVIDIA", "GeForce", "RTX", "GTX",
        "AMD", "Radeon", "RX",
        "Intel", "Arc", "Iris", "UHD"
    };

    private static readonly string[] VirtualMarkers =
    {
        "OrayIdd", "Microsoft Basic Display", "Virtual Display", "Parsec",
        "Mirror Driver", "Dummynet", "Indirect Display"
    };

    /// <summary>预设型号：与参考项目能力等价，按品牌分组展示。</summary>
    public static readonly IReadOnlyList<PresetItem> Presets = new[]
    {
        new PresetItem(GpuBrand.Amd, "AMD Radeon RX 550"),
        new PresetItem(GpuBrand.Nvidia, "NVIDIA GeForce RTX 5090"),
        new PresetItem(GpuBrand.Nvidia, "NVIDIA GeForce GTX 750"),
        new PresetItem(GpuBrand.Intel, "Intel Arc A770")
    };

    public sealed record PresetItem(GpuBrand Brand, string Name);

    /// <summary>循环剥掉所有 @xxx.inf,%yyy%; 前缀，杜绝多层污染。</summary>
    public static string Clean(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "";
        }

        var value = raw.Trim();
        while (value.StartsWith("@"))
        {
            var match = InfPrefixRegexInstance.Match(value);
            if (!match.Success)
            {
                break;
            }

            value = value.Substring(match.Length).Trim();
        }

        return value;
    }

    /// <summary>
    /// 写入时只保留一层原始 INF 前缀。原始值无前缀则返回纯名称。
    /// 这样无论运行多少次都不会出现前缀叠加。
    /// </summary>
    public static string RebuildWithSinglePrefix(string? rawOriginal, string newName)
    {
        if (string.IsNullOrWhiteSpace(rawOriginal))
        {
            return newName;
        }

        var match = InfPrefixRegexInstance.Match(rawOriginal.Trim());
        return match.Success ? match.Value + newName : newName;
    }

    /// <summary>返回带具体原因的校验结果，用于界面即时反馈。</summary>
    public static bool Validate(string? name, out string reason)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            reason = "名称不能为空";
            return false;
        }

        var value = name.Trim();

        if (value.Length > MaxLength)
        {
            reason = $"最多 {MaxLength} 个字符（当前 {value.Length}）";
            return false;
        }

        if (value.Any(char.IsControl))
        {
            reason = "不能包含换行或控制字符";
            return false;
        }

        if (!value.Any(char.IsDigit))
        {
            reason = "官方型号应包含数字，例如 RTX 4090";
            return false;
        }

        if (!OfficialKeywords.Any(k => value.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0))
        {
            reason = "需包含 NVIDIA / GeForce / RTX / AMD / Radeon / RX / Intel / Arc 等官方关键词";
            return false;
        }

        reason = "名称格式有效";
        return true;
    }

    public static GpuBrand DetectBrand(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return GpuBrand.Unknown;
        }

        if (ContainsAny(name, "NVIDIA", "GeForce", "RTX", "GTX"))
        {
            return GpuBrand.Nvidia;
        }

        if (ContainsAny(name, "AMD", "Radeon", "RX"))
        {
            return GpuBrand.Amd;
        }

        if (ContainsAny(name, "Intel", "Arc", "Iris", "UHD"))
        {
            return GpuBrand.Intel;
        }

        return GpuBrand.Unknown;
    }

    public static string BrandLabel(GpuBrand brand) => brand switch
    {
        GpuBrand.Nvidia => "NVIDIA",
        GpuBrand.Amd => "AMD",
        GpuBrand.Intel => "Intel",
        _ => "未识别"
    };

    public static bool LooksVirtual(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        return VirtualMarkers.Any(m => name.IndexOf(m, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    public static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = (Clean(name).Replace(' ', '_') + "_" + DateTime.Now.HHmmss())
            .Select(c => invalid.Contains(c) ? '_' : c)
            .ToArray();
        return new string(chars);
    }

    private static string HHmmss(this DateTime value) => value.ToString("yyyyMMdd_HHmmss");

    private static bool ContainsAny(string name, params string[] keywords) =>
        keywords.Any(k => name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
}
