using System.Runtime.InteropServices;
namespace FilmScannerPi;
public class CameraService : IDisposable
{
	private readonly CameraSession camera = CameraSession.Create();
	private readonly Lock captureQueueLock = new();
	private Task captureQueueTail = Task.CompletedTask;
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
	public Task<byte[]> CaptureImage()
	{
		lock (captureQueueLock)
		{
			Task previousCapture = captureQueueTail;
			TaskCompletionSource nextCapture = new(TaskCreationOptions.RunContinuationsAsynchronously);
			captureQueueTail = nextCapture.Task;
			return CaptureImageAfterAsync(previousCapture, nextCapture);
		}
	}

	private async Task<byte[]> CaptureImageAfterAsync(Task previousCapture, TaskCompletionSource nextCapture)
	{
		await previousCapture.ConfigureAwait(false);
		try
		{
			return await CaptureImageCore().ConfigureAwait(false);
		}
		finally
		{
			nextCapture.SetResult();
		}
	}

	private async Task<byte[]> CaptureImageCore()
	{
		int id = Interlocked.Increment(ref captureId);
		Console.WriteLine($"Capture start {id}");

		TaskCompletionSource<byte[]> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
		captureTaskCompletionSource = tcs;

		camera.CaptureFrame();
		byte[] frame = await tcs.Task.ConfigureAwait(false);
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