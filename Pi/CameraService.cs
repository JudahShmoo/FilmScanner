using System.Runtime.InteropServices;
namespace FilmScannerPi;
public class CameraService : IDisposable
{
	private readonly CameraSession camera = CameraSession.Create();
	private TaskCompletionSource<byte[]>? captureTaskCompletionSource;

	public CameraService()
	{
		camera.Initialize();
		camera.Open();

		camera.SetCallback((data, size, _, _) =>
		{
            int id = Interlocked.Increment(ref callbackId);
            Console.WriteLine($"Callback {id} size={size}");

            byte[] frameData = new byte[size];
			Marshal.Copy(data, frameData, 0, size);

			captureTaskCompletionSource?.SetResult(frameData);
		});
	}

	private int captureId;
	private int callbackId;
	public async Task<byte[]> CaptureImage()
	{
		int id = Interlocked.Increment(ref captureId);
		Console.WriteLine($"Capture start {id}");

		if (captureTaskCompletionSource != null && !captureTaskCompletionSource.Task.IsCompleted)
			throw new InvalidOperationException("A capture is already in progress.");

		TaskCompletionSource<byte[]> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
		captureTaskCompletionSource = tcs;

		camera.CaptureFrame();
		byte[] frame = await tcs.Task;
		Console.WriteLine($"Capture complete {id}");
		return frame;
	}

	public void SetExposureTime(ushort exposureTimeUs) => camera.SetExposureTime(exposureTimeUs);

	public void Dispose()
	{
		camera.Dispose();
		GC.SuppressFinalize(this);
	}
}