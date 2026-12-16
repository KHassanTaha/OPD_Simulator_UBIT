using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace OpdSimulator.App.Controls;

/// <summary>
/// A circular "?" glyph that shows a tooltip (≤120 chars, AGENTS §16.2).
/// The long-form rationale lives in the on-top guide section named by
/// <see cref="HelpAnchor"/> so clicking a future guide link can deep-link.
/// </summary>
public partial class InfoIcon : UserControl
{
    /// <summary>
    /// Raised when the icon is clicked, carrying the guide anchor it points at.
    /// Bubbles to the panel so one handler can open the guide for every field.
    /// </summary>
    public static readonly RoutedEvent<HelpRequestedEventArgs> HelpRequestedEvent =
        RoutedEvent.Register<InfoIcon, HelpRequestedEventArgs>(
            nameof(HelpRequested), RoutingStrategies.Bubble);

    public InfoIcon()
    {
        InitializeComponent();
        Cursor = new Cursor(StandardCursorType.Hand);
        PointerReleased += (_, e) =>
        {
            RaiseEvent(new HelpRequestedEventArgs(HelpAnchor));
            e.Handled = true;
        };
    }

    /// <summary>Raised when the icon is clicked; the anchor names the guide section.</summary>
    public event EventHandler<HelpRequestedEventArgs>? HelpRequested
    {
        add => AddHandler(HelpRequestedEvent, value);
        remove => RemoveHandler(HelpRequestedEvent, value);
    }

    /// <summary>The short tooltip text shown on hover.</summary>
    public static readonly StyledProperty<string> HelpTextProperty =
        AvaloniaProperty.Register<InfoIcon, string>(nameof(HelpText));

    /// <summary>The tooltip text (≤120 chars) shown on hover.</summary>
    public string HelpText
    {
        get => GetValue(HelpTextProperty);
        set => SetValue(HelpTextProperty, value);
    }

    /// <summary>Guide section anchor this icon deep-links to (e.g. "arrival-rate").</summary>
    public static readonly StyledProperty<string> HelpAnchorProperty =
        AvaloniaProperty.Register<InfoIcon, string>(nameof(HelpAnchor));

    /// <summary>Guide section anchor this icon deep-links to (Phase 6 guide).</summary>
    public string HelpAnchor
    {
        get => GetValue(HelpAnchorProperty);
        set => SetValue(HelpAnchorProperty, value);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == HelpTextProperty || change.Property == HelpAnchorProperty)
        {
            ToolTip.SetTip(this, HelpText);
            AutomationProperties.SetName(this, $"Help: {(string.IsNullOrEmpty(HelpAnchor) ? "general" : HelpAnchor)}");
        }
    }
}

/// <summary>Carries the guide anchor of the clicked "?" icon.</summary>
public sealed class HelpRequestedEventArgs : RoutedEventArgs
{
    /// <summary>Creates the event args.</summary>
    /// <param name="anchor">Guide section anchor (may be empty).</param>
    public HelpRequestedEventArgs(string? anchor)
        : base(InfoIcon.HelpRequestedEvent)
    {
        Anchor = anchor ?? string.Empty;
    }

    /// <summary>The guide anchor the clicked icon points at.</summary>
    public string Anchor { get; }
}
