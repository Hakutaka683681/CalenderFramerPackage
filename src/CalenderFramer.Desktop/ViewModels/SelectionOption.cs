namespace CalenderFramer.Desktop.ViewModels;

public sealed record SelectionOption(int Value, string Label)
{
    public override string ToString() => Label;
}
