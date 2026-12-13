using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;

namespace DiskSteward.App.Common;

// Motion that explains a state change, and honors the Windows "show animations" setting:
// Motion.Value="{Binding X}" on a ProgressBar glides the bar to each new value (250 ms ease-out).
public static class Motion
{
    private static readonly Duration Glide = TimeSpan.FromMilliseconds(250);
    private static readonly IEasingFunction EaseOut = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 5 };

    public static readonly DependencyProperty ValueProperty = DependencyProperty.RegisterAttached(
        "Value", typeof(double), typeof(Motion), new PropertyMetadata(double.NaN, OnValueChanged));

    public static double GetValue(DependencyObject d) => (double)d.GetValue(ValueProperty);
    public static void SetValue(DependencyObject d, double value) => d.SetValue(ValueProperty, value);
    private static bool Animate => SystemParameters.ClientAreaAnimation;

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not RangeBase bar || e.NewValue is not double target) return;

        // The first value lands directly: rebuilt rows must not refill from zero every update.
        if (!Animate || double.IsNaN((double)e.OldValue))
        {
            bar.BeginAnimation(RangeBase.ValueProperty, null);
            bar.Value = target;
            return;
        }
        bar.BeginAnimation(RangeBase.ValueProperty, new DoubleAnimation(target, Glide) { EasingFunction = EaseOut });
    }
}
