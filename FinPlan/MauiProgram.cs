using FinPlan.Services;
using Microsoft.Extensions.Logging;

namespace FinPlan;

/// <summary>
/// MAUI composition root. Every platform entry point (Android
/// <c>MainApplication</c>, iOS <c>AppDelegate</c>, Windows <c>App</c>, …)
/// funnels into <see cref="CreateMauiApp"/>, so this single method is the
/// one place to change app-wide wiring: root App, fonts, Blazor WebView,
/// and the FinPlan services (database + camera).
/// </summary>
public static class MauiProgram
{
    /// <summary>
    /// Builds the MAUI application.
    /// Steps: (1) register the MAUI <c>App</c> root and the OpenSans font,
    /// (2) enable the Blazor WebView, (3) register FinPlan's two services —
    /// the local SQLite repository and the camera capture abstraction —
    /// (4) add dev-time tooling in DEBUG, then build.
    /// </summary>
    public static MauiApp CreateMauiApp()
    {
        // Create the MAUI application builder (platform host, DI container, logging).
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>() // App.xaml — creates the single Window hosting MainPage
            .ConfigureFonts(fonts =>
            {
                // Register the bundled OpenSans font under a friendly family name
                // so XAML/Blazor can use font-family="OpenSansRegular".
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
            });

        // Mount the Blazor interactive engine inside the WebView (MainPage).
        builder.Services.AddMauiBlazorWebView();

        // --- FinPlan services (component DI; no ViewModels) ---
        // Local SQLite persistence in the app's private data directory.
        // Registered as a singleton: one connection string / db path for the
        // whole app; each repository call opens and disposes its own connection.
        builder.Services.AddSingleton(sp => new FinanceDatabase(
            () => Path.Combine(FileSystem.AppDataDirectory, "finplan.db3")));
        // Device capability: camera capture (MAUI MediaPicker), consumed by Blazor components.
        // Interface indirection keeps .razor files free of any MAUI platform types.
        builder.Services.AddSingleton<IReceiptCapture, ReceiptCaptureService>();

#if DEBUG
        // Blazor dev tools (inspect component tree in the WebView) + console debug logging.
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
