using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Interactivity;
using Serilog;

namespace OpdSimulator.App.Views;

/// <summary>
/// Input tab (Phase 7D): the merged home for the data upload, its preview and
/// validation banner, the stage-mismatch warning, and the distribution-fit
/// analysis. All behaviour lives in <see cref="ViewModels.InputTabViewModel"/>.
/// </summary>
public partial class InputTab : UserControl
{
    public InputTab()
    {
        InitializeComponent();
        SizeChanged += (_, e) =>
        {
            bool stacked = e.NewSize.Width < 890;
            InputColumns.ColumnDefinitions[1].Width = stacked ? new GridLength(0) : GridLength.Star;
            Grid.SetColumn(FitPanel, stacked ? 0 : 1);
            Grid.SetRow(FitPanel, stacked ? 1 : 0);
        };
    }

    private async void DownloadSampleCsv(object? sender, RoutedEventArgs args)
    {
        if (TopLevel.GetTopLevel(this) is not { } host)
            return;
        try
        {
            var file = await host.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = "sample_priority_clinic.csv",
                DefaultExtension = "csv",
                FileTypeChoices = new[] { new FilePickerFileType("CSV") { Patterns = new[] { "*.csv" } } }
            });
            if (file is null)
                return;
            await using var source = typeof(InputTab).Assembly.GetManifestResourceStream("OpdSimulator.App.SampleClinic.csv")!;
            await using var destination = await file.OpenWriteAsync();
            if (destination.CanSeek) destination.SetLength(0);
            await source.CopyToAsync(destination);
        }
        catch (Exception error)
        {
            Log.Error(error, "Could not save the sample CSV");
            if (sender is Button button)
                button.Content = "Sample CSV could not be saved — retry";
        }
    }
}
