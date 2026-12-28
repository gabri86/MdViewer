using System.Net;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Markdig;

namespace MdViewer.Tests;

public class RendererTests
{
    static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

    internal static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    sealed class FakeHandler(Func<HttpResponseMessage> reply) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Interlocked.Increment(ref Calls);
            return Task.FromResult(reply());
        }
    }

    [AvaloniaFact]
    public void Repeated_headings_get_numbered_anchors()
    {
        var renderer = new MarkdownRenderer("", true, _ => { });
        renderer.Render(Markdown.Parse("# Título uno\n\n# Título uno", Pipeline));
        Assert.Equal(["título-uno", "título-uno-1"], renderer.Headings.Keys);
        Assert.Equal([0, 2], renderer.Anchors.Select(a => a.Line));
    }

    [AvaloniaFact]
    public async Task Remote_images_are_downloaded_once()
    {
        var handler = new FakeHandler(() => new HttpResponseMessage { Content = new ByteArrayContent(Png) });
        RemoteImages.Client = new HttpClient(handler);
        var url = $"https://example.test/{Guid.NewGuid()}.png";
        Assert.NotNull(await RemoteImages.GetAsync(url));
        Assert.NotNull(await RemoteImages.GetAsync(url));
        Assert.Equal(1, handler.Calls);
    }

    [AvaloniaFact]
    public async Task Failed_remote_images_return_null()
    {
        RemoteImages.Client = new HttpClient(new FakeHandler(() => new HttpResponseMessage(HttpStatusCode.NotFound)));
        Assert.Null(await RemoteImages.GetAsync($"https://example.test/{Guid.NewGuid()}.png"));
    }

    [Theory]
    [InlineData("https://a.b/c.png", true)]
    [InlineData("img/c.png", false)]
    [InlineData("file:///c:/c.png", false)]
    public void Only_http_counts_as_remote(string url, bool remote) => Assert.Equal(remote, RemoteImages.IsRemote(url));
}
