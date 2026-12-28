using Avalonia.Media.Imaging;

namespace MdViewer;

/// <summary>Descarga y guarda en memoria las imágenes http(s) de los documentos.</summary>
public static class RemoteImages
{
    const int MaxBytes = 20 * 1024 * 1024;
    static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(1);
    static readonly HttpClient DefaultClient = CreateClient();
    static readonly Dictionary<string, (Task<Bitmap?> Task, DateTime Started)> Cache = new();

    internal static HttpClient Client { get; set; } = DefaultClient;

    static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = MaxBytes };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; MarkdownViewer)");
        return client;
    }

    public static bool IsRemote(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme is "http" or "https");

    /// <summary>Devuelve null si no se pudo descargar o el formato no es compatible. Usar desde el hilo de UI.</summary>
    public static Task<Bitmap?> GetAsync(string url)
    {
        if (Cache.TryGetValue(url, out var hit))
        {
            var failed = hit.Task.IsCompleted && hit.Task.Result == null;
            if (!failed || DateTime.UtcNow - hit.Started < RetryAfter) return hit.Task;
        }
        if (Cache.Count > 200) Cache.Clear();
        var task = Task.Run(() => DownloadAsync(url));
        Cache[url] = (task, DateTime.UtcNow);
        return task;
    }

    static async Task<Bitmap?> DownloadAsync(string url)
    {
        try { return new Bitmap(new MemoryStream(await Client.GetByteArrayAsync(url))); }
        catch { return null; }
    }
}
