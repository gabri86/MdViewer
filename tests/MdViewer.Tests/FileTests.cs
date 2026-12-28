using System.Text;

namespace MdViewer.Tests;

public class FileTests
{
    [Fact]
    public void DefaultFile_works_inside_a_dotted_folder()
    {
        using var dir = new TempDir();
        var file = dir.Write(".notas/proyecto/sub/a.md");
        Assert.Equal(file, FileNode.Build(Path.Combine(dir.Path, ".notas", "proyecto")).DefaultFile());
    }

    [Fact]
    public void DefaultFile_prefers_root_readme()
    {
        using var dir = new TempDir();
        dir.Write("a.md");
        dir.Write("a/README.md");
        var readme = dir.Write("Readme.md");
        Assert.Equal(readme, FileNode.Build(dir.Path).DefaultFile());
    }

    [Fact]
    public void Build_skips_ignored_folders_and_other_files()
    {
        using var dir = new TempDir();
        dir.Write("node_modules/x.md");
        dir.Write(".git/x.md");
        dir.Write("bin/x.md");
        dir.Write("a.txt");
        var ok = dir.Write("docs/b.markdown");
        Assert.Equal([ok], FileNode.Build(dir.Path).Files());
        Assert.Empty(FileNode.Build(dir.Path, false).Files());
    }

    [Fact]
    public void IsIgnored_only_looks_below_the_root()
    {
        var root = Path.Combine(Path.GetTempPath(), ".oculta", "p");
        Assert.False(FileNode.IsIgnored(root, Path.Combine(root, "docs", "a.md")));
        Assert.True(FileNode.IsIgnored(root, Path.Combine(root, ".git", "a.md")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TextFile_keeps_utf8_bom_as_it_was(bool bom)
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "a.md");
        File.WriteAllText(path, "ñandú", new UTF8Encoding(bom));
        var before = File.ReadAllBytes(path);
        var (text, encoding) = TextFile.Read(path);
        TextFile.Write(path, text, encoding);
        Assert.Equal("ñandú", text);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Fact]
    public void TextFile_keeps_ansi_accents_and_upgrades_when_needed()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "a.md");
        byte[] ansi = [(byte)'a', 0xF1, 0xE9];
        File.WriteAllBytes(path, ansi);
        var (text, encoding) = TextFile.Read(path);
        Assert.Equal("añé", text);
        TextFile.Write(path, text, encoding);
        Assert.Equal(ansi, File.ReadAllBytes(path));

        TextFile.Write(path, text + "日", encoding);
        Assert.Equal("añé日", File.ReadAllText(path));
    }
}
