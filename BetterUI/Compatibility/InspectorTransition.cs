using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Shared.Ui.Common.DataTemplates;

namespace Editors.Appearance.Compatibility;

internal sealed class InspectorTransition(ContentControl content, FrameworkElement body,
    Func<UserControl, Action> adapt, Func<Type, bool> supportsView, Action<Exception> report)
{
    private static readonly DependencyPropertyDescriptor ContentProperty = DependencyPropertyDescriptor.FromProperty(
        ContentControl.ContentProperty, typeof(ContentControl));
    private LayoutEdits? _mask;
    private DispatcherOperation? _fallback;
    private EventHandler? _ready;
    private Action? _restore;
    private bool _attached;

    public long Generation { get; private set; }
    public bool Pending => _mask != null;

    public void Attach()
    {
        _attached = true;
        ContentProperty.AddValueChanged(content, ContentChanged);
        Start();
    }

    private void ContentChanged(object? sender, EventArgs args) => Start();

    private void Start()
    {
        var generation = ++Generation;
        CancelWait();
        _mask ??= Mask();
        var selected = content.Content;
        void Ready(bool lastAttempt)
        {
            if (!_attached || generation != Generation || !ReferenceEquals(selected, content.Content))
                return;
            var expected = (selected as IViewProviderGeneric)?.ViewType;
            var supported = expected != null && supportsView(expected);
            var view = supported ? EditorSurfaceStyles.Descendants(content).OfType<UserControl>().FirstOrDefault(candidate =>
                candidate.GetType() == expected && ReferenceEquals(candidate.DataContext, selected) &&
                candidate.IsMeasureValid && candidate.IsArrangeValid) : null;
            if (view != null || !supported || lastAttempt)
            {
                if (view == null && supported)
                    report(new InvalidOperationException($"The template for {expected!.Name} did not materialize."));
                Finish(view, generation);
            }
        }

        _ready = (_, _) => Ready(lastAttempt: false);
        content.LayoutUpdated += _ready;
        _fallback = content.Dispatcher.InvokeAsync(() => Ready(lastAttempt: true), DispatcherPriority.ContextIdle);
    }

    private LayoutEdits Mask()
    {
        var mask = new LayoutEdits();
        mask.Set(body, UIElement.OpacityProperty, 0d);
        mask.Set(body, UIElement.IsHitTestVisibleProperty, false);
        return mask;
    }

    private void Finish(UserControl? view, long generation)
    {
        CancelWait();
        try
        {
            UndoView();
            if (view != null)
                _restore = adapt(view);
        }
        catch (Exception error)
        {
            report(error);
        }
        finally
        {
            if (generation == Generation)
                Reveal();
        }
    }

    private void CancelWait()
    {
        if (_ready != null)
            content.LayoutUpdated -= _ready;
        _ready = null;
        _fallback?.Abort();
        _fallback = null;
    }

    private void UndoView()
    {
        var restore = _restore;
        _restore = null;
        restore?.Invoke();
    }

    private void Reveal()
    {
        _mask?.Restore();
        _mask = null;
    }

    public void Restore()
    {
        _attached = false;
        ++Generation;
        ContentProperty.RemoveValueChanged(content, ContentChanged);
        CancelWait();
        try { UndoView(); }
        finally { Reveal(); }
    }
}
