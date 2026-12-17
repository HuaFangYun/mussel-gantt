namespace MusselGantt;

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

using MusselGantt.Internal;

public sealed class GanttBinding<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T> : IDisposable
    where T : class
{
    private bool disposed;

    internal GanttBinding(Gantt gantt, T source)
    {
        Hub = new BindingHub(gantt);
        Source = source;
        if (source is INotifyPropertyChanged notifier)
        {
            notifier.PropertyChanged += OnSourceChanged;
        }
    }

    public T Source { get; }

    internal BindingHub Hub { get; }

    public void Refresh()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        Hub.Refresh();
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        if (Source is INotifyPropertyChanged notifier)
        {
            notifier.PropertyChanged -= OnSourceChanged;
        }

        Hub.Detach();
        Hub.Gantt.Unbind(Hub);
    }

    private void OnSourceChanged(object? sender, PropertyChangedEventArgs e) => Hub.OnSourceChanged(e.PropertyName);
}
