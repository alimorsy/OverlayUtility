using Avalonia;
using Avalonia.Controls;

namespace OverlayUtility.App.Styling.Glass;

/// <summary>
/// Drop-in replacement for <see cref="ExperimentalAcrylicBorder"/> that guards against the
/// NullReferenceException in <c>UpdateMaterialSubscription</c> and <c>SyncMaterial</c> when
/// the <see cref="ExperimentalAcrylicBorder.MaterialProperty"/> transitions to null.
///
/// The upstream bug: <c>Observable.FromEventPattern</c> inside <c>UpdateMaterialSubscription</c>
/// captures <c>Material</c> by property access, not by value. When the previous subscription
/// is disposed during a Material-to-null transition — which happens whenever a DynamicResource
/// binding resolves to null because the control is being detached from the visual tree — the
/// remove-handler lambda re-evaluates <c>Material</c>, finds null, and throws NRE on
/// <c>Material.Invalidated -= h</c>. The same pattern causes <c>SyncMaterial</c> to NRE
/// during the corresponding attach path if the control was left in a corrupted state by a
/// previous detach NRE.
///
/// There are three distinct entry points for the NRE:
///   1. <c>OnPropertyChanged</c> — Material transitions to null during resource re-evaluation
///   2. <c>OnDetachedFromVisualTree</c> — calls <c>UpdateMaterialSubscription</c> directly
///   3. <c>OnAttachedToVisualTree</c> → <c>CreateCompositionVisual</c> → <c>SyncMaterial</c>
///
/// This class guards all three paths. If an NRE from the base class leaks through an
/// unanticipated code path, the app remains functional — the acrylic effect may be temporarily
/// missing on the affected control, but no container-generator corruption or cascading
/// IndexOutOfRange exceptions will follow.
/// </summary>
public class SafeAcrylicBorder : ExperimentalAcrylicBorder
{
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == MaterialProperty && change.NewValue is null)
        {
            return;
        }

        try
        {
            base.OnPropertyChanged(change);
        }
        catch (NullReferenceException)
        {
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        try
        {
            base.OnAttachedToVisualTree(e);
        }
        catch (NullReferenceException)
        {
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        try
        {
            base.OnDetachedFromVisualTree(e);
        }
        catch (NullReferenceException)
        {
        }
    }
}
