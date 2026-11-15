using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace TestPi;

internal sealed partial class CameraSession() : SafeHandle(IntPtr.Zero, ownsHandle: true)
{
    public override bool IsInvalid => handle == IntPtr.Zero;

    protected override bool ReleaseHandle()
	{
		NativeMethods.Close(this);
		NativeMethods.Destroy(handle);
        return true;
    }

    public static CameraSession Create()
	{
		CameraSession handle = NativeMethods.Create();
		if (handle.IsInvalid)
		{
			handle.Dispose();
			throw new InvalidOperationException("Failed to create the camera session.");
		}
		return handle;
	}

    public void Initialize() => EnsureSuccess(NativeMethods.Initialize(this), "initialize the camera manager");
    public void Open() => EnsureSuccess(NativeMethods.Open(this), "open the camera");
	public void CaptureFrame() => EnsureSuccess(NativeMethods.CaptureFrame(this), "capture a frame");
	public void EndFile() => NativeMethods.EndFile(this);

	private static void EnsureSuccess(int result, string operation)
	{
		if (result == 0) throw new InvalidOperationException($"Failed to {operation}.");
	}

	private static partial class NativeMethods
    {
        [LibraryImport("CameraHelper", EntryPoint = "camera_session_destroy")]
        [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
        internal static partial void Destroy(IntPtr session);

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_create")]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial CameraSession Create();

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_initialize")]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int Initialize(CameraSession session);

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_open")]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int Open(CameraSession session);

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_capture_frame")]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int CaptureFrame(CameraSession session);

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_end_file")]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void EndFile(CameraSession session);

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_close")]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void Close(CameraSession session);
	}
}
