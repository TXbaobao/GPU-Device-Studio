using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using GpuManager.Models;
using GpuManager.Services.Abstractions;

namespace GpuManager.Services;

/// <summary>状态持久化。原子写入，避免异常中断导致配置文件半截损坏。</summary>
public sealed class StateStore : IStateStore
{
    private static readonly DataContractJsonSerializer Serializer = new(typeof(AppState));

    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GpuManager", "state.json");

    public AppState Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return new AppState();
            }

            using (var stream = File.OpenRead(_path))
            {
                return Serializer.ReadObject(stream) as AppState ?? new AppState();
            }
        }
        catch
        {
            return new AppState();
        }
    }

    public void Save(AppState state)
    {
        var directory = Path.GetDirectoryName(_path);
        Directory.CreateDirectory(directory);

        var temp = _path + ".tmp";
        using (var stream = File.Create(temp))
        {
            Serializer.WriteObject(stream, state);
        }

        if (File.Exists(_path))
        {
            File.Delete(_path);
        }

        File.Move(temp, _path);
    }
}
