namespace OpdSimulator.App.ViewModels;

using System.Collections.ObjectModel;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;

/// <summary>
/// Shared surface of every chart widget (D-086/A4): a title, the drawable
/// series, the X/Y axes and the empty/has-data contract that Views bind to.
/// Also centralises reduced-motion handling: when the OS prefers reduced
/// motion, series animations are disabled via the single
/// <see cref="ConfigureSeries"/> helper so every chart respects AGENTS §16.4.
/// </summary>
public abstract class ChartWidgetBase : ViewModelBase
{
    /// <summary>Whether series animations are suppressed (prefers-reduced-motion).</summary>
    public static bool ReducedMotion
    {
        get => _reducedMotion;
        set
        {
            _reducedMotion = value;
            MotionPreferenceChanged?.Invoke();
        }
    }

    private static bool _reducedMotion;
    private static event Action? MotionPreferenceChanged;

    internal static event Action? MotionPreferenceChangedInternal
    {
        add => MotionPreferenceChanged += value;
        remove => MotionPreferenceChanged -= value;
    }

    /// <summary>
    /// Applies the motion preference to a series: zero animation speed when
    /// reduced motion is requested (values re-published without a tween).
    /// </summary>
    /// <param name="series">The series to configure.</param>
    protected static void ConfigureSeries(ISeries series)
    {
        if (_reducedMotion)
        {
            series.AnimationsSpeed = TimeSpan.Zero;
        }
    }

    /// <summary>Gets the chart title shown above the plot.</summary>
    public string Title { get; }

    /// <summary>Gets the drawable series (columns and/or lines).</summary>
    public ObservableCollection<ISeries> Series { get; }

    /// <summary>Gets the X axis (category labels or a time axis).</summary>
    public ObservableCollection<Axis> XAxes { get; }

    /// <summary>Gets the Y axis.</summary>
    public ObservableCollection<Axis> YAxes { get; }

    /// <summary>Gets whether the chart has anything to draw.</summary>
    public bool HasData { get; }

    /// <summary>Gets the inverse of <see cref="HasData"/>, for the empty placeholder.</summary>
    public bool ShowEmpty => !HasData;

    /// <summary>Creates the widget state.</summary>
    protected ChartWidgetBase(bool hasData, string title, IEnumerable<ISeries> series, IEnumerable<Axis> xAxes, IEnumerable<Axis> yAxes)
    {
        HasData = hasData;
        Title = title;
        Series = new ObservableCollection<ISeries>(series);
        XAxes = new ObservableCollection<Axis>(xAxes);
        YAxes = new ObservableCollection<Axis>(yAxes);
    }
}