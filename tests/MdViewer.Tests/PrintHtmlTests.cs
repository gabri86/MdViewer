using Markdig;

namespace MdViewer.Tests;

public class PrintHtmlTests
{
    static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

    // Solo el contenido del documento, sin la plantilla.
    static string Body(string markdown, string dir = "")
    {
        var html = PrintHtml.Build(Markdown.Parse(markdown, Pipeline), Pipeline, dir, "t");
        var start = html.IndexOf("<body>", StringComparison.Ordinal) + "<body>".Length;
        return html[start..html.IndexOf("<script nonce", StringComparison.Ordinal)];
    }

    [Fact]
    public void Embedded_html_is_dropped_like_in_the_viewer()
    {
        var body = Body("<script>alert(1)</script>\n\nuno<br>dos <img src=x onerror=alert(1)>");
        Assert.DoesNotContain("<script", body);
        Assert.DoesNotContain("<img", body);
        Assert.Contains("uno<br>dos", body);
    }

    [Fact]
    public void Internal_links_match_heading_ids_and_file_links_become_text()
    {
        var body = Body("[a](#Sección-1) [b](otro.md) [c](#nada) [d](https://x.test/) [e](javascript:alert(1))\n\n# Sección 1\n\n# Sección 1");
        Assert.Contains("id=\"sección-1\"", body);
        Assert.Contains("id=\"sección-1-1\"", body);
        Assert.Contains("<a href=\"#secci%C3%B3n-1\">a</a> b c <a href=\"https://x.test/\">d</a> e", body);
    }

    [Fact]
    public void Local_images_are_embedded_and_missing_ones_show_their_text()
    {
        using var dir = new TempDir();
        File.WriteAllBytes(Path.Combine(dir.Path, "a b.png"), [1, 2, 3]);
        var body = Body("![x](a%20b.png) ![falta](no.png)", dir.Path);
        Assert.Contains("src=\"data:image/png;base64,AQID\"", body);
        Assert.Contains("[falta]</span>", body);
    }

    [Fact]
    public void Code_is_escaped_and_mermaid_is_left_for_the_page()
    {
        var body = Body("```csharp\nvar a = b < c;\n```\n\n```mermaid\ngraph TD; A-->B\n```");
        Assert.Contains("<span style=\"color:#0000ff\">var</span> a = b &lt; c;", body);
        Assert.Contains("<pre class=\"mermaid-source\">graph TD; A--&gt;B</pre>", body);
    }
}
