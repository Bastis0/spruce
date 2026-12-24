using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Spruce.Core.Settings;

namespace Spruce.App.Settings;

/// <summary>Raised when a key combination was recorded; the handler sets <see cref="Accepted"/> to false to refuse it.</summary>
public sealed class HotkeyRecordedEventArgs(RoutedEvent routedEvent, object source, Hotkey hotkey) : RoutedEventArgs(routedEvent, source)
{
    public Hotkey Hotkey { get; } = hotkey;

    public bool Accepted { get; set; } = true;
}

/// <summary>
/// A field showing a hotkey in German. A click (or Enter/Space) starts recording ("Tastenkombination drücken …"): the next key
/// press with its modifiers is reported through <see cref="RecordedEvent"/>. A lone modifier keeps waiting, Esc cancels, Entf or
/// Rücktaste clears the hotkey, losing focus cancels. While recording every key is swallowed (also Alt combinations; Print only
/// arrives on key-up in WPF). The box never changes <see cref="Value"/> itself: the owner does, through the binding.
/// </summary>
public sealed class HotkeyBox : Control
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(Hotkey), typeof(HotkeyBox), new FrameworkPropertyMetadata(Hotkey.None, (d, _) => ((HotkeyBox)d).UpdateText()));

    private static readonly DependencyPropertyKey IsRecordingKey = DependencyProperty.RegisterReadOnly(
        nameof(IsRecording), typeof(bool), typeof(HotkeyBox), new PropertyMetadata(false, (d, _) => ((HotkeyBox)d).UpdateText()));

    public static readonly DependencyProperty IsRecordingProperty = IsRecordingKey.DependencyProperty;

    private static readonly DependencyPropertyKey DisplayTextKey = DependencyProperty.RegisterReadOnly(
        nameof(DisplayText), typeof(string), typeof(HotkeyBox), new PropertyMetadata(""));

    public static readonly DependencyProperty DisplayTextProperty = DisplayTextKey.DependencyProperty;

    private static readonly DependencyPropertyKey HintKey = DependencyProperty.RegisterReadOnly(
        nameof(Hint), typeof(string), typeof(HotkeyBox), new PropertyMetadata(null, (d, _) => ((HotkeyBox)d).UpdateText()));

    public static readonly DependencyProperty HintProperty = HintKey.DependencyProperty;

    /// <summary>A key combination was recorded (bubbles). Set <see cref="HotkeyRecordedEventArgs.Accepted"/> to false to refuse it.</summary>
    public static readonly RoutedEvent RecordedEvent = EventManager.RegisterRoutedEvent(
        nameof(Recorded), RoutingStrategy.Bubble, typeof(EventHandler<HotkeyRecordedEventArgs>), typeof(HotkeyBox));

    /// <summary>Recording started or ended (bubbles); <see cref="IsRecording"/> tells which. The window suspends the global hotkeys meanwhile.</summary>
    public static readonly RoutedEvent RecordingChangedEvent = EventManager.RegisterRoutedEvent(
        nameof(RecordingChanged), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(HotkeyBox));

    static HotkeyBox()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(HotkeyBox), new FrameworkPropertyMetadata(typeof(HotkeyBox)));
    }

    public HotkeyBox()
    {
        Unloaded += (_, _) => CancelRecording();
        UpdateText();
    }

    public event EventHandler<HotkeyRecordedEventArgs> Recorded
    {
        add => AddHandler(RecordedEvent, value);
        remove => RemoveHandler(RecordedEvent, value);
    }

    public event RoutedEventHandler RecordingChanged
    {
        add => AddHandler(RecordingChangedEvent, value);
        remove => RemoveHandler(RecordingChangedEvent, value);
    }

    public Hotkey Value
    {
        get => (Hotkey)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public bool IsRecording => (bool)GetValue(IsRecordingProperty);

    /// <summary>The text shown in the field.</summary>
    public string DisplayText => (string)GetValue(DisplayTextProperty);

    /// <summary>Note shown in place of the prompt while recording, e.g. that the pressed key cannot be used; null otherwise.</summary>
    public string? Hint => (string?)GetValue(HintProperty);

    public void StartRecording()
    {
        if (IsRecording) return;
        SetValue(HintKey, null);
        SetValue(IsRecordingKey, true);
        RaiseEvent(new RoutedEventArgs(RecordingChangedEvent, this));
    }

    /// <summary>Ends recording and keeps the old value. Safe to call when not recording.</summary>
    public void CancelRecording() => EndRecording();

    private void EndRecording()
    {
        if (!IsRecording) return;
        SetValue(IsRecordingKey, false);
        SetValue(HintKey, null);
        RaiseEvent(new RoutedEventArgs(RecordingChangedEvent, this));
    }

    private void UpdateText() =>
        SetValue(DisplayTextKey, !IsRecording ? Value.ToDisplayString() : Hint ?? "Tastenkombination drücken …");

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        StartRecording();
        e.Handled = true;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (!IsRecording)
        {
            if (e.Key is Key.Enter or Key.Space)
            {
                StartRecording();
                e.Handled = true;
            }
            return;
        }

        e.Handled = true; // nothing reaches the window while recording, not even system keys
        HandleKey(HotkeyKeyMap.Resolve(e));
    }

    /// <summary>Print produces no key-down in WPF; it only arrives on key-up.</summary>
    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        if (!IsRecording) return;
        e.Handled = true;
        if (HotkeyKeyMap.Resolve(e) == Key.Snapshot) HandleKey(Key.Snapshot);
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        CancelRecording();
    }

    private void HandleKey(Key key) => HandleKey(key, Keyboard.Modifiers);

    /// <summary>Feeds one key press (with the held modifiers) into the recording; does nothing when not recording.</summary>
    public void HandleKey(Key key, ModifierKeys modifiers)
    {
        if (!IsRecording) return;
        if (modifiers == ModifierKeys.None)
        {
            if (key == Key.Escape)
            {
                EndRecording();
                return;
            }
            if (key is Key.Delete or Key.Back)
            {
                Commit(Hotkey.None);
                return;
            }
        }

        var recorded = HotkeyKeyMap.Translate(key, modifiers);
        switch (recorded.Kind)
        {
            case RecordedKeyKind.Modifier:
                break; // keep waiting for the real key
            case RecordedKeyKind.Unsupported:
                SetValue(HintKey, "Diese Taste ist nicht möglich.");
                break;
            default:
                Commit(recorded.Hotkey);
                break;
        }
    }

    private void Commit(Hotkey hotkey)
    {
        try
        {
            RaiseEvent(new HotkeyRecordedEventArgs(RecordedEvent, this, hotkey));
        }
        finally
        {
            EndRecording();
        }
    }
}
