using System.Text;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Application.Services;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Export;
using CalenderFramer.Core.Models;
using CalenderFramer.Core.Serialization;
using CalenderFramer.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels.Modals;

public sealed partial class ProjectModalViewModel : ObservableObject, IDisposable
{
    private readonly CalendarStore _store;
    private readonly IProjectRepository _repository;
    private readonly AutoSaveCoordinator _autoSave;
    private readonly IDialogService _dialogService;
    private readonly ToastNotificationService _toast;
    private bool _syncingSettings;
    private bool _disposed;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _draftStatusHintText = string.Empty;

    [ObservableProperty]
    private bool _canManualRestoreDraft;

    [ObservableProperty]
    private bool _isRestoreModeAuto = true;

    [ObservableProperty]
    private bool _isRestoreModeConfirm;

    [ObservableProperty]
    private bool _isRestoreModeNew;

    [ObservableProperty]
    private bool _backupPhotosToCache = true;

    [ObservableProperty]
    private string _exportDirectoryHintText = "出力先フォルダ: 未記憶（OS 既定）";

    [ObservableProperty]
    private bool _hasLastExportDirectory;

    [ObservableProperty]
    private string _newTemplateName = string.Empty;

    [ObservableProperty]
    private string _myTemplatesCountText = "保存済みマイテンプレート (0件)";

    [ObservableProperty]
    private bool _hasNoUserTemplates = true;

    [ObservableProperty]
    private IReadOnlyList<TemplateCardItemViewModel> _userTemplates = [];

    [ObservableProperty]
    private string _builtinSectionTitle = $"4. 標準プリセットテンプレート（{BuiltinTemplates.All.Count}種同梱）";

    public IReadOnlyList<TemplateCardItemViewModel> BuiltinTemplateItems { get; }

    public ProjectModalViewModel(
        CalendarStore store,
        IProjectRepository repository,
        AutoSaveCoordinator autoSave,
        IDialogService dialogService,
        ToastNotificationService toast)
    {
        _store = store;
        _repository = repository;
        _autoSave = autoSave;
        _dialogService = dialogService;
        _toast = toast;

        BuiltinTemplateItems = BuiltinTemplates.All
            .Select(tpl => new TemplateCardItemViewModel(
                tpl.Id,
                tpl.Name,
                tpl.Description,
                isBuiltin: true,
                applyAction: () => ApplyBuiltinTemplate(tpl)))
            .ToArray();

        _autoSave.StatusChanged += OnAutoSaveStatusChanged;
    }

