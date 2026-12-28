using Avalonia.Headless.XUnit;
using AvaloniaEdit;

namespace MdViewer.Tests;

public class MdFormatTests
{
    static string Apply(string text, string action, int times = 1)
    {
        var editor = new TextEditor { Text = text };
        editor.Select(0, text.Length);
        for (var i = 0; i < times; i++) MdFormat.Apply(editor, action);
        return editor.Text;
    }

    [AvaloniaTheory]
    [InlineData("bold", "**hola**")]
    [InlineData("italic", "_hola_")]
    [InlineData("strike", "~~hola~~")]
    [InlineData("code", "`hola`")]
    [InlineData("h2", "## hola")]
    [InlineData("bullets", "- hola")]
    [InlineData("numbers", "1. hola")]
    [InlineData("tasks", "- [ ] hola")]
    [InlineData("quote", "> hola")]
    public void Applies_and_toggles_back(string action, string expected)
    {
        Assert.Equal(expected, Apply("hola", action));
        Assert.Equal("hola", Apply("hola", action, 2));
    }

    [AvaloniaFact]
    public void Numbers_every_selected_line_replacing_bullets() =>
        Assert.Equal("1. a\n2. b", Apply("- a\n- b", "numbers"));
}
