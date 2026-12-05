using System.Text.Json;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Widget;
using Boom.Remake.Assets;
using Org.Libsdl.App;
using AndroidUri = Android.Net.Uri;
using JavaException = Java.Lang.Exception;

namespace Boom.Remake.Android;

[Activity(
    Name = "com.yuutatsubasa.boomtrilogy.MainActivity",
    Label = AndroidSession.TITLE,
    MainLauncher = true,
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    Theme = "@android:style/Theme.NoTitleBar.Fullscreen")]
public sealed class MainActivity : SDLActivity
{
    private const int IMPORT_REQUEST_CODE = 1001, IDLE = 0, ACTIVE = 1;
    private const string ANY_MIME = "*/*";
    private const string IMPORT_CANCELLED = "Bundle import cancelled.";
    private const string IMPORT_IN_PROGRESS = "Importing and verifying bundle...";
    private const string IMPORT_FAILED_PREFIX = "Bundle import failed: ";
    private static readonly string[] LIBRARIES = ["SDL3"];
    private AndroidSession? _session;
    private int _importing;

    private string _BundlePath() => Path.Combine(FilesDir!.AbsolutePath, LocalBundleReader.DEFAULT_FILE);

    protected override string[] GetLibraries() => LIBRARIES;

    protected override void Main()
    {
        _session = new(_BundlePath(), _RequestImport, _ShowToast);
        try { _session.Run(); }
        finally { _session = null; }
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        if (requestCode != IMPORT_REQUEST_CODE)
        {
            base.OnActivityResult(requestCode, resultCode, data);
            return;
        }

        if (resultCode != Result.Ok || data?.Data is not { } uri)
        {
            Volatile.Write(ref _importing, IDLE);
            _ShowToast(IMPORT_CANCELLED);
            return;
        }

        _ShowToast(IMPORT_IN_PROGRESS);
        _ = Task.Run(() => _ImportUri(uri));
    }

    private void _RequestImport()
    {
        if (Interlocked.CompareExchange(ref _importing, ACTIVE, IDLE) != IDLE)
            return;

        RunOnUiThread(() =>
        {
            try
            {
                using var intent = new Intent(Intent.ActionOpenDocument);
                intent.AddCategory(Intent.CategoryOpenable);
                intent.SetType(ANY_MIME);
                StartActivityForResult(intent, IMPORT_REQUEST_CODE);
            }
            catch (ActivityNotFoundException error)
            {
                Volatile.Write(ref _importing, IDLE);
                _ShowToast(IMPORT_FAILED_PREFIX + error.Message);
            }
        });
    }

    private void _ImportUri(AndroidUri uri)
    {
        try
        {
            using var source = ContentResolver?.OpenInputStream(uri);
            if (source == null)
                throw new IOException("Could not open selected document.");

            LocalBundleStore.Import(source, _BundlePath());
            _session?.NotifyImported();
            _ShowToast(AndroidSession.READY_MESSAGE);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or JsonException
            or UnauthorizedAccessException or JavaException)
        {
            _ShowToast(IMPORT_FAILED_PREFIX + error.Message);
        }
        finally { Volatile.Write(ref _importing, IDLE); }
    }

    private void _ShowToast(string message) => RunOnUiThread(() =>
    {
        using var toast = Toast.MakeText(this, message, ToastLength.Short);
        toast?.Show();
    });
}
