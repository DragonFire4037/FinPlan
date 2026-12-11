namespace FinPlan.Services;

/// <summary>
/// Abstraction over the device camera so Blazor components never touch
/// platform APIs directly. Implemented once with MAUI's MediaPicker.
/// Components only ever see: capability flags + byte[] results (or null on cancel).
/// </summary>
public interface IReceiptCapture
{
    /// <summary>Whether the device can launch a camera capture at all.</summary>
    bool CanCapture { get; }

    /// <summary>Whether a gallery pick is offered as a fallback (see implementation notes).</summary>
    bool CanPickFromGallery { get; }

    /// <summary>Open the camera; returns JPEG bytes, or null if the user cancelled.</summary>
    Task<byte[]?> CaptureAsync();

    /// <summary>Pick an existing photo from the gallery; null on cancel.</summary>
    Task<byte[]?> PickAsync();
}
