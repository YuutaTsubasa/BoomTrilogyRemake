using Android.App;
using Android.Content.PM;
using Org.Libsdl.App;

namespace Boom.Remake.Android;

[Activity(
    Name = "com.yuutatsubasa.boomtrilogy.MainActivity",
    Label = AndroidSession.TITLE,
    MainLauncher = true,
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    Theme = "@android:style/Theme.NoTitleBar.Fullscreen")]
public sealed class MainActivity : SDLActivity
{
    private static readonly string[] LIBRARIES = ["SDL3"];

    protected override string[] GetLibraries() => LIBRARIES;

    protected override void Main() => AndroidSession.Run();
}
