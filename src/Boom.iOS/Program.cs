using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.iOS;

public static unsafe class Program
{
    private const string FRAMEWORK = "@rpath/SDL3.framework/SDL3";
    private const int NO_ARGS = 0, SUCCESS = 0;
    private const nint NO_USER_DATA = 0;

    public static void Main()
    {
        NativeLibrary.SetDllImportResolver(typeof(SDL3).Assembly, (_, assembly, path) =>
            NativeLibrary.Load(FRAMEWORK, assembly, path));
        SDL_RunApp(NO_ARGS, null, &_Run, NO_USER_DATA);
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    private static int _Run(int argc, byte** argv)
    {
        IosSession.Run();
        return SUCCESS;
    }
}
