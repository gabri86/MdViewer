using System.Text.Json;
using System.Text.Json.Serialization;

namespace MdViewer;

public class Project
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public string? LastFile { get; set; }
    public int LastLine { get; set; }
    public double LastDelta { get; set; }

    /// <summary>Carpeta de un archivo suelto abierto desde el sistema: no se guarda ni se recorren sus subcarpetas.</summary>
    [JsonIgnore] public bool Temporary { get; set; }

    public override string ToString() => Name;
}

public class AppState
{
    public List<Project> Projects { get; set; } = new();
    public string? LastProjectPath { get; set; }
    public bool Dark { get; set; } = true;
    public double TreeWidth { get; set; } = 260;
    public bool ShowTree { get; set; } = true;
    public bool ShowPreview { get; set; } = true;
}

public static class StateStore
{
    internal static string FilePath { get; set; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MdViewer", "state.json");

    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static AppState Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppState>(File.ReadAllText(FilePath)) ?? new AppState();
        }
        catch { }
        return new AppState();
    }

    public static void Save(AppState state)
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath)!);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(state, Options));
            File.Move(tmp, FilePath, true);
        }
        catch { }
    }
}

public class FileNode
{
    public string Name { get; init; } = "";
    public string FullPath { get; init; } = "";
    public bool IsFile { get; init; }
    public List<FileNode> Children { get; } = new();

    public static bool IsMarkdown(string path) =>
        path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".markdown", StringComparison.OrdinalIgnoreCase);

    static bool IsIgnoredDirectory(string name) => name.StartsWith('.') || name is "node_modules" or "bin" or "obj";

    /// <summary>Indica si alguna carpeta entre la raíz y el elemento está excluida del árbol.</summary>
    public static bool IsIgnored(string root, string path)
    {
        var parent = System.IO.Path.GetDirectoryName(System.IO.Path.GetRelativePath(root, path)) ?? "";
        return parent.Split('\\', '/').Any(IsIgnoredDirectory);
    }

    /// <summary>Todos los archivos del árbol, sin las carpetas.</summary>
    public IEnumerable<string> Files() => IsFile ? [FullPath] : Children.SelectMany(c => c.Files());

    /// <summary>Archivo a mostrar al abrir un proyecto: el README de la raíz o, si no hay, el primero.</summary>
    public string? DefaultFile() =>
        Children.FirstOrDefault(c => c.IsFile && c.Name.Equals("README.md", StringComparison.OrdinalIgnoreCase))?.FullPath
        ?? Files().OrderBy(f => f, StringComparer.OrdinalIgnoreCase).FirstOrDefault();

    public static FileNode Build(string dir, bool recursive = true) => BuildNode(dir, true, recursive)!;

    static FileNode? BuildNode(string dir, bool root, bool recursive)
    {
        var node = new FileNode { Name = root ? System.IO.Path.GetFileName(dir.TrimEnd('\\', '/')) : System.IO.Path.GetFileName(dir), FullPath = dir };
        try
        {
            foreach (var d in (recursive ? Directory.EnumerateDirectories(dir) : []).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var name = System.IO.Path.GetFileName(d);
                if (IsIgnoredDirectory(name)) continue;
                var child = BuildNode(d, false, true);
                if (child != null) node.Children.Add(child);
            }
            foreach (var f in Directory.EnumerateFiles(dir)
                         .Where(IsMarkdown)
                         .OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                node.Children.Add(new FileNode { Name = System.IO.Path.GetFileName(f), FullPath = f, IsFile = true });
        }
        catch { }
        return node.Children.Count > 0 || root ? node : null;
    }
}
