using System.Collections.ObjectModel;
using System.Windows.Input;
using GpuManager.Models;
using GpuManager.Services;
using GpuManager.Services.Abstractions;

namespace GpuManager.ViewModels;

/// <summary>主窗口视图模型。所有业务动作都经命令进入，View 只负责呈现。</summary>
public sealed class MainViewModel : ViewModelBase
{
    private readonly IGpuDiscoveryService _discovery;
    private readonly IGpuNameService _names;
    private readonly IBackupStore _backups;
    private readonly IStateStore _state;
    private readonly IThemeService _theme;
    private readonly IDialogService _dialogs;
    private readonly ISystemActionService _system;

    private AppState _appState = new();
    private GpuDevice? _selectedDevice;
    private string _newName = "";
    private string _validationMessage = "";
    private bool _isNameValid;
    private bool _isBusy;
    private string _statusMessage = "就绪";
    private bool _isCompact;
    private bool _showBackups;
    private bool _isAdministrator;
    private AppTheme _themeSelection = AppTheme.System;

    public MainViewModel(
        IGpuDiscoveryService discovery,
        IGpuNameService names,
        IBackupStore backups,
        IStateStore state,
        IThemeService theme,
        IDialogService dialogs,
        ISystemActionService system)
    {
        _discovery = discovery;
        _names = names;
        _backups = backups;
        _state = state;
        _theme = theme;
        _dialogs = dialogs;
        _system = system;

        RefreshCommand = new RelayCommand(_ => RefreshAsync(), _ => !IsBusy);
        ApplyCommand = new RelayCommand(_ => ApplyAsync(), _ => !IsBusy && SelectedDevice is not null && IsNameValid);
        RestoreCommand = new RelayCommand(_ => RestoreAsync(), _ => !IsBusy && SelectedDevice is not null);
        UsePresetCommand = new RelayCommand(p => NewName = p?.ToString() ?? "");
        CopyIdCommand = new RelayCommand(p => Copy(p?.ToString() ?? ""));
        OpenBackupFolderCommand = new RelayCommand(_ => _dialogs.OpenFolder(_backups.DirectoryPath));
        ToggleBackupsCommand = new RelayCommand(_ => ShowBackups = !ShowBackups);
        CloseBackupsCommand = new RelayCommand(_ => ShowBackups = false);
        RestoreBackupCommand = new RelayCommand(p => RestoreBackupAsync(p as BackupRecord));
        SetThemeCommand = new RelayCommand(p => ApplyThemeSelection(p?.ToString() ?? "System"));
        RestartCommand = new RelayCommand(_ => RestartAsync(), _ => !IsBusy);
    }

    public ObservableCollection<GpuDevice> Devices { get; } = new();
    public ObservableCollection<BackupRecord> Backups { get; } = new();

    /// <summary>扁平预设列表，用于 2×2 紧凑网格。</summary>
    public IReadOnlyList<GpuNamePolicy.PresetItem> AllPresets { get; } = GpuNamePolicy.Presets;

    public IReadOnlyList<PresetGroup> PresetGroups { get; } = new[]
    {
        new PresetGroup("NVIDIA", "NvidiaBrush", GpuNamePolicy.Presets.Where(p => p.Brand == GpuBrand.Nvidia).ToList()),
        new PresetGroup("AMD", "AmdBrush", GpuNamePolicy.Presets.Where(p => p.Brand == GpuBrand.Amd).ToList()),
        new PresetGroup("Intel", "IntelBrush", GpuNamePolicy.Presets.Where(p => p.Brand == GpuBrand.Intel).ToList())
    };

    public ICommand RefreshCommand { get; }
    public ICommand ApplyCommand { get; }
    public ICommand RestoreCommand { get; }
    public ICommand UsePresetCommand { get; }
    public ICommand CopyIdCommand { get; }
    public ICommand OpenBackupFolderCommand { get; }
    public ICommand ToggleBackupsCommand { get; }
    public ICommand CloseBackupsCommand { get; }
    public ICommand RestoreBackupCommand { get; }
    public ICommand SetThemeCommand { get; }
    public ICommand RestartCommand { get; }

    public GpuDevice? SelectedDevice
    {
        get => _selectedDevice;
        set
        {
            if (!Set(ref _selectedDevice, value))
            {
                return;
            }

            NewName = value?.DisplayName ?? "";
            LoadBackups();
            OnPropertyChanged(nameof(SelectedBrandLabel));
        }
    }

    public string SelectedBrandLabel =>
        SelectedDevice is null ? "等待选择设备" : GpuNamePolicy.BrandLabel(SelectedDevice.Brand);

    public string NewName
    {
        get => _newName;
        set
        {
            if (Set(ref _newName, value))
            {
                ValidateName();
                RaiseCommands();
            }
        }
    }