    private void OnAutoSaveStatusChanged()
    {
        if (_disposed || !IsOpen)
        {
            return;
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(UpdateDraftStatusHint);
    }

    private void UpdateDraftStatusHint()
    {
        var modeLabel = _repository.IsPortableMode ? "ポータブル (.\\data\\)" : "通常 (%LocalAppData%)";
        var savedLabel = _autoSave.LastDraftSavedAtUtc.HasValue
            ? $"最終保存: {AutoSaveCoordinator.FormatDateTimeShort(_autoSave.LastDraftSavedAtUtc.Value)}"
            : "保存済み下書きなし";
        DraftStatusHintText = $"{savedLabel} ・ 保存先: {modeLabel} ・ 編集後 1.2秒で自動保存します。";
        CanManualRestoreDraft = _autoSave.HasPendingDraft;

        var st = _autoSave.CurrentSettings;
        _syncingSettings = true;
        try
        {
            IsRestoreModeAuto = st.RestoreMode == StartupRestoreMode.AutoRestore;
            IsRestoreModeConfirm = st.RestoreMode == StartupRestoreMode.ConfirmBanner;
            IsRestoreModeNew = st.RestoreMode == StartupRestoreMode.AlwaysNew;
            BackupPhotosToCache = st.BackupPhotosToCache;
            HasLastExportDirectory = !string.IsNullOrWhiteSpace(st.LastExportDirectory);
            ExportDirectoryHintText = HasLastExportDirectory
                ? $"記憶中の出力先: {st.LastExportDirectory}"
                : "記憶中の出力先: 未設定（OS 既定）";
        }
        finally
        {
            _syncingSettings = false;
        }
    }

    partial void OnBackupPhotosToCacheChanged(bool value)
    {
        if (_syncingSettings)
        {
            return;
        }

        _ = _autoSave.UpdateSettingsAsync(s => s.BackupPhotosToCache = value);
    }

    [RelayCommand]
    private async Task SetRestoreModeAsync(string modeKey)
    {
        var mode = EnumWireExtensions.ParseStartupRestoreMode(modeKey);
        await _autoSave.UpdateSettingsAsync(s => s.RestoreMode = mode);
        UpdateDraftStatusHint();
        var label = mode switch
        {
            StartupRestoreMode.ConfirmBanner => "確認バナー",
            StartupRestoreMode.AlwaysNew => "常に新規起動",
            _ => "自動復元（推奨）"
        };
        _toast.Show($"起動時復元モードを「{label}」に変更しました");
    }

    [RelayCommand]
    private async Task ClearExportDirectoryAsync()
    {
        await _autoSave.UpdateSettingsAsync(s => s.LastExportDirectory = string.Empty);
        UpdateDraftStatusHint();
        _toast.Show("記憶していた出力先フォルダをクリアしました");
    }

    [RelayCommand]
    private async Task ManualRestoreDraftAsync()
    {
        if (IsBusy || !_autoSave.HasPendingDraft)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var res = await _autoSave.RestorePendingDraftAsync();
            Close();
            if (res.SkippedCount > 0)
            {
                _toast.Show($"前回の作業を復元しました（写真 {res.RestoredCount} 枚 / {res.SkippedCount} 枚欠落）", "warn");
            }
            else
            {
                _toast.Show($"前回の作業を復元しました（写真 {res.RestoredCount} 枚）");
            }
        }
        catch (Exception ex)
        {
            _toast.Show(string.IsNullOrWhiteSpace(ex.Message) ? "セッション復元に失敗しました" : ex.Message, "error");
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _autoSave.StatusChanged -= OnAutoSaveStatusChanged;
    }

    public async Task OpenAsync()
    {
        IsOpen = true;
        await RefreshAsync();
    }

    public bool Close()
    {
        IsOpen = false;
        return true;
    }

    [RelayCommand]
    private void CloseModal() => Close();

    [RelayCommand]
    private async Task SaveDraftNowAsync()
    {
        if (IsBusy)
        {
            return;
        }

        var ok = await _dialogService.ConfirmAsync(
            "保存済み下書きの削除",
            "ローカルに保存されている復元セッション（下書き・バックアップ）を削除しますか？\n※現在画面上の編集内容とマイテンプレートは保持されます。",
            confirmLabel: "削除する",
            isDanger: true);
        if (!ok)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var res = await _autoSave.SaveDraftNowAsync();
            _toast.Show($"下書きを保存しました（写真 {res.PhotoCount} 枚）");
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            _toast.Show(string.IsNullOrWhiteSpace(ex.Message) ? "下書き保存に失敗しました" : ex.Message, "error");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ClearDraftNowAsync()
    {
        if (IsBusy)
        {
            return;
        }

        var ok = await _dialogService.ConfirmAsync(
            "保存済み下書きの削除",
            "ローカルに保存されている復元セッション（下書き・バックアップ）を削除しますか？\n※現在画面上の編集内容とマイテンプレートは保持されます。",
            confirmLabel: "削除する",
            isDanger: true);
        if (!ok)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await _autoSave.ClearDraftNowAsync();
            _toast.Show("保存済み下書きを削除しました");
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            _toast.Show(string.IsNullOrWhiteSpace(ex.Message) ? "下書き削除に失敗しました" : ex.Message, "error");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ExportSettingsJsonAsync()
    {
        var periodTag = ExportFileNaming.GetPeriodFileTag(_store.State.Year, _store.State.StartMonth);
        var suggested = $"CalenderFramer_settings_{periodTag}.json";
        var path = await _dialogService.PickSaveSettingsJsonFileAsync(suggested);
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            var json = ProjectSerializer.ExportSettingsJson(_store.State);
            var tmp = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                await File.WriteAllTextAsync(tmp, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                File.Move(tmp, path, overwrite: true);
            }
            catch
            {
                if (File.Exists(tmp))
                {
                    File.Delete(tmp);
                }

                throw;
            }

            _toast.Show("設定JSONを書き出しました");
        }
        catch (Exception ex)
        {
            _toast.Show(string.IsNullOrWhiteSpace(ex.Message) ? "設定JSONの書き出しに失敗しました" : ex.Message, "error");
        }
    }

    [RelayCommand]
    private async Task ImportSettingsJsonAsync()
    {
        var path = await _dialogService.PickOpenSettingsJsonFileAsync();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            var text = await File.ReadAllTextAsync(path, Encoding.UTF8);
            _store.ApplySettingsJson(text);
            _autoSave.ResumeAfterUserReplacement();
            Close();
            _toast.Show("設定JSONを読み込んで反映しました");
        }
        catch (Exception ex)
        {
            _toast.Show(string.IsNullOrWhiteSpace(ex.Message) ? "設定JSONの読み込みに失敗しました" : ex.Message, "error");
        }
    }

    [RelayCommand]
    private async Task SaveMyTemplateAsync()
    {
        if (IsBusy)
        {
            return;
        }

        var ok = await _dialogService.ConfirmAsync(
            "保存済み下書きの削除",
            "ローカルに保存されている復元セッション（下書き・バックアップ）を削除しますか？\n※現在画面上の編集内容とマイテンプレートは保持されます。",
            confirmLabel: "削除する",
            isDanger: true);
        if (!ok)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var rec = await _repository.SaveTemplateAsync(NewTemplateName, _store.State);
            NewTemplateName = string.Empty;
            _toast.Show($"テンプレート「{rec.Name}」を保存しました");
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            _toast.Show(string.IsNullOrWhiteSpace(ex.Message) ? "テンプレート保存に失敗しました" : ex.Message, "error");
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RefreshAsync()
    {
        UpdateDraftStatusHint();

        try
        {
            var records = await _repository.ListTemplatesAsync();
            MyTemplatesCountText = $"保存済みマイテンプレート ({records.Count}件)";
            HasNoUserTemplates = records.Count == 0;
            UserTemplates = records
                .Select(rec => new TemplateCardItemViewModel(
                    rec.Id,
                    rec.Name,
                    $"{AutoSaveCoordinator.FormatDateTimeShort(rec.CreatedAtUtc)} 保存 ・ {LabelPresets.ModeSpecs[rec.Data.Mode].Label}",
                    isBuiltin: false,
                    applyAction: () => ApplyUserTemplate(rec),
                    deleteAction: () => _ = DeleteUserTemplateSafeAsync(rec.Id)))
                .ToArray();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning($"Template list load failed: {ex.Message}");
            UserTemplates = [];
            MyTemplatesCountText = "保存済みマイテンプレート (読込失敗)";
            HasNoUserTemplates = true;
        }
    }

    private async Task DeleteUserTemplateSafeAsync(string id)
    {
        try
        {
            await DeleteUserTemplateAsync(id);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning($"DeleteUserTemplateSafeAsync failed: {ex.Message}");
        }
    }

    private void ApplyUserTemplate(UserTemplateRecord rec)
    {
        _store.ApplyTemplate(rec.Data);
        _autoSave.ResumeAfterUserReplacement();
        Close();
        _toast.Show($"マイテンプレート「{rec.Name}」を適用しました");
    }

    private async Task DeleteUserTemplateAsync(string id)
    {
        try
        {
            await _repository.DeleteTemplateAsync(id);
            _toast.Show("マイテンプレートを削除しました");
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            _toast.Show(string.IsNullOrWhiteSpace(ex.Message) ? "削除に失敗しました" : ex.Message, "error");
        }
    }

    private void ApplyBuiltinTemplate(CalendarTemplateDefinition tpl)
    {
        _store.ApplyTemplate(tpl.Data);
        _autoSave.ResumeAfterUserReplacement();
        Close();
        _toast.Show($"標準テンプレート「{tpl.Name}」を適用しました");
    }
}
