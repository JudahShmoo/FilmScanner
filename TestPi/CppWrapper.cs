using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace TestPi;

public sealed class CameraDngSettings
{
    public uint[] BlackLevel { get; set; } = [0, 0, 0, 0];
    public uint WhiteLevel { get; set; } = 4095;
    public uint[] AsShotNeutral { get; set; } = [1, 1, 1];
    public int[] ColorMatrixNumerators { get; set; } = [1, 0, 0, 0, 1, 0, 0, 0, 1];
    public int[] ColorMatrixDenominators { get; set; } = [1, 1, 1, 1, 1, 1, 1, 1, 1];

    internal unsafe NativeCameraDngSettings ToNative()
    {
        if (BlackLevel.Length != 4 || AsShotNeutral.Length != 3 ||
            ColorMatrixNumerators.Length != 9 || ColorMatrixDenominators.Length != 9)
        {
            throw new ArgumentException("DNG settings arrays have invalid lengths.");
        }

        NativeCameraDngSettings native = new()
        {
            WhiteLevel = WhiteLevel
        };

        for (int i = 0; i < 4; i++)
        {
            native.BlackLevel[i] = BlackLevel[i];
        }

        for (int i = 0; i < 3; i++)
        {
            native.AsShotNeutral[i] = AsShotNeutral[i];
        }

        for (int i = 0; i < 9; i++)
        {
            native.ColorMatrixNumerators[i] = ColorMatrixNumerators[i];
            native.ColorMatrixDenominators[i] = ColorMatrixDenominators[i];
        }

        return native;
    }
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NativeCameraDngSettings
{
    public fixed uint BlackLevel[4];
    public uint WhiteLevel;
    public fixed uint AsShotNeutral[3];
    public fixed int ColorMatrixNumerators[9];
    public fixed int ColorMatrixDenominators[9];
}

internal sealed partial class CameraSession(CameraSessionHandle handle) : IDisposable
{
    private readonly CameraSessionHandle handle = handle;
    public static CameraSession Create()
    {
        CameraSessionHandle handle = NativeMethods.Create();
        if (handle.IsInvalid)
        {
            handle.Dispose();
            throw new InvalidOperationException("Failed to create the camera session.");
        }

        return new CameraSession(handle);
    }

    public void Initialize() => EnsureSuccess(NativeMethods.Initialize(handle), "initialize the camera manager");

    public void SetDngSettings(CameraDngSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        NativeCameraDngSettings nativeSettings = settings.ToNative();
        EnsureSuccess(
            NativeMethods.SetDngSettings(handle, ref nativeSettings),
            "set DNG settings");
    }

    public void Open() => EnsureSuccess(NativeMethods.Open(handle), "open the camera");

    public void TakePhoto(int photoIndex) => EnsureSuccess(
        NativeMethods.TakePhoto(handle, photoIndex),
        $"capture photo {photoIndex}"
    );

    public void Dispose()
    {
        NativeMethods.Close(handle);
        handle.Dispose();
    }

    private static void EnsureSuccess(int result, string operation)
    {
        if (result == 0) throw new InvalidOperationException($"Failed to {operation}.");
    }

    private static partial class NativeMethods
    {
        [LibraryImport("CameraHelper", EntryPoint = "camera_session_create")]
        [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
        internal static partial CameraSessionHandle Create();

        [LibraryImport("CameraHelper", EntryPoint = "camera_session_initialize")]
        [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
        internal static partial int Initialize(CameraSessionHandle session);

        [LibraryImport("CameraHelper", EntryPoint = "camera_session_set_dng_settings")]
        [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
        internal static partial int SetDngSettings(CameraSessionHandle session, ref NativeCameraDngSettings settings);

        [LibraryImport("CameraHelper", EntryPoint = "camera_session_open")]
        [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
        internal static partial int Open(CameraSessionHandle session);

        [LibraryImport("CameraHelper", EntryPoint = "camera_session_take_photo")]
        [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
        internal static partial int TakePhoto(CameraSessionHandle session, int photoIndex);

        [LibraryImport("CameraHelper", EntryPoint = "camera_session_close")]
        [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
        internal static partial void Close(CameraSessionHandle session);
    }
}

internal sealed partial class CameraSessionHandle() : SafeHandle(IntPtr.Zero, ownsHandle: true)
{
    public override bool IsInvalid => handle == IntPtr.Zero;

    protected override bool ReleaseHandle()
    {
        NativeMethods.Destroy(handle);
        return true;
    }

    private static partial class NativeMethods
    {
        [LibraryImport("CameraHelper", EntryPoint = "camera_session_destroy")]
        [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
        internal static partial void Destroy(IntPtr session);
    }
}
