using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Boom.Remake.Assets;
using Foundation;
using UIKit;
using UniformTypeIdentifiers;

namespace Boom.Remake.iOS;

internal sealed class IosDocumentPicker(string bundlePath, Action onImported)
{
    private const int IDLE = 0, ACTIVE = 1;
    private const string ERROR_TITLE = "Bundle Import Failed", OK_LABEL = "OK";
    private const string MISSING_PATH = "Could not resolve selected document path.";
    private static readonly UTType[] ALLOWED_TYPES = [UTTypes.Item];
    private readonly string _bundlePath = bundlePath;
    private readonly Action _onImported = onImported;
    private UIDocumentPickerViewController? _activePicker;
    private int _importing;

    public void RequestImport()
    {
        if (Interlocked.CompareExchange(ref _importing, ACTIVE, IDLE) != IDLE)
            return;

        NSRunLoop.Main.BeginInvokeOnMainThread(_PresentPicker);
    }

    public static void ExcludeFromBackup(string path)
    {
        if (!File.Exists(path))
            return;

        using var url = NSUrl.FromFilename(path);
        using var excluded = NSNumber.FromBoolean(true);
        if (url.SetResource(NSUrl.IsExcludedFromBackupKey, excluded, out var error))
            return;

        Console.Error.WriteLine($"Could not exclude {path} from iOS backup: {error?.LocalizedDescription}");
    }

    private void _PresentPicker()
    {
        var presenter = _TopController();
        if (presenter == null)
        {
            Volatile.Write(ref _importing, IDLE);
            return;
        }

        var picker = new UIDocumentPickerViewController(ALLOWED_TYPES, asCopy: false)
        {
            AllowsMultipleSelection = false,
            ModalPresentationStyle = UIModalPresentationStyle.FormSheet
        };
        picker.DidPickDocumentAtUrls += _OnPicked;
        picker.WasCancelled += _OnCancelled;
        _activePicker = picker;
        presenter.PresentViewController(picker, true, null);
    }

    private void _OnPicked(object? sender, UIDocumentPickedAtUrlsEventArgs args)
    {
        _ReleasePicker();
        var url = args.Urls.FirstOrDefault();
        if (url == null)
        {
            Volatile.Write(ref _importing, IDLE);
            return;
        }

        _ = Task.Run(() => _ImportUrl(url));
    }

    private void _OnCancelled(object? sender, EventArgs args)
    {
        _ReleasePicker();
        Volatile.Write(ref _importing, IDLE);
    }

    private void _ReleasePicker()
    {
        var picker = _activePicker;
        _activePicker = null;
        if (picker == null)
            return;

        picker.DidPickDocumentAtUrls -= _OnPicked;
        picker.WasCancelled -= _OnCancelled;
    }

    private void _ImportUrl(NSUrl url)
    {
        var secured = url.StartAccessingSecurityScopedResource();
        try
        {
            Exception? failure = null;
            using var coordinator = new NSFileCoordinator();
            coordinator.CoordinateRead(url, NSFileCoordinatorReadingOptions.WithoutChanges, out var error,
                coordinatedUrl => failure = _ReadCoordinated(coordinatedUrl));
            if (error != null)
                throw new IOException(error.LocalizedDescription);

            if (failure != null)
                throw failure;

            ExcludeFromBackup(_bundlePath);
            _onImported();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
        {
            _ShowAlert(ERROR_TITLE, error.Message);
        }
        finally
        {
            if (secured)
                url.StopAccessingSecurityScopedResource();

            Volatile.Write(ref _importing, IDLE);
        }
    }

    private Exception? _ReadCoordinated(NSUrl coordinatedUrl)
    {
        try
        {
            var sourcePath = coordinatedUrl.Path;
            if (string.IsNullOrEmpty(sourcePath))
                return new IOException(MISSING_PATH);

            using var source = File.OpenRead(sourcePath);
            LocalBundleStore.Import(source, _bundlePath);
            return null;
        }
        catch (Exception caught) when (caught is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
        {
            return caught;
        }
    }

    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP001", Justification = "UIKit owns presented alert controllers and their actions.")]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP004", Justification = "UIKit owns presented alert controllers and their actions.")]
    private static void _ShowAlert(string title, string message) =>
        NSRunLoop.Main.BeginInvokeOnMainThread(() =>
        {
            var presenter = _TopController();
            if (presenter == null)
                return;

            var alert = UIAlertController.Create(title, message, UIAlertControllerStyle.Alert);
            alert.AddAction(UIAlertAction.Create(OK_LABEL, UIAlertActionStyle.Default, null));
            presenter.PresentViewController(alert, true, null);
        });

    private static UIViewController? _TopController()
    {
        var root = UIApplication.SharedApplication.ConnectedScenes
            .OfType<UIWindowScene>()
            .SelectMany(scene => scene.Windows)
            .FirstOrDefault(window => window.IsKeyWindow)?.RootViewController;
        return _DeepestController(root);
    }

    private static UIViewController? _DeepestController(UIViewController? controller) =>
        controller?.PresentedViewController is { } next ? _DeepestController(next) : controller;
}
