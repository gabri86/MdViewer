using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Markdig;

namespace MdViewer;

/// <summary>Exporta un documento Markdown a PDF imprimiéndolo con un WebView nativo oculto.</summary>
public static class PdfExporter
{
    static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(20);
    static readonly TimeSpan PrepareTimeout = TimeSpan.FromSeconds(90);
    static readonly TimeSpan PrintTimeout = TimeSpan.FromSeconds(60);

    /// <param name="host">Panel de una ventana visible donde alojar el WebView mientras dura la exportación.</param>
    public static async Task<byte[]> ExportAsync(Panel host, string markdown, MarkdownPipeline pipeline, string baseDir, string title)
    {
        var html = PrintHtml.Build(Markdown.Parse(markdown, pipeline), pipeline, baseDir, title);
        var page = Path.Combine(MermaidService.ExtractScript(), $"print-{Guid.NewGuid():N}.html");
        var view = new NativeWebView
        {
            // Sin esto toma el fondo del tema de la app y, en modo oscuro, los márgenes del PDF salen oscuros.
            Background = Brushes.White,
            Width = 2,
            Height = 2,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false
        };
        try
        {
            await File.WriteAllTextAsync(page, html);

            var loaded = new TaskCompletionSource<bool>();
            var ready = new TaskCompletionSource();
            view.NavigationCompleted += (_, e) => loaded.TrySetResult(e.IsSuccess);
            view.WebMessageReceived += (_, e) => { if (e.Body == "ready") ready.TrySetResult(); };
            Grid.SetRow(view, 2);
            host.Children.Add(view);
            view.Navigate(new Uri(page));

            if (!await Within(loaded.Task, LoadTimeout, "El motor de impresión (WebView) no está disponible en este equipo."))
                throw new InvalidOperationException("No se pudo preparar el documento.");
            await view.InvokeScript("void prepare()");
            await Within(ready.Task, PrepareTimeout, "El documento tardó demasiado en prepararse.");

            return await Within(PrintAsync(view), PrintTimeout, "La impresión tardó demasiado.");
        }
        finally
        {
            host.Children.Remove(view);
            try { File.Delete(page); } catch { }
        }
    }

    static async Task<byte[]> PrintAsync(NativeWebView view)
    {
        if (view.TryGetPlatformHandle() is IWindowsWebView2PlatformHandle { CoreWebView2: var core } && core != IntPtr.Zero)
            return await WebView2Pdf.PrintAsync(core);

        await using var pdf = await view.PrintToPdfStreamAsync();
        using var buffer = new MemoryStream();
        await pdf.CopyToAsync(buffer);
        return buffer.ToArray();
    }

    static async Task Within(Task task, TimeSpan limit, string message)
    {
        try { await task.WaitAsync(limit); }
        catch (TimeoutException) { throw new TimeoutException(message); }
    }

    static async Task<T> Within<T>(Task<T> task, TimeSpan limit, string message)
    {
        await Within((Task)task, limit, message);
        return await task;
    }
}
