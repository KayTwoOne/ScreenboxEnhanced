using System;
using System.Diagnostics;
using Windows.UI.Xaml.Media;

namespace Screenbox.Helpers;

/// <summary>
/// Moves a number to a new value over a short time, for things a storyboard cannot reach, such as a corner radius or
/// a shape.
/// With motion off it changes at once.
/// </summary>
/// <param name="apply">Called on the UI thread with each value.</param>
/// <param name="milliseconds">How long a move takes.</param>
internal sealed class ValueTween(Action<double> apply, double milliseconds = 200)
{
    private readonly TimeSpan _duration = TimeSpan.FromMilliseconds(milliseconds);

    private readonly Stopwatch _clock = new();
    private double _from;
    private double _to = double.NaN;

    /// <summary>Gets the value now.</summary>
    public double Value { get; private set; }

    /// <summary>Gets a value that indicates whether a move is under way.</summary>
    public bool IsMoving => _clock.IsRunning;

    public void MoveTo(double value, bool animate)
    {
        animate &= MotionHelper.IsMotionAllowed;
        if (value == _to && (animate || Value == _to)) return;

        CompositionTarget.Rendering -= OnRendering;
        _from = Value;
        _to = value;
        if (animate)
        {
            _clock.Restart();
            CompositionTarget.Rendering += OnRendering;
        }
        else
        {
            _clock.Stop();
            Value = value;
            apply(value);
        }
    }

    private void OnRendering(object? sender, object e)
    {
        double progress = Math.Min(1, _clock.Elapsed / _duration);
        if (progress >= 1)
        {
            CompositionTarget.Rendering -= OnRendering;
            _clock.Stop();
        }

        Value = progress >= 1 ? _to : _from + ((_to - _from) * (1 - Math.Pow(1 - progress, 3)));
        apply(Value);
    }
}
