using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Headless;
using MdViewer.Tests;

[assembly: AvaloniaTestApplication(typeof(TestApp))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace MdViewer.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());

    // Los tests nunca deben tocar el state.json real del usuario.
    [ModuleInitializer]
    public static void IsolateState() =>
        StateStore.FilePath = Path.Combine(Path.GetTempPath(), "MdViewer.Tests", Guid.NewGuid().ToString("N"), "state.json");
}

public sealed class TempDir : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("mdviewer-").FullName;

    public string Write(string relative, string text = "# x")
    {
        var full = System.IO.Path.GetFullPath(System.IO.Path.Combine(Path, relative));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
        return full;
    }

    public void Dispose()
    {
        try { Directory.Delete(Path, true); } catch (IOException) { }
    }
}
