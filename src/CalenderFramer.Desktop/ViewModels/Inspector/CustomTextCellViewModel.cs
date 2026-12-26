using CommunityToolkit.Mvvm.ComponentModel;

namespace CalenderFramer.Desktop.ViewModels.Inspector;

public sealed partial class CustomTextCellViewModel : ObservableObject
{
    private readonly Action _onBeginEdit;
    private readonly Action<int, string> _onLiveChanged;
    private readonly Action _onCommitEdit;
    private bool _syncing;
    private bool _editing;

    public int Index { get; }
    public string HeaderLabel { get; }
    public int MaxLength { get; }

    [ObservableProperty]
    private string _text;

    public CustomTextCellViewModel(
        int index,
        string headerLabel,
        int maxLength,
        string initialText,
        Action onBeginEdit,
        Action<int, string> onLiveChanged,
        Action onCommitEdit)
    {
        Index = index;
        HeaderLabel = headerLabel;
        MaxLength = maxLength;
        _text = initialText;
        _onBeginEdit = onBeginEdit;
        _onLiveChanged = onLiveChanged;
        _onCommitEdit = onCommitEdit;
    }

    partial void OnTextChanged(string value)
    {
        if (_syncing)
        {
            return;
        }

        if (!_editing)
        {
            _editing = true;
            _onBeginEdit();
        }

        _onLiveChanged(Index, value ?? string.Empty);
    }

    public void SyncText(string value)
    {
        if (string.Equals(Text, value, StringComparison.Ordinal))
        {
            return;
        }

        _syncing = true;
        try
        {
            Text = value;
        }
        finally
        {
            _syncing = false;
        }
    }

    public void BeginEdit()
    {
        if (!_editing)
        {
            _editing = true;
            _onBeginEdit();
        }
    }

    public void CommitEdit()
    {
        if (!_editing)
        {
            return;
        }

        _editing = false;
        _onCommitEdit();
    }
}
