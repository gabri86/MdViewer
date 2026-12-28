using System.Net;
using System.Text;
using Avalonia.Media;
using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Renderers.Html.Inlines;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace MdViewer;

/// <summary>
/// Convierte un documento Markdown en una página HTML autónoma, con tema claro y lista para imprimir.
/// Igual que la vista, omite el HTML incrustado (salvo los saltos de línea).
/// </summary>
public static class PrintHtml
{
    public static string Build(MarkdownDocument doc, MarkdownPipeline pipeline, string baseDir, string title)
    {
        var slugs = AssignHeadingIds(doc);

        using var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        pipeline.Setup(renderer);
        renderer.ObjectRenderers.RemoveAll(r => r is CodeBlockRenderer or HtmlBlockRenderer or HtmlInlineRenderer or LinkInlineRenderer);
        renderer.ObjectRenderers.Insert(0, new CodeRenderer());
        renderer.ObjectRenderers.Insert(0, new NoHtmlBlockRenderer());
        renderer.ObjectRenderers.Insert(0, new BreakOnlyRenderer());
        renderer.ObjectRenderers.Insert(0, new LinkRenderer(baseDir, slugs));
        renderer.Render(doc);

        var nonce = Guid.NewGuid().ToString("N");
        return Template
            .Replace("{{nonce}}", nonce)
            .Replace("{{title}}", WebUtility.HtmlEncode(title))
            .Replace("{{body}}", writer.ToString());
    }

    // Usa los mismos identificadores que la vista para que los enlaces #título funcionen igual.
    static HashSet<string> AssignHeadingIds(MarkdownDocument doc)
    {
        var slugs = new SlugCounter();
        var ids = new HashSet<string>();
        foreach (var heading in doc.Descendants<HeadingBlock>())
            if (slugs.Next(heading) is { } id && ids.Add(id))
                heading.GetAttributes().Id = id;
        return ids;
    }

    sealed class NoHtmlBlockRenderer : HtmlObjectRenderer<HtmlBlock>
    {
        protected override void Write(HtmlRenderer renderer, HtmlBlock obj) { }
    }

    sealed class BreakOnlyRenderer : HtmlObjectRenderer<HtmlInline>
    {
        protected override void Write(HtmlRenderer renderer, HtmlInline obj)
        {
            if (obj.Tag.StartsWith("<br", StringComparison.OrdinalIgnoreCase)) renderer.Write("<br>");
        }
    }

    sealed class CodeRenderer : HtmlObjectRenderer<CodeBlock>
    {
        protected override void Write(HtmlRenderer renderer, CodeBlock obj)
        {
            var code = MarkdownRenderer.CodeText(obj);
            var lang = (obj as FencedCodeBlock)?.Info?.Split(' ')[0];
            renderer.EnsureLine();
            if (MarkdownRenderer.IsMermaid(obj))
            {
                renderer.Write("<pre class=\"mermaid-source\">").WriteEscape(code).WriteLine("</pre>");
                return;
            }
            renderer.Write("<pre><code>");
            foreach (var (text, brush) in CodeHighlighter.Highlight(code, lang, false))
            {
                if (brush is ISolidColorBrush { Color: var c })
                    renderer.Write($"<span style=\"color:#{c.R:x2}{c.G:x2}{c.B:x2}\">").WriteEscape(text).Write("</span>");
                else renderer.WriteEscape(text);
            }
            renderer.WriteLine("</code></pre>");
        }
    }

    sealed class LinkRenderer(string baseDir, HashSet<string> ids) : HtmlObjectRenderer<LinkInline>
    {
        protected override void Write(HtmlRenderer renderer, LinkInline link)
        {
            var url = link.GetDynamicUrl?.Invoke() ?? link.Url ?? "";
            if (link.IsImage)
            {
                var alt = MarkdownRenderer.AltText(MarkdownRenderer.PlainText(link));
                var src = RemoteImages.IsRemote(url) ? url : Embed(url);
                if (src == null) renderer.Write("<span class=\"missing\">").WriteEscape(alt).Write("</span>");
                else renderer.Write("<img src=\"").Write(WebUtility.HtmlEncode(src)).Write("\" alt=\"").Write(WebUtility.HtmlEncode(alt)).Write("\">");
                return;
            }

            // Los enlaces a otros archivos no tienen sentido fuera de la carpeta: queda solo el texto.
            var href = Target(url);
            if (href != null) renderer.Write("<a href=\"").Write(WebUtility.HtmlEncode(href)).Write("\">");
            renderer.WriteChildren(link);
            if (href != null) renderer.Write("</a>");
        }

        string? Target(string url)
        {
            if (url.StartsWith('#'))
            {
                var id = Uri.UnescapeDataString(url[1..]).ToLowerInvariant();
                return ids.Contains(id) ? "#" + Uri.EscapeDataString(id) : null;
            }
            return RemoteImages.IsRemote(url) || url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ? url : null;
        }

        string? Embed(string url)
        {
            if (url.Length == 0 || url.Contains("://")) return null;
            try
            {
                var path = Path.GetFullPath(Path.Combine(baseDir, Uri.UnescapeDataString(url.Split('#')[0])));
                var mime = Path.GetExtension(path).ToLowerInvariant() switch
                {
                    ".png" => "image/png",
                    ".jpg" or ".jpeg" => "image/jpeg",
                    ".gif" => "image/gif",
                    ".webp" => "image/webp",
                    ".bmp" => "image/bmp",
                    ".ico" => "image/x-icon",
                    ".svg" => "image/svg+xml",
                    _ => null
                };
                return mime != null && File.Exists(path) ? $"data:{mime};base64,{Convert.ToBase64String(File.ReadAllBytes(path))}" : null;
            }
            catch { return null; }
        }
    }

