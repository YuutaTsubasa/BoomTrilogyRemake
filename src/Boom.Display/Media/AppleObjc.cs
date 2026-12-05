using System.Runtime.InteropServices;
using System.Text;

namespace Boom.Remake.Display.Media;

[Flags]
internal enum CmTimeFlags : uint
{
    Valid = 1u
}

[StructLayout(LayoutKind.Sequential)]
internal readonly struct CmTime
{
    public readonly long Value;
    public readonly int Timescale;
    public readonly CmTimeFlags Flags;
    public readonly long Epoch;
}

[StructLayout(LayoutKind.Sequential)]
internal readonly struct CmTimeRange
{
    public readonly CmTime Start;
    public readonly CmTime Duration;
}

internal static unsafe partial class AppleObjc
{
    private const string OBJC_LIB = "/usr/lib/libobjc.A.dylib";
    private const string SYSTEM_LIB = "/usr/lib/libSystem.B.dylib";
    private const string CF_LIB = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string FOUNDATION_LIB = "/System/Library/Frameworks/Foundation.framework/Foundation";
    private const string AVF_LIB = "/System/Library/Frameworks/AVFoundation.framework/AVFoundation";
    private const string CM_LIB = "/System/Library/Frameworks/CoreMedia.framework/CoreMedia";
    private const string CV_LIB = "/System/Library/Frameworks/CoreVideo.framework/CoreVideo";
    private const string SYM_POSITIVE_INFINITY = "kCMTimePositiveInfinity";
    private const string SYM_STACK_BLOCK = "_NSConcreteStackBlock";
    private const string NS_STRING = "NSString", NS_NUMBER = "NSNumber", NS_DICTIONARY = "NSDictionary";
    private const string SEL_STRING_UTF8 = "stringWithUTF8String:", SEL_UTF8_STRING = "UTF8String";
    private const string SEL_NUM_UINT = "numberWithUnsignedInt:", SEL_NUM_INT = "numberWithInt:";
    private const string SEL_NUM_DOUBLE = "numberWithDouble:", SEL_NUM_BOOL = "numberWithBool:";
    private const string SEL_DICT = "dictionaryWithObjects:forKeys:count:";
    private const byte ZERO_BYTE = 0, ONE_BYTE = 1;

    private static readonly Lazy<(nint System, nint Avf, nint Cm, nint Cv)> FRAMEWORKS = new(() =>
    {
        _ = NativeLibrary.Load(FOUNDATION_LIB);
        return (NativeLibrary.Load(SYSTEM_LIB), NativeLibrary.Load(AVF_LIB), NativeLibrary.Load(CM_LIB), NativeLibrary.Load(CV_LIB));
    });

    public static void EnsureLoaded() => _ = FRAMEWORKS.Value;
    public static nint StackBlockIsa => NativeLibrary.GetExport(FRAMEWORKS.Value.System, SYM_STACK_BLOCK);
    public static nint AvfSymbol(string symbol) => *(nint*)NativeLibrary.GetExport(FRAMEWORKS.Value.Avf, symbol);
    public static nint CvSymbol(string symbol) => *(nint*)NativeLibrary.GetExport(FRAMEWORKS.Value.Cv, symbol);
    public static CmTime PositiveInfinity => *(CmTime*)NativeLibrary.GetExport(FRAMEWORKS.Value.Cm, SYM_POSITIVE_INFINITY);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_autoreleasePoolPush")]
    public static partial nint PushPool();

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_autoreleasePoolPop")]
    public static partial void PopPool(nint pool);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_retain")]
    private static partial nint _Retain(nint obj);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_release")]
    private static partial void _Release(nint obj);

    [LibraryImport(CF_LIB, EntryPoint = "CFRelease")]
    private static partial void _CfRelease(nint obj);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_getClass")]
    private static partial nint _GetClass(byte* name);

    [LibraryImport(OBJC_LIB, EntryPoint = "sel_registerName")]
    private static partial nint _RegisterSel(byte* name);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    public static partial nint Send(nint target, nint sel);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    public static partial nint Send(nint target, nint sel, nint arg);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    public static partial nint Send(nint target, nint sel, nint arg1, nint arg2);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    public static partial nint SendOut(nint target, nint sel, nint arg1, nint* outError);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    public static partial nint SendIndex(nint target, nint sel, nuint index);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    public static partial nuint SendUInt(nint target, nint sel);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    public static partial nint SendInt(nint target, nint sel);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    public static partial float SendFloat(nint target, nint sel);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    private static partial byte _SendByte(nint target, nint sel);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    public static partial void SendVoid(nint target, nint sel);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    public static partial void SendVoid(nint target, nint sel, nint arg);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    public static partial void SendVoid(nint target, nint sel, nint arg1, nint arg2);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    private static partial void _SendByteArg(nint target, nint sel, byte value);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    public static partial void SendTimeRange(nint target, nint sel, CmTimeRange range);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    private static partial nint _SendUtf8(nint target, nint sel, byte* utf8);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    private static partial nint _SendUIntArg(nint target, nint sel, uint value);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    private static partial nint _SendIntArg(nint target, nint sel, int value);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    private static partial nint _SendDoubleArg(nint target, nint sel, double value);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    private static partial nint _SendBoolArgReturn(nint target, nint sel, byte value);

