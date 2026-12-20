using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace FilmScannerPi;

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal delegate void FrameCallback(nint data, int size, int width, int height);

internal sealed partial class CameraSession : SafeHandle
{
	private FrameCallback? callback;
	private CameraSession(IntPtr handle) : base(handle, ownsHandle: true) { }
	public override bool IsInvalid => handle == IntPtr.Zero;

	protected override bool ReleaseHandle()
	{
		NativeMethods.Close(handle);
		callback = null;
		NativeMethods.Destroy(handle);
		return true;
	}

	public static CameraSession Create()
	{
		IntPtr nativeHandle = NativeMethods.Create();
		if (nativeHandle == IntPtr.Zero)
		{
			throw new InvalidOperationException("Failed to create the camera session.");
		}

		return new CameraSession(nativeHandle);
	}

	public void Initialize() => EnsureSuccess(NativeMethods.Initialize(this), "initialize the camera manager");
	public void Open() => EnsureSuccess(NativeMethods.Open(this), "open the camera");
	public void SetCallback(FrameCallback? callback)
	{
		EnsureSuccess(NativeMethods.SetCallback(this, callback), "set the frame callback");
		this.callback = callback;
	}

	public void CaptureFrame() => EnsureSuccess(NativeMethods.CaptureFrame(this), "capture a frame");
	public void SetExposureTime(ushort exposureTimeUs) => EnsureSuccess(NativeMethods.SetExposureTime(this, exposureTimeUs), "set the exposure time");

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
		internal static partial IntPtr Create();

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_initialize")]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int Initialize(CameraSession session);

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_open")]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int Open(CameraSession session);

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_set_callback")]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int SetCallback(CameraSession session, [MarshalAs(UnmanagedType.FunctionPtr)] FrameCallback? callback);

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_capture_frame")]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int CaptureFrame(CameraSession session);

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_set_exposure_time")]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int SetExposureTime(CameraSession session, ushort exposureTimeUs);

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_close")]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void Close(IntPtr session);
	}
}
