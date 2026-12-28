using System.Runtime.InteropServices;
using System.Text.Json;

namespace MdViewer;

/// <summary>
/// Imprime a PDF con WebView2 mediante el protocolo de DevTools. A diferencia de PrintToPdfStreamAsync,
/// respeta el tamaño de página del CSS y agrega el índice de títulos.
/// </summary>
static class WebView2Pdf
{
    // Posición de CallDevToolsProtocolMethod en ICoreWebView2 (WebView2.h); las interfaces COM publicadas no cambian.
    const int CallDevToolsProtocolMethodSlot = 36;

    const string Options =
        """{"preferCSSPageSize":true,"printBackground":true,"generateTaggedPDF":true,"generateDocumentOutline":true}""";

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CallDevToolsProtocolMethod(IntPtr self,
        [MarshalAs(UnmanagedType.LPWStr)] string method, [MarshalAs(UnmanagedType.LPWStr)] string parameters, IntPtr handler);

    [ComImport, Guid("5c4889f0-5ef6-4c5a-952c-d8f1b92d0574"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICompletedHandler
    {
        [PreserveSig] int Invoke(int errorCode, [MarshalAs(UnmanagedType.LPWStr)] string? resultJson);
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    sealed class CompletedHandler(TaskCompletionSource<string> result) : ICompletedHandler
    {
        public int Invoke(int errorCode, string? resultJson)
        {
            if (errorCode < 0 || resultJson == null)
                result.TrySetException(Marshal.GetExceptionForHR(errorCode) ?? new InvalidOperationException("El WebView no devolvió el PDF."));
            else result.TrySetResult(resultJson);
            return 0;
        }
    }

    /// <param name="coreWebView2">Puntero ICoreWebView2. Llamar desde el hilo de UI.</param>
    public static async Task<byte[]> PrintAsync(IntPtr coreWebView2)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var result = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vtable = Marshal.ReadIntPtr(coreWebView2);
        var call = Marshal.GetDelegateForFunctionPointer<CallDevToolsProtocolMethod>(
            Marshal.ReadIntPtr(vtable, CallDevToolsProtocolMethodSlot * IntPtr.Size));
        // WebView2 toma su propia referencia al handler mientras dura la llamada.
        var handler = Marshal.GetComInterfaceForObject<CompletedHandler, ICompletedHandler>(new CompletedHandler(result));
        try { Marshal.ThrowExceptionForHR(call(coreWebView2, "Page.printToPDF", Options, handler)); }
        finally { Marshal.Release(handler); }

        using var json = JsonDocument.Parse(await result.Task);
        return json.RootElement.GetProperty("data").GetBytesFromBase64();
    }
}
