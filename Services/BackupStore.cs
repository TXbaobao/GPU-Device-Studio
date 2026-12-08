using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using GpuManager.Models;
using GpuManager.Services.Abstractions;

namespace GpuManager.Services;

/// <summary>JSON 文件备份：保留每次修改前的原始字符串，支持多设备、多历史版本。</summary>
public sealed class BackupStore : IBackupStore
{
    private static readonly DataContractJsonSerializer Serializer = new(typeof(BackupRecord));

    /// <summary>无 BOM：DataContractJsonSerializer 遇到 UTF-8 BOM 会抛“意外字符”，导致备份读不出来。</summary>
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly string _directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GpuManager", "Backups");

    private const int MaxBackups = 30;

    public string DirectoryPath => _directory;

    public BackupRecord Create(GpuDevice device)
    {
        Directory.CreateDirectory(_directory);

        var record = new BackupRecord
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 12),
            DeviceKey = device.InstanceId,
            HardwareId = device.HardwareId,
            DisplayName = device.DisplayName,
            EnumKeyPath = device.EnumKeyPath,
            EnumDeviceDescRaw = device.RawDeviceDesc,
            ClassKeyPath = device.ClassKeyPath,
            ClassDriverDescRaw = device.RawClassDriverDesc,
            FriendlyNameRaw = device.RawFriendlyName,
            CreatedAt = DateTimeOffset.Now
        };

        record.FilePath = Path.Combine(
            _directory,
            GpuNamePolicy.SafeFileName(record.DisplayName) + "_" + record.Id + ".json");

        File.WriteAllText(record.FilePath, Serialize(record), Utf8NoBom);
        Prune();
        return record;
    }

    public IReadOnlyList<BackupRecord> ListForDevice(string deviceKey)
    {
        if (!Directory.Exists(_directory))
        {
            return Array.Empty<BackupRecord>();
        }

        return Directory.GetFiles(_directory, "*.json")
            .Select(Read)
            .Where(r => r != null && string.Equals(r.DeviceKey, deviceKey, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.CreatedAt)
            .ToList();
    }

    public BackupRecord GetById(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || !Directory.Exists(_directory))
        {
            return null;
        }

        return Directory.GetFiles(_directory, "*.json")
            .Select(Read)
            .FirstOrDefault(r => r != null &&
                string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    public void Delete(string id)
    {
        var record = GetById(id);
        if (record != null && File.Exists(record.FilePath))
        {
            File.Delete(record.FilePath);
        }
    }

    private static string Serialize(BackupRecord record)
    {
        using (var stream = new MemoryStream())
        {
            Serializer.WriteObject(stream, record);
            return Encoding.UTF8.GetString(stream.ToArray());
        }
    }

    private BackupRecord Read(string path)
    {
        try
        {
            var bytes = File.ReadAllBytes(path);

            // 兼容历史文件：跳过 UTF-8 BOM（否则反序列化直接失败，备份列表会变空）
            var offset = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;

            using (var stream = new MemoryStream(bytes, offset, bytes.Length - offset))
            {
                var record = Serializer.ReadObject(stream) as BackupRecord;
                if (record != null)
                {
                    record.FilePath = path;
                }

                return record;
            }
        }
        catch
        {
            return null;
        }
    }

    private void Prune()
    {
        var files = Directory.GetFiles(_directory, "*.json");
        if (files.Length <= MaxBackups)
        {
            return;
        }

        foreach (var file in files
                     .OrderByDescending(File.GetLastWriteTimeUtc)
                     .Skip(MaxBackups))
        {
            try
            {
                File.Delete(file);
            }
            catch
            {
                // 清理失败不影响主流程。
            }
        }
    }
}