    [LibraryImport(OBJC_LIB, EntryPoint = "objc_msgSend")]
    private static partial nint _SendDictionary(nint target, nint sel, nint* values, nint* keys, nuint count);

    [LibraryImport(CM_LIB, EntryPoint = "CMTimeMakeWithSeconds")]
    public static partial CmTime TimeWithSeconds(double seconds, int timescale);

    [LibraryImport(CM_LIB, EntryPoint = "CMTimeRangeMake")]
    public static partial CmTimeRange TimeRangeFrom(CmTime start, CmTime duration);

    [LibraryImport(CM_LIB, EntryPoint = "CMSampleBufferGetDuration")]
    public static partial CmTime SampleDuration(nint sample);

    [LibraryImport(CM_LIB, EntryPoint = "CMSampleBufferGetImageBuffer")]
    public static partial nint SampleImageBuffer(nint sample);

    [LibraryImport(CM_LIB, EntryPoint = "CMSampleBufferGetDataBuffer")]
    public static partial nint SampleDataBuffer(nint sample);

    [LibraryImport(CM_LIB, EntryPoint = "CMBlockBufferGetDataLength")]
    public static partial nuint BlockLength(nint block);

    [LibraryImport(CM_LIB, EntryPoint = "CMBlockBufferCopyDataBytes")]
    public static partial int BlockCopy(nint block, nuint offset, nuint length, void* destination);

    [LibraryImport(CV_LIB, EntryPoint = "CVPixelBufferLockBaseAddress")]
    public static partial int LockBuffer(nint buffer, ulong flags);

    [LibraryImport(CV_LIB, EntryPoint = "CVPixelBufferUnlockBaseAddress")]
    public static partial int UnlockBuffer(nint buffer, ulong flags);

    [LibraryImport(CV_LIB, EntryPoint = "CVPixelBufferGetWidth")]
    public static partial nuint BufferWidth(nint buffer);

    [LibraryImport(CV_LIB, EntryPoint = "CVPixelBufferGetHeight")]
    public static partial nuint BufferHeight(nint buffer);

    [LibraryImport(CV_LIB, EntryPoint = "CVPixelBufferGetPlaneCount")]
    public static partial nuint BufferPlaneCount(nint buffer);

    [LibraryImport(CV_LIB, EntryPoint = "CVPixelBufferGetBaseAddressOfPlane")]
    public static partial nint PlaneBase(nint buffer, nuint plane);

    [LibraryImport(CV_LIB, EntryPoint = "CVPixelBufferGetBytesPerRowOfPlane")]
    public static partial nuint PlaneBytesPerRow(nint buffer, nuint plane);

    public static nint Retain(nint obj) => obj == nint.Zero ? nint.Zero : _Retain(obj);

    public static void Release(nint obj)
    {
        if (obj == nint.Zero)
            return;

        _Release(obj);
    }

    public static void CfRelease(nint obj)
    {
        if (obj == nint.Zero)
            return;

        _CfRelease(obj);
    }

    public static bool SendBool(nint target, nint sel) => _SendByte(target, sel) != ZERO_BYTE;
    public static void SendBoolArg(nint target, nint sel, bool value) => _SendByteArg(target, sel, value ? ONE_BYTE : ZERO_BYTE);

    public static nint Class(string name)
    {
        var bytes = _NullTerminated(name);
        fixed (byte* ptr = bytes)
            return _GetClass(ptr);
    }

    public static nint Sel(string name)
    {
        var bytes = _NullTerminated(name);
        fixed (byte* ptr = bytes)
            return _RegisterSel(ptr);
    }

    public static nint NsString(string text)
    {
        var bytes = _NullTerminated(text);
        fixed (byte* ptr = bytes)
            return _SendUtf8(Class(NS_STRING), Sel(SEL_STRING_UTF8), ptr);
    }

    public static string? Utf8(nint nsString)
    {
        if (nsString == nint.Zero)
            return null;

        var utf8 = Send(nsString, Sel(SEL_UTF8_STRING));
        return utf8 == nint.Zero ? null : Marshal.PtrToStringUTF8(utf8);
    }

    public static nint NsNumberUInt(uint value) => _SendUIntArg(Class(NS_NUMBER), Sel(SEL_NUM_UINT), value);
    public static nint NsNumberInt(int value) => _SendIntArg(Class(NS_NUMBER), Sel(SEL_NUM_INT), value);
    public static nint NsNumberDouble(double value) => _SendDoubleArg(Class(NS_NUMBER), Sel(SEL_NUM_DOUBLE), value);
    public static nint NsNumberBool(bool value) => _SendBoolArgReturn(Class(NS_NUMBER), Sel(SEL_NUM_BOOL), value ? ONE_BYTE : ZERO_BYTE);

    public static nint NsDictionary(nint[] keys, nint[] values)
    {
        fixed (nint* keyPtr = keys)
        fixed (nint* valPtr = values)
            return _SendDictionary(Class(NS_DICTIONARY), Sel(SEL_DICT), valPtr, keyPtr, (nuint)keys.Length);
    }

    private static byte[] _NullTerminated(string text)
    {
        var count = Encoding.UTF8.GetByteCount(text);
        var bytes = new byte[count + ONE_BYTE];
        Encoding.UTF8.GetBytes(text, bytes);
        return bytes;
    }
}