    public string ValidationMessage
    {
        get => _validationMessage;
        private set => Set(ref _validationMessage, value);
    }

    public bool IsNameValid
    {
        get => _isNameValid;
        private set => Set(ref _isNameValid, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (Set(ref _isBusy, value))
            {
                RaiseCommands();
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => Set(ref _statusMessage, value);
    }

    public bool IsCompact
    {
        get => _isCompact;
        set
        {
            if (Set(ref _isCompact, value))
            {
                OnPropertyChanged(nameof(DeviceColumnWidth));
            }
        }
    }

    /// <summary>窄窗口时收起设备列，详情区独占宽度。</summary>
    public System.Windows.GridLength DeviceColumnWidth => new(IsCompact ? 0 : 300);

    public bool ShowBackups
    {
        get => _showBackups;
        set => Set(ref _showBackups, value);
    }

    public bool IsAdministrator
    {
        get => _isAdministrator;
        private set => Set(ref _isAdministrator, value);
    }

    public AppTheme ThemeSelection
    {
        get => _themeSelection;
        set
        {
            if (Set(ref _themeSelection, value))
            {
                _theme.SetOverride(value);
            }
        }
    }

    public string VersionLabel => "v1.0 · 现代版";

    /// <summary>启动时加载偏好、检测权限并扫描设备。</summary>
    public async Task InitializeAsync()
    {
        _appState = _state.Load();
        IsAdministrator = _names.IsAdministrator();

        _themeSelection = _theme.Current;
        OnPropertyChanged(nameof(ThemeSelection));

        _theme.Apply();

        if (!IsAdministrator)
        {
            _dialogs.Notify("当前不是管理员权限，修改将被系统拒绝", false);
        }

        await RefreshAsync();
    }

    private void ValidateName()
    {
        IsNameValid = GpuNamePolicy.Validate(NewName, out var reason);
        ValidationMessage = IsNameValid
            ? $"✓ {reason}（{NewName.Trim().Length}/{GpuNamePolicy.MaxLength}）"
            : reason;
    }

    private async Task RefreshAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        StatusMessage = "正在扫描显卡…";

        try
        {
            var previousId = SelectedDevice?.InstanceId;
            var devices = await Task.Run(() => _discovery.Scan().ToList());
            await Task.Run(() =>
            {
                foreach (var device in devices)
                {
                    _names.LoadHardwareInfo(device);
                }
            });

            foreach (var device in devices)
            {
                if (_appState.Devices.TryGetValue(device.InstanceId, out var saved) &&
                    !string.IsNullOrWhiteSpace(saved.ModifiedName))
                {
                    device.DisplayName = saved.ModifiedName;
                    device.ModifiedName = saved.ModifiedName;
                    device.IsModified = true;
                    device.Brand = GpuNamePolicy.DetectBrand(saved.ModifiedName);
                }
            }

            Devices.Clear();
            foreach (var device in devices)
            {
                Devices.Add(device);
            }

            SelectedDevice = Devices.FirstOrDefault(d => d.InstanceId == previousId)
                             ?? Devices.FirstOrDefault();

            StatusMessage = devices.Count == 0
                ? "未检测到显卡"
                : $"已检测到 {devices.Count} 块显卡 · 权限{(IsAdministrator ? "正常" : "不足")}";
        }
        catch (Exception ex)
        {
            StatusMessage = "扫描失败";
            _dialogs.Notify("扫描失败：" + ex.Message, false);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ApplyAsync()
    {
        var device = SelectedDevice;
        if (device is null)
        {
            return;
        }

        var newName = NewName.Trim();
        if (!GpuNamePolicy.Validate(newName, out var reason))
        {
            _dialogs.Notify(reason, false);
            return;
        }

        if (string.Equals(newName, device.DisplayName, StringComparison.OrdinalIgnoreCase))
        {
            _dialogs.Notify("名称没有变化，无需修改", false);
            return;
        }

        var newBrand = GpuNamePolicy.DetectBrand(newName);
        if (device.Brand != GpuBrand.Unknown && newBrand != GpuBrand.Unknown && device.Brand != newBrand)
        {
            var brandOk = await _dialogs.ConfirmAsync(
                "品牌不一致",
                "硬件品牌与新名称不一致",
                $"当前设备：{GpuNamePolicy.BrandLabel(device.Brand)}\n新名称：{GpuNamePolicy.BrandLabel(newBrand)}\n\n可能导致驱动面板或游戏识别异常。",
                "仍然修改",
                danger: true);
            if (!brandOk)
            {
                return;
            }
        }

        var confirmed = await _dialogs.ConfirmAsync(
            "确认修改",
            $"{device.DisplayName} → {newName}",
            "修改前会自动创建完整备份。修改后需注销或重启电脑才能生效。",
            "确认修改",
            danger: false);
        if (!confirmed)
        {
            StatusMessage = "已取消修改";
            return;
        }

        IsBusy = true;
        StatusMessage = "正在写入注册表…";

        try
        {
            await Task.Run(() =>
            {
                var backup = _backups.Create(device);
                _names.Apply(device, newName, backup);
                _appState.Devices[device.InstanceId] = new DeviceState
                {
                    ModifiedName = newName,
                    BackupId = backup.Id,
                    ModifiedAt = DateTimeOffset.Now
                };
                _state.Save(_appState);
            });

            device.Brand = newBrand;
            OnPropertyChanged(nameof(SelectedBrandLabel));
            LoadBackups();
            StatusMessage = "修改成功，请注销或重启后生效";
            _dialogs.Notify("修改成功 · 重启后生效", true);
        }
        catch (Exception ex)
        {
            StatusMessage = "修改失败";
            _dialogs.Notify(ex.Message, false);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RestoreAsync()
    {
        var device = SelectedDevice;
        if (device is null)
        {
            return;
        }

        BackupRecord? backup = null;
        if (_appState.Devices.TryGetValue(device.InstanceId, out var saved))
        {
            backup = _backups.GetById(saved.BackupId);
        }

        backup ??= _backups.ListForDevice(device.InstanceId).FirstOrDefault();
        if (backup is null)
        {
            _dialogs.Notify("没有找到该设备的备份，无法恢复", false);
            return;
        }

        await RestoreWithBackupAsync(device, backup);
    }

    private async Task RestoreBackupAsync(BackupRecord? backup)
    {
        var device = SelectedDevice;
        if (device is null || backup is null)
        {
            return;
        }

        await RestoreWithBackupAsync(device, backup);
    }

    private async Task RestoreWithBackupAsync(GpuDevice device, BackupRecord backup)
    {
        var confirmed = await _dialogs.ConfirmAsync(
            "恢复原始名称",
            $"{device.DisplayName} → {GpuNamePolicy.Clean(backup.EnumDeviceDescRaw)}",
            "将按备份中的原始注册表值写回，包括原始 INF 引用前缀。\n恢复后需注销或重启电脑。",
            "确认恢复",
            danger: true);
        if (!confirmed)
        {
            StatusMessage = "已取消恢复";
            return;
        }

        IsBusy = true;
        StatusMessage = "正在恢复…";

        try
        {
            await Task.Run(() =>
            {
                _names.Restore(device, backup);
                _appState.Devices.Remove(device.InstanceId);
                _state.Save(_appState);
            });

            NewName = device.DisplayName;
            device.Brand = GpuNamePolicy.DetectBrand(device.DisplayName);
            OnPropertyChanged(nameof(SelectedBrandLabel));
            LoadBackups();
            StatusMessage = "已恢复原始名称，请注销或重启";
            _dialogs.Notify("已恢复原始名称", true);
        }
        catch (Exception ex)
        {
            StatusMessage = "恢复失败";
            _dialogs.Notify(ex.Message, false);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void LoadBackups()
    {
        Backups.Clear();
        if (SelectedDevice is null)
        {
            return;
        }

        foreach (var backup in _backups.ListForDevice(SelectedDevice.InstanceId))
        {
            Backups.Add(backup);
        }
    }

    private async Task RestartAsync()
    {
        var ok = await _dialogs.ConfirmAsync(
            "重启计算机",
            "立即重启并让显卡名称生效？",
            "将关闭所有程序并重启电脑，未保存的工作会丢失。\n重启后显卡显示名称生效。",
            "确认重启", danger: true);
        if (!ok) { StatusMessage = "已取消重启"; return; }
        _system.Restart();
    }

    private void ApplyThemeSelection(string value)
    {
        if (Enum.TryParse<AppTheme>(value, ignoreCase: true, out var theme))
        {
            ThemeSelection = theme;
        }
    }

    private void Copy(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        try
        {
            System.Windows.Clipboard.SetText(text);
            _dialogs.Notify("已复制到剪贴板", true);
        }
        catch (Exception ex)
        {
            _dialogs.Notify("复制失败：" + ex.Message, false);
        }
    }

    private void RaiseCommands()
    {
        (RefreshCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (ApplyCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (RestoreCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (RestartCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }

    public sealed class PresetGroup
    {
        public PresetGroup(string label, string brushKey, IReadOnlyList<GpuNamePolicy.PresetItem> items)
        {
            Label = label;
            BrushKey = brushKey;
            Items = items;
        }

        public string Label { get; }
        public string BrushKey { get; }
        public IReadOnlyList<GpuNamePolicy.PresetItem> Items { get; }
    }
}
