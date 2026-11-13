using System.Runtime.InteropServices;

using CameraSession camera = CameraSession.Create();
camera.Initialize();
camera.Open();

const int totalPhotos = 5;
for (int photoIndex = 1; photoIndex <= totalPhotos; photoIndex++)
{
	Console.WriteLine($"Taking photo {photoIndex} of {totalPhotos}...");
	camera.TakePhoto(photoIndex);
}
 
internal sealed partial class CameraSession : IDisposable
{
	private readonly CameraSessionHandle handle;

	private CameraSession(CameraSessionHandle handle)
	{
		this.handle = handle;
	}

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
		[UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
		internal static partial CameraSessionHandle Create();

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_initialize")]
		[UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
		internal static partial int Initialize(CameraSessionHandle session);

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_open")]
		[UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
		internal static partial int Open(CameraSessionHandle session);

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_take_photo")]
		[UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
		internal static partial int TakePhoto(CameraSessionHandle session, int photoIndex);

		[LibraryImport("CameraHelper", EntryPoint = "camera_session_close")]
		[UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
		internal static partial void Close(CameraSessionHandle session);
	}
}

internal sealed class CameraSessionHandle : SafeHandle
{
	public CameraSessionHandle() : base(IntPtr.Zero, ownsHandle: true)
	{
	}

	public override bool IsInvalid => handle == IntPtr.Zero;

	protected override bool ReleaseHandle()
	{
		NativeMethods.Destroy(handle);
		return true;
	}

	private static class NativeMethods
	{
		[DllImport("CameraHelper", EntryPoint = "camera_session_destroy", CallingConvention = CallingConvention.Cdecl)]
		internal static extern void Destroy(IntPtr session);
	}
}
