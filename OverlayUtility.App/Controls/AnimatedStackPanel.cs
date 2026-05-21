using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using OverlayUtility.App.Styling.Glass;
using System;
using System.Collections.Generic;

namespace OverlayUtility.App.Controls;

/// <summary>
/// A StackPanel replacement that animates child position changes and
/// materializes newly added children. Used by the MainWindow overlay
/// to provide smooth layout transitions when widgets are added, removed,
/// moved, or when the display mode changes.
///
/// Animation is view-only — the ViewModel layer is unaware of motion.
/// The panel tracks each child's arranged offset between layout passes
/// and applies a compensating <see cref="Visual.RenderTransform"/> that
/// transitions back to identity, producing a smooth slide. New children
/// receive a materialize animation (opacity + scale ramp) following the
/// same pattern as <see cref="GlassWindowMotion"/>.
///
/// The animation pattern is: suppress transitions, set the initial state
/// instantly, restore transitions, then post the final state at Render
/// priority. The transition system only sees the final change and
/// animates from the initial state to the target.
/// </summary>
public class AnimatedStackPanel : Panel
{
    public static readonly StyledProperty<Orientation> OrientationProperty =
        StackPanel.OrientationProperty.AddOwner<AnimatedStackPanel>();

    public static readonly StyledProperty<double> SpacingProperty =
        StackPanel.SpacingProperty.AddOwner<AnimatedStackPanel>();

    public static readonly StyledProperty<bool> IsAnimationEnabledProperty =
        AvaloniaProperty.Register<AnimatedStackPanel, bool>(nameof(IsAnimationEnabled));

    private readonly Dictionary<Control, ChildState> _childStates = new();

    public Orientation Orientation
    {
        get => GetValue(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public bool IsAnimationEnabled
    {
        get => GetValue(IsAnimationEnabledProperty);
        set => SetValue(IsAnimationEnabledProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var isHorizontal = Orientation == Orientation.Horizontal;
        var spacing = Spacing;
        double mainAxisTotal = 0;
        double crossAxisMax = 0;

        for (var i = 0; i < Children.Count; i++)
        {
            var child = Children[i];
            child.Measure(availableSize);
            var desired = child.DesiredSize;

            if (i > 0)
            {
                mainAxisTotal += spacing;
            }

            if (isHorizontal)
            {
                mainAxisTotal += desired.Width;
                crossAxisMax = Math.Max(crossAxisMax, desired.Height);
            }
            else
            {
                mainAxisTotal += desired.Height;
                crossAxisMax = Math.Max(crossAxisMax, desired.Width);
            }
        }

        return isHorizontal
            ? new Size(mainAxisTotal, crossAxisMax)
            : new Size(crossAxisMax, mainAxisTotal);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var isHorizontal = Orientation == Orientation.Horizontal;
        var spacing = Spacing;
        var animate = IsAnimationEnabled;
        double offset = 0;

        var visited = new HashSet<Control>(Children.Count);

        for (var i = 0; i < Children.Count; i++)
        {
            var child = Children[i];
            visited.Add(child);
            var desired = child.DesiredSize;

            var rect = isHorizontal
                ? new Rect(offset, 0, desired.Width, finalSize.Height)
                : new Rect(0, offset, finalSize.Width, desired.Height);

            child.Arrange(rect);

            var currentOffset = offset;

            if (animate)
            {
                if (_childStates.TryGetValue(child, out var state))
                {
                    var delta = state.PreviousOffset - currentOffset;
                    if (Math.Abs(delta) > 0.5)
                    {
                        AnimateSlide(child, delta, isHorizontal);
                    }

                    state.PreviousOffset = currentOffset;
                }
                else
                {
                    _childStates[child] = new ChildState(currentOffset);
                    AnimateMaterialize(child);
                }
            }
            else
            {
                // Not animating — just track position silently.
                if (_childStates.TryGetValue(child, out var state))
                {
                    state.PreviousOffset = currentOffset;
                }
                else
                {
                    _childStates[child] = new ChildState(currentOffset);
                }
            }

            if (isHorizontal)
            {
                offset += desired.Width + spacing;
            }
            else
            {
                offset += desired.Height + spacing;
            }
        }

        // Clean up tracking for removed children.
        var toRemove = new List<Control>();
        foreach (var tracked in _childStates.Keys)
        {
            if (!visited.Contains(tracked))
            {
                toRemove.Add(tracked);
            }
        }

        foreach (var removed in toRemove)
        {
            _childStates.Remove(removed);
        }

        return finalSize;
    }

    private static void AnimateSlide(Control child, double delta, bool isHorizontal)
    {
        EnsureTransitions(child);

        var translateFrom = isHorizontal
            ? $"translate({FormatPx(delta)}, 0px)"
            : $"translate(0px, {FormatPx(delta)})";

        // Suppress transitions so the compensating transform is applied
        // instantly — the child visually stays at its old position.
        var transitions = child.Transitions;
        child.Transitions = null;
        child.RenderTransform = TransformOperations.Parse(translateFrom);
        child.Transitions = transitions;

        // Post final state at Render priority. The restored transition
        // sees this change and animates the slide to the arranged position.
        Dispatcher.UIThread.Post(() =>
        {
            child.RenderTransform = TransformOperations.Parse("translate(0px, 0px)");
        }, DispatcherPriority.Render);
    }

    private static void AnimateMaterialize(Control child)
    {
        EnsureTransitions(child);

        // Suppress transitions so the initial invisible state is instant.
        var transitions = child.Transitions;
        child.Transitions = null;
        child.Opacity = 0;
        child.RenderTransform = TransformOperations.Parse("scale(0.92)");
        child.RenderTransformOrigin = RelativePoint.Center;
        child.Transitions = transitions;

        // Post final state at Render priority — transitions animate
        // the materialize (opacity + scale ramp up).
        Dispatcher.UIThread.Post(() =>
        {
            child.Opacity = 1;
            child.RenderTransform = TransformOperations.Parse("scale(1)");
        }, DispatcherPriority.Render);
    }

    private static void EnsureTransitions(Control child)
    {
        if (child.Tag is AnimatedStackPanelTag)
        {
            return;
        }

        child.Tag = AnimatedStackPanelTag.Instance;
        child.RenderTransformOrigin = RelativePoint.Center;

        child.Transitions ??= new Avalonia.Animation.Transitions();
        child.Transitions.Add(new Avalonia.Animation.TransformOperationsTransition
        {
            Property = Visual.RenderTransformProperty,
            Duration = TimeSpan.FromMilliseconds(GlassWindowMotion.LayoutSlideDurationMs),
            Easing = new QuadraticEaseOut(),
        });
        child.Transitions.Add(new Avalonia.Animation.DoubleTransition
        {
            Property = Visual.OpacityProperty,
            Duration = TimeSpan.FromMilliseconds(GlassWindowMotion.LayoutMaterializeDurationMs),
            Easing = new QuadraticEaseOut(),
        });
    }

    private static string FormatPx(double value)
    {
        return value.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "px";
    }

    private sealed class ChildState
    {
        public double PreviousOffset;

        public ChildState(double offset)
        {
            PreviousOffset = offset;
        }
    }

    private sealed class AnimatedStackPanelTag
    {
        public static readonly AnimatedStackPanelTag Instance = new();
        private AnimatedStackPanelTag() { }
    }
}
