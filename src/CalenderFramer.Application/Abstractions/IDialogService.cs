namespace CalenderFramer.Application.Abstractions;

public interface IDialogService
{
    Task<IReadOnlyList<string>> PickPhotoFilesAsync();
}
