using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Interactivity;
using Serilog;
using Avalonia.VisualTree;

namespace OpdSimulator.App.Views;

/// <summary>
/// Phase-5 results panel surface. Owns no simulation logic: it only reveals
/// the widget-visibility picker while its toggle is checked; the view model
/// drives everything else.
/// </summary>
public partial class ResultsPanel : UserControl
{
    /// <summary>Unsubscribe target for the results view model.</summary>
    private ViewModels.ResultsPanelViewModel? _results;

    /// <summary>Connects the results surface and keeps the last trace row reachable.</summary>
    public ResultsPanel()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        ResultsScroller.PropertyChanged += OnScrollGeometryChanged;
    }

    private void OnScrollGeometryChanged(object? sender, Avalonia.AvaloniaPropertyChangedEventArgs args)
    {
        // Wrapped trace rows can be taller than the virtual panel estimated.
        // Follow that correction only if the user reached the previous end.
        if (args.Property != ScrollViewer.ExtentProperty || args.OldValue is not Avalonia.Size previous)
        {
            return;
        }

        var viewer = ResultsScroller;
        double oldEnd = previous.Height - viewer.Viewport.Height;
        if (oldEnd > 0 && viewer.Extent.Height > previous.Height &&
            Math.Abs(viewer.Offset.Y - oldEnd) < 0.5)
        {
            viewer.Offset = new Avalonia.Vector(viewer.Offset.X, viewer.Extent.Height - viewer.Viewport.Height);
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_results is not null)
        {
            _results.CalculationsRequested -= OnCalculationsRequested;
        }

        // The view model announces the request; opening the window is the view's
        // job, the same split every other dialog in this app uses.
        _results = DataContext as ViewModels.ResultsPanelViewModel;
        if (_results is not null)
        {
            _results.CalculationsRequested += OnCalculationsRequested;
        }
    }

    /// <summary>
    /// Opens the calculations dialog (Phase 8M, D-164, FR-UI-29; re-laid-out in
    /// Phase 8N, D-165). The body arrives as structured
    /// <see cref="Services.CalculationRow"/> items so the dialog can widen the label
    /// column and wrap the value column, and the dialog's own Copy button puts the
    /// flat text on the clipboard.
    /// </summary>
    /// <remarks>
    /// D-166: nothing here sets Width, MinWidth or MaxWidth. Those live in
    /// CalculationsDialog.axaml. A call site that overrides them is how the Phase 8M
    /// screenshot test ended up rendering a dialog no user could see.
    /// </remarks>
    private async void OnCalculationsRequested(object? sender, EventArgs e)
    {
        if (_results is null)
        {
            return;
        }

        var dialog = new Controls.CalculationsDialog
        {
            Title = "Calculations",
            Run = _results.ReportResult,
            Rows = _results.CalculationsRows,
            CopyText = _results.CalculationsText,
        };

        var owner = this.GetVisualRoot() as Window;
        if (owner is not null)
        {
            await dialog.ShowDialog(owner);
        }
        else
        {
            dialog.Show();
        }
    }

    private async void ExportPdf(object? sender, RoutedEventArgs args)
    {
        if (_results?.ReportResult is not { } result || TopLevel.GetTopLevel(this) is not Window owner)
            return;
        // Capture the same run before opening any asynchronous picker.
        var rows = _results.CalculationsRows.ToArray();
        var traceEvents = _results.ReportTraceEvents;
        var include = new CheckBox { IsChecked = true, Content = "Include all patient records and event details", Margin = new Avalonia.Thickness(12) };
        var confirm = new Button { Content = "Choose destination", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right, Margin = new Avalonia.Thickness(12) };
        var dialog = new Window { Title = "Export simulation report", Width = 480, Height = 210, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var panel = new StackPanel();
        panel.Children.Add(include);
        panel.Children.Add(new TextBlock
        {
            Text = "Uncheck for summary results, charts and calculations only. Detailed exports also include timelines, random draws and the event log.",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            Margin = new Avalonia.Thickness(16, 0, 16, 4)
        });
        panel.Children.Add(confirm);
        dialog.Content = panel;
        confirm.Click += (_, _) => dialog.Close(true);
        try
        {
            if (!await dialog.ShowDialog<bool>(owner))
                return;
            var destination = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = "OPD-simulation-report.pdf",
                DefaultExtension = "pdf",
                FileTypeChoices = new[] { new FilePickerFileType("PDF report") { Patterns = new[] { "*.pdf" } } }
            });
            if (destination is null)
                return;
            await using var stream = await destination.OpenWriteAsync();
            if (stream.CanSeek) stream.SetLength(0);
            bool fullAppendix = include.IsChecked == true;
            if (sender is Button exportButton)
            {
                exportButton.IsEnabled = false;
                exportButton.Content = "Exporting…";
            }
            await Task.Run(() =>
            {
                var trace = fullAppendix ? ViewModels.ResultsPanelViewModel.BuildTraceRows(traceEvents) : Array.Empty<ViewModels.TraceRow>();
                Services.SimulationPdfReport.Write(stream, result, rows, trace, fullAppendix);
            });
            if (sender is Button completedButton)
                completedButton.Content = "Export PDF Report";
        }
        catch (Exception error)
        {
            Log.Error(error, "PDF export failed");
            if (sender is Button button)
                button.Content = "Export failed. Retry";
        }
        finally
        {
            if (sender is Button button)
                button.IsEnabled = true;
        }
    }

    private void OnCustomiseToggled(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => WidgetPicker!.IsVisible = CustomiseToggle?.IsChecked == true;
}