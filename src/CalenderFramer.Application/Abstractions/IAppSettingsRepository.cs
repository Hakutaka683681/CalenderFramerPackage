using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.Abstractions;

/// <summary>
/// アプリ環境設定および前回終了時 UI 状態の永続化契約。
/// </summary>
public interface IAppSettingsRepository
{
    Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}
