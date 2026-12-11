namespace FinPlan;

/// <summary>
/// The single MAUI content page (XAML: <c>MainPage.xaml</c>). Its entire body
/// is a <c>BlazorWebView</c> that hosts <c>wwwroot/index.html</c> and mounts
/// <c>Components/App.razor</c> as the root component — i.e. this page is the
/// bridge between the MAUI shell and the whole Blazor UI (pages, router, layout).
/// No page-specific code is needed here; all behavior is in the .razor tree.
/// </summary>
public partial class MainPage : ContentPage
{
    /// <summary>Initializes the XAML declared in <c>MainPage.xaml</c> (the BlazorWebView).</summary>
    public MainPage()
    {
        InitializeComponent();
    }
}
