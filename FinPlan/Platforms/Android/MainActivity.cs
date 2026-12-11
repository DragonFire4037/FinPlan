using Android.App;
using Android.Content.PM;
using Android.OS;

namespace FinPlan;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    private static readonly string[] Permissions = { Android.Manifest.Permission.Camera };
    private const int CameraPermissionCode = 12345;

    /// <summary>
    /// Request CAMERA and CAMERA2 runtime permissions on app launch.
    /// MAUI's WebView can't request native Android permissions itself, so this MUST be done
    /// in MainActivity before MediaPicker is ever used.
    /// </summary>
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        RequestCameraPermissions();
    }

    private void RequestCameraPermissions()
    {
        RequestPermissions(Permissions, CameraPermissionCode);
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, [Android.Runtime.GeneratedEnum] Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        // If granted, MAUI MediaPicker will work on the next capture attempt;
        // if denied, the UI falls back to the photo gallery picker.
    }
}
