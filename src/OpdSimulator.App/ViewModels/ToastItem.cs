using System;
using System.Windows.Input;

namespace OpdSimulator.App.ViewModels;

/// <summary>
/// A single toast notification displayed by <see cref="Controls.ThemedToast"/>.
/// Severity drives the theme colours and icon; Messages are the user-facing text.
/// An optional action turns the toast into an undo affordance (FR-UI-13): the
/// action button runs <see cref="ActionCommand"/> and then dismisses the toast.
/// </summary>
public sealed record ToastItem(
    string Severity,
    string Message,
    DateTimeOffset Timestamp = default,
    string? ActionLabel = null,
    ICommand? ActionCommand = null)
{
    /// <summary>Creates an info toast timestamped now.</summary>
    public static ToastItem Info(string message)
        => new("info", message, DateTimeOffset.Now);

    /// <summary>Creates a success toast timestamped now.</summary>
    public static ToastItem Success(string message)
        => new("success", message, DateTimeOffset.Now);

    /// <summary>Creates a warning toast timestamped now.</summary>
    public static ToastItem Warning(string message)
        => new("warning", message, DateTimeOffset.Now);

    /// <summary>Creates an error toast timestamped now.</summary>
    public static ToastItem Error(string message)
        => new("error", message, DateTimeOffset.Now);

    /// <summary>Creates an info toast carrying one action button (FR-UI-13 Undo).</summary>
    /// <param name="message">The toast body.</param>
    /// <param name="actionLabel">Visible and accessible button label, e.g. "Undo".</param>
    /// <param name="actionCommand">Command the button executes before the toast closes.</param>
    public static ToastItem WithAction(string message, string actionLabel, ICommand actionCommand)
        => new("info", message, DateTimeOffset.Now, actionLabel, actionCommand);
}
