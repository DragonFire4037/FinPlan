using Microsoft.Maui.Media;
using Microsoft.Maui.Storage;

namespace FinPlan.Services;

/// <summary>
/// Device capability: the phone camera (or gallery fallback) via the MAUI media picker.
/// Receipt photos are returned as bytes and persisted by the app — the camera
/// is the only device hardware FinPlan uses.
/// </summary>
public class ReceiptCaptureService : IReceiptCapture
{
    /// <summary>True on devices with a working camera (MAUI probes the platform capability).</summary>
    public bool CanCapture => MediaPicker.Default.IsCaptureSupported;

    // Gallery picking is a real capability in MAUI 10 (IMediaPicker.PickPhotosAsync).
    public bool CanPickFromGallery => true;

    /// <summary>
    /// Opens the native camera. Any failure path (user cancel, permission
    /// denied, no camera) is normalized to null so the UI can simply show
    /// "no photo attached" — no exception surfaces into the Blazor tree.
    /// </summary>
    public async Task<byte[]?> CaptureAsync()
    {
        try
        {
            // Android: the CAMERA runtime permission is requested in
            // MainActivity.OnCreate — the WebView can't request it itself. If the
            // user denied it, CapturePhotoAsync yields null and we normalize
            // that to null below.
            FileResult? result = await MediaPicker.Default.CapturePhotoAsync(new MediaPickerOptions());
            return await ReadAsync(result);
        }
        catch
        {
            return null; // permission denied or no camera
        }
    }

    /// <summary>
    /// Gallery fallback — opens the native photo picker to choose an existing
    /// receipt photo. Used when the device has no usable camera (CanCapture
    /// is false). Like <see cref="CaptureAsync"/>, a cancel/failure yields null.
    /// </summary>
    public async Task<byte[]?> PickAsync()
    {
        try
        {
            List<FileResult>? results = await MediaPicker.Default.PickPhotosAsync(new MediaPickerOptions());
            FileResult? first = results is { Count: > 0 } ? results[0] : null;
            return await ReadAsync(first);
        }
        catch
        {
            return null; // cancelled or no gallery
        }
    }

    /// <summary>
    /// Reads a picker result fully into memory as JPEG bytes.
    /// null-safe: a cancelled pick (null result) yields null.
    /// </summary>
    private static async Task<byte[]?> ReadAsync(FileResult? result)
    {
        if (result is null) return null;
        // Copy the platform file stream into a MemoryStream and hand back the bytes —
        // the underlying platform file handle is not retained.
        await using Stream s = await result.OpenReadAsync();
        using var ms = new MemoryStream();
        await s.CopyToAsync(ms);
        return ms.ToArray();
    }
}
