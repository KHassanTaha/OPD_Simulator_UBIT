using Avalonia.Controls;
using OpdSimulator.App.ViewModels;

namespace OpdSimulator.App.Views;

public partial class TheoryTab : UserControl
{
    public TheoryTab()
    {
        InitializeComponent();
        SizeChanged += (_, e) =>
        {
            var left = TheorySplit.ColumnDefinitions[0];
            left.MinWidth = 240;
            left.MaxWidth = Math.Max(240, e.NewSize.Width - 294);
        };

        LambdaField.FieldLostFocus += (_, _) => ViewModel?.ValidateField("lambda");
        MuField.FieldLostFocus += (_, _) => ViewModel?.ValidateField("mu");
        ArrivalVariabilityField.FieldLostFocus += (_, _) => ViewModel?.ValidateField("arrival");
        ServiceVariabilityField.FieldLostFocus += (_, _) => ViewModel?.ValidateField("service");
    }

    private TheoryTabViewModel? ViewModel => DataContext as TheoryTabViewModel;
}
