using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;

namespace MdViewer.Tests;

public class MainWindowTests
{
    static T Find<T>(Window w, string name) where T : Control => w.FindControl<T>(name)!;

    static void Click(Window w, string name) =>
        Find<Button>(w, name).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

    static string Shown(Window w) => string.Join("\n",
        Find<Border>(w, "Host").GetVisualDescendants().OfType<SelectableTextBlock>().Select(t => t.Inlines!.Text));

    static async Task Until(Func<bool> condition, string what)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), "Tiempo agotado: " + what);
            await Task.Delay(30);
            Dispatcher.UIThread.RunJobs();
        }
    }

    static async Task<MainWindow> Open(string file)
    {
        var w = new MainWindow(file);
        w.Show();
        await Until(() => w.Title!.Contains(Path.GetFileName(file)), "abrir el archivo");
        return w;
    }

    static IEnumerable<string> TreeNames(Window w) =>
        Find<TreeView>(w, "Tree").Items.OfType<TreeViewItem>().Select(i => (string)i.Header!);

    [AvaloniaFact]
    public async Task Startup_file_opens_without_saving_a_project_or_listing_subfolders()
    {
        using var dir = new TempDir();
        dir.Write("sub/otro.md");
        dir.Write("a.md");
        var w = await Open(dir.Write("b.md", "# Hola"));
        Assert.Contains("Hola", Shown(w));
        Assert.Equal(["📄 a.md", "📄 b.md"], TreeNames(w));
        await Task.Delay(800);
        w.Close();
        Assert.DoesNotContain(StateStore.Load().Projects, p => p.Path == dir.Path);
    }

    [AvaloniaFact]
    public async Task External_changes_reload_document_and_tree()
    {
        using var dir = new TempDir();
        var file = dir.Write("a.md", "# Antes");
        var w = await Open(file);
        await Task.Delay(100);
        File.WriteAllText(file, "# Después");
        dir.Write("nuevo.md");
        await Until(() => Shown(w).Contains("Después"), "recargar");
        await Until(() => TreeNames(w).Contains("📄 nuevo.md"), "actualizar el árbol");
        w.Close();
    }

    [AvaloniaFact]
    public async Task Saving_over_an_external_change_asks_first()
    {
        using var dir = new TempDir();
        var file = dir.Write("a.md", "original");
        var w = await Open(file);
        await Task.Delay(100);
        Click(w, "EditButton");
        Dispatcher.UIThread.RunJobs();
        Find<TextEditor>(w, "Editor").Text = "mío";
        File.WriteAllText(file, "ajeno");
        await Until(() => Find<TextBlock>(w, "Status").Text!.Contains("otro programa"), "avisar");

        Click(w, "SaveButton");
        await Until(() => w.OwnedWindows.Count == 1, "mostrar el diálogo");
        Assert.Equal("ajeno", File.ReadAllText(file));

        var overwrite = w.OwnedWindows[0].GetVisualDescendants().OfType<Button>().First(b => (string?)b.Content == "Sobrescribir");
        overwrite.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await Until(() => File.ReadAllText(file) == "mío", "sobrescribir");
        Assert.False(Find<Button>(w, "SaveButton").IsEnabled);
        w.Close();
    }

    sealed class GatedHandler(Task gate) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            await gate;
            return new HttpResponseMessage { Content = new ByteArrayContent(RendererTests.Png) };
        }
    }

    [AvaloniaFact]
    public async Task Late_remote_images_do_not_move_the_text_being_read()
    {
        var gate = new TaskCompletionSource();
        RemoteImages.Client = new HttpClient(new GatedHandler(gate.Task));
        using var dir = new TempDir();
        var images = Enumerable.Range(1, 20).Select(i => $"![img](https://example.test/{Guid.NewGuid()}.png)");
        var texts = Enumerable.Range(1, 200).Select(i => "Párrafo " + i);
        var w = await Open(dir.Write("a.md", string.Join("\n\n", images.Concat(texts))));
        await Task.Delay(100);
        var scroll = Find<ScrollViewer>(w, "Scroll");
        scroll.Offset = new Avalonia.Vector(0, 2000);
        w.UpdateLayout();
        var block = scroll.GetVisualDescendants().OfType<SelectableTextBlock>().First(t => t.Inlines!.Text == "Párrafo 60");
        double Y() => Avalonia.VisualExtensions.TranslatePoint(block, default, scroll)!.Value.Y;
        var before = Y();
        var height = scroll.Extent.Height;

        gate.SetResult();
        await Until(() => scroll.GetVisualDescendants().OfType<Image>().Count() == 20, "cargar las imágenes");
        w.UpdateLayout();
        Assert.NotEqual(height, scroll.Extent.Height);
        Assert.Equal(before, Y(), 1.0);
        w.Close();
    }

    [AvaloniaFact]
    public async Task Reload_keeps_the_reading_position()
    {
        using var dir = new TempDir();
        var body = string.Join("\n\n", Enumerable.Range(1, 200).Select(i => "Párrafo " + i));
        var file = dir.Write("a.md", body);
        var w = await Open(file);
        await Task.Delay(100);
        var scroll = Find<ScrollViewer>(w, "Scroll");
        Assert.Equal(0, scroll.Offset.Y);
        scroll.Offset = new Avalonia.Vector(0, 1000);
        Dispatcher.UIThread.RunJobs();
        File.WriteAllText(file, body + "\n\nFinal agregado");
        await Until(() => Shown(w).Contains("Final agregado"), "recargar");
        await Task.Delay(100);
        Assert.Equal(1000, scroll.Offset.Y, 1.0);
        w.Close();
    }
}
