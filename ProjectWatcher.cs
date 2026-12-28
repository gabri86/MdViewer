using Avalonia.Threading;

namespace MdViewer;

/// <summary>
/// Vigila la carpeta de un proyecto y avisa, en el hilo de UI y agrupando ráfagas,
/// cuando cambian los archivos o carpetas (Changed).
/// </summary>
public sealed class ProjectWatcher : IDisposable
{
    readonly string _root;
    readonly FileSystemWatcher _watcher;
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    bool _disposed;

    public event Action? Changed;

    public ProjectWatcher(string root, bool recursive)
    {
        _root = root;
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            Changed?.Invoke();
        };
        _watcher = new FileSystemWatcher(root)
        {
            IncludeSubdirectories = recursive,
            InternalBufferSize = 64 * 1024,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size
        };
        _watcher.Changed += (_, e) => { if (FileNode.IsMarkdown(e.FullPath)) Notify(e.FullPath); };
        _watcher.Created += (_, e) => Notify(e.FullPath);
        _watcher.Deleted += (_, e) => Notify(e.FullPath);
        _watcher.Renamed += (_, e) =>
        {
            Notify(e.OldFullPath);
            Notify(e.FullPath);
        };
        // Si se desborda el búfer se perdieron eventos: se revisa todo.
        _watcher.Error += (_, _) => Schedule();
        try { _watcher.EnableRaisingEvents = true; }
        catch
        {
            _watcher.Dispose();
            throw;
        }
    }

    void Notify(string path)
    {
        if (!FileNode.IsIgnored(_root, path)) Schedule();
    }

    void Schedule() => Dispatcher.UIThread.Post(() =>
    {
        if (_disposed) return;
        _timer.Stop();
        _timer.Start();
    });

    public void Dispose()
    {
        _disposed = true;
        _timer.Stop();
        _watcher.Dispose();
    }
}
