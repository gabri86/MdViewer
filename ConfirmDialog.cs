using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace MdViewer;

public enum SaveChoice { Save, Discard, Cancel }

public enum ConflictChoice { Overwrite, Reload, Cancel }

public sealed class ConfirmDialog : Window
{
    int _choice = -1;

    ConfirmDialog(string title, string message, params string[] options)
    {
        Title = title;
        Width = 440;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        if (Application.Current!.TryGetResource("EditorBg", ActualThemeVariant, out var bg) && bg is IBrush b) Background = b;
        if (Application.Current.TryGetResource("Fg", ActualThemeVariant, out var fg) && fg is IBrush f) Foreground = f;

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        for (var i = 0; i < options.Length; i++)
        {
            var index = i;
            var button = new Button { Content = options[i], IsCancel = i == options.Length - 1 };
            button.Click += (_, _) =>
            {
                _choice = index;
                Close();
            };
            buttons.Children.Add(button);
        }

        Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 18,
            Children =
            {
                new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 14
                },
                buttons
            }
        };
    }

    public static async Task<SaveChoice> ShowAsync(Window owner, string fileName)
    {
        var dialog = new ConfirmDialog("Cambios sin guardar",
            $"¿Querés guardar los cambios de \"{fileName}\" antes de continuar?",
            "Guardar", "No guardar", "Cancelar");
        await dialog.ShowDialog(owner);
        return dialog._choice switch { 0 => SaveChoice.Save, 1 => SaveChoice.Discard, _ => SaveChoice.Cancel };
    }

    public static async Task<ConflictChoice> ShowConflictAsync(Window owner, string fileName)
    {
        var dialog = new ConfirmDialog("El archivo cambió en el disco",
            $"Otro programa modificó \"{fileName}\" desde que lo abriste. Si sobrescribís, se pierden esos cambios; si recargás, se pierden los tuyos.",
            "Sobrescribir", "Recargar", "Cancelar");
        await dialog.ShowDialog(owner);
        return dialog._choice switch { 0 => ConflictChoice.Overwrite, 1 => ConflictChoice.Reload, _ => ConflictChoice.Cancel };
    }
}
