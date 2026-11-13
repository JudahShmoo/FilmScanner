using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace TestPi;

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
