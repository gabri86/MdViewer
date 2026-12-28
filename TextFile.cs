using System.Text;

namespace MdViewer;

/// <summary>Lee y escribe archivos de texto conservando su codificación original.</summary>
public static class TextFile
{
    static readonly Encoding Ansi = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    public static (string Text, Encoding Encoding) Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        try
        {
            using var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, true), true);
            var text = reader.ReadToEnd();
            var encoding = reader.CurrentEncoding;
            return (text, encoding is UTF8Encoding && encoding.Preamble.Length == 0 ? new UTF8Encoding(false) : encoding);
        }
        catch (DecoderFallbackException)
        {
            // No es UTF-8 válido: se asume Windows-1252 para no perder los acentos al guardar.
            return (Ansi.GetString(bytes), Ansi);
        }
    }

    /// <summary>Escribe el texto y devuelve la codificación usada: pasa a UTF-8 si la original no puede representarlo.</summary>
    public static Encoding Write(string path, string text, Encoding encoding)
    {
        if (encoding.GetString(encoding.GetBytes(text)) != text) encoding = new UTF8Encoding(false);
        File.WriteAllText(path, text, encoding);
        return encoding;
    }
}