    const string Template = """
<!doctype html>
<html><head><meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'nonce-{{nonce}}'; style-src 'unsafe-inline'; img-src data: http: https:; font-src data:; base-uri 'none'; form-action 'none'">
<meta name="referrer" content="no-referrer">
<title>{{title}}</title>
<style>
@page { size: A4; margin: 18mm 16mm; background: #fff; }
* { box-sizing: border-box; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
html { background: #fff; }
body { margin: 0; color: #1f1f1f; font: 11pt/1.5 "Segoe UI", Ubuntu, Cantarell, "Helvetica Neue", sans-serif; overflow-wrap: anywhere; }
h1, h2, h3, h4, h5, h6 { line-height: 1.25; margin: 1.2em 0 .5em; break-after: avoid; }
h1 { font-size: 21pt; } h2 { font-size: 16.5pt; } h3 { font-size: 13.5pt; } h4 { font-size: 12pt; } h5, h6 { font-size: 11pt; }
body > :first-child { margin-top: 0; }
p, ul, ol, pre, table, blockquote { margin: 0 0 .8em; }
p { orphans: 3; widows: 3; }
li > p { margin-bottom: .3em; }
.task-list-item { list-style: none; }
.task-list-item input { margin: 0 .35em 0 -1.4em; vertical-align: -1px; }
a { color: #006ab1; }
code, pre { font-family: "Cascadia Mono", Consolas, Menlo, "DejaVu Sans Mono", monospace; font-size: 9.5pt; }
code { background: #f1f1f1; border-radius: 3px; padding: 0 3px; }
pre { background: #f5f5f5; border-radius: 6px; padding: 10px 12px; white-space: pre-wrap; line-height: 1.4; box-decoration-break: clone; -webkit-box-decoration-break: clone; }
pre code { background: none; padding: 0; }
blockquote { border-left: 4px solid #66afe0; padding: 2px 0 2px 12px; margin-left: 0; }
blockquote > :last-child { margin-bottom: 0; }
table { border-collapse: collapse; width: 100%; }
th, td { border: 1px solid #b5cfe0; padding: 4px 8px; text-align: left; overflow-wrap: break-word; }
th { background: #f1f1f1; }
tr, img, .diagram { break-inside: avoid; }
hr { border: 0; border-top: 1px solid #66afe0; margin: 1.2em 0; }
img { max-width: 100%; max-height: 240mm; }
.missing { color: #007acc; }
.diagram { margin: 0 0 .8em; }
.diagram svg { display: block; max-width: 100% !important; max-height: 240mm; }
.error { color: #a1260d; font-size: 9.5pt; margin-bottom: .3em; }
#measure { position: absolute; left: 0; top: 0; width: 670px; visibility: hidden; }
</style></head><body>
{{body}}
<script nonce="{{nonce}}" src="mermaid.min.js"></script>
<script nonce="{{nonce}}">
let blocked = false;
document.addEventListener('securitypolicyviolation', () => blocked = true);
async function diagrams() {
  const blocks = [...document.querySelectorAll('pre.mermaid-source')];
  if (!blocks.length) return;
  mermaid.initialize({ startOnLoad: false, securityLevel: 'strict', theme: 'default',
    htmlLabels: false, flowchart: { htmlLabels: false } });
  const measure = document.createElement('div');
  measure.id = 'measure';
  document.body.append(measure);
  for (const [i, pre] of blocks.entries()) {
    blocked = false;
    try {
      const { svg } = await mermaid.render('diagram' + i, pre.textContent, measure);
      const box = document.createElement('div');
      box.className = 'diagram';
      box.innerHTML = svg;
      const el = box.querySelector('svg'), vb = el.viewBox.baseVal;
      if (vb && vb.width) { el.setAttribute('width', vb.width); el.setAttribute('height', vb.height); }
      pre.replaceWith(box);
    } catch (e) {
      await new Promise(r => setTimeout(r, 50));
      const p = document.createElement('p');
      p.className = 'error';
      p.textContent = '⚠ No se pudo renderizar el diagrama Mermaid: ' +
        (blocked ? 'El diagrama usa una imagen externa y MdViewer no accede a la red para dibujar diagramas.' : (e && e.message) || e);
      pre.before(p);
    }
  }
  measure.remove();
}
async function images() {
  const limit = new Promise(r => setTimeout(r, 20000));
  await Promise.all([...document.images].map(async img => {
    if (!img.complete) await Promise.race([limit, new Promise(r => { img.onload = img.onerror = r; })]);
    if (img.naturalWidth) return;
    const alt = document.createElement('span');
    alt.className = 'missing';
    alt.textContent = img.alt;
    img.replaceWith(alt);
  }));
}
// Las imágenes remotas del documento ya cargaron: desde acá no se permite ninguna conexión,
// para que los diagramas se dibujen solo con lo que hay en el equipo.
function goOffline() {
  const policy = document.createElement('meta');
  policy.httpEquiv = 'Content-Security-Policy';
  policy.content = "img-src data:";
  document.head.append(policy);
}
async function prepare() {
  await images();
  goOffline();
  await diagrams();
  await document.fonts.ready;
  invokeCSharpAction('ready');
}
</script></body></html>
""";
}
