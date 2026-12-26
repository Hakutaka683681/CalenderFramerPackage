using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace CalenderFramer.Desktop.Controls;

/// <summary>
/// Slider のドラッグ開始・終了およびキーボード操作完了を Undo トランザクション境界へ結合するヘルパー。
/// </summary>
public static class SliderTransactionBinder
{
    public static void Bind(Slider slider, Action onBegin, Action onCommit)
    {
        slider.AddHandler(
            InputElement.PointerPressedEvent,
            (_, _) => onBegin(),
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
            handledEventsToo: true);

        slider.AddHandler(
            InputElement.PointerReleasedEvent,
            (_, _) => onCommit(),
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
            handledEventsToo: true);

        slider.AddHandler(
            InputElement.PointerCaptureLostEvent,
            (_, _) => onCommit(),
            RoutingStrategies.Bubble,
            handledEventsToo: true);

        slider.AddHandler(
            InputElement.KeyUpEvent,
            (_, e) =>
            {
                if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End)
                {
                    onCommit();
                }
            },
            RoutingStrategies.Bubble,
            handledEventsToo: true);

        slider.AddHandler(
            InputElement.LostFocusEvent,
            (_, _) => onCommit(),
            RoutingStrategies.Bubble,
            handledEventsToo: true);
    }
}
