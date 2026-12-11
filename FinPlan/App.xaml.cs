namespace FinPlan;

/// <summary>
/// MAUI application root (XAML: <c>App.xaml</c>). Owns the app lifecycle and
/// creates the single window. All real UI lives inside the Blazor WebView
/// hosted by <see cref="MainPage"/>; this class just wires the window.
/// </summary>
public partial class App : Application
{
    /// <summary>Initializes the XAML resources declared in <c>App.xaml</c>.</summary>
    public App()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Called by MAUI when the app starts. Creates the app's only window:
    /// a <see cref="MainPage"/> (BlazorWebView host) titled "FinPlan".
    /// </summary>
    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new MainPage()) { Title = "FinPlan" };
    }
}
