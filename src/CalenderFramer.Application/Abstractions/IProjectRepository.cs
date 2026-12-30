using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.Abstractions;

public interface IProjectRepository
{
    bool IsPortableMode { get; }
    string StorageRootPath { get; }

    Task<DraftSaveResult> SaveDraftAsync(CalendarState state, CancellationToken cancellationToken = default);
    Task<DraftSaveResult> SaveDraftAsync(CalendarState state, bool backupPhotosToCache, CancellationToken cancellationToken = default) =>
        SaveDraftAsync(state, cancellationToken);
    Task<DraftLoadResult?> LoadDraftAsync(CancellationToken cancellationToken = default);
    Task ClearDraftAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserTemplateRecord>> ListTemplatesAsync(CancellationToken cancellationToken = default);
    Task<UserTemplateRecord> SaveTemplateAsync(string name, CalendarState state, CancellationToken cancellationToken = default);
    Task DeleteTemplateAsync(string id, CancellationToken cancellationToken = default);
}
