using Microsoft.JSInterop;

namespace BlazorUITestDesign.MudBlazor.Services;

/// <summary>Hands bytes made in .NET to wwwroot/js/download.js, which saves them as a file.</summary>
public static class FileDownload
{
    public static async Task DownloadAsync(this IJSRuntime js, string fileName, byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        using var streamRef = new DotNetStreamReference(stream);
        await js.InvokeVoidAsync("downloadFileFromStream", fileName, streamRef);
    }
}
