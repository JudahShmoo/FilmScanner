using System.Runtime.InteropServices;
namespace Backend.Camera;
public class CameraService : IDisposable, ICameraService
{
    private readonly CameraSession camera = CameraSession.Create();
    private TaskCompletionSource<byte[]>? captureTaskCompletionSource;

    public CameraService()
    {
        camera.Initialize();
        camera.Open();

        camera.SetCallback((data, size, _, _) =>
        {
            byte[] frameData = new byte[size];
            Marshal.Copy(data, frameData, 0, size);

            captureTaskCompletionSource?.SetResult(frameData);
        });
    }

    public async Task<byte[]> CaptureImage()
    {
        if (captureTaskCompletionSource != null && !captureTaskCompletionSource.Task.IsCompleted)
            throw new InvalidOperationException("A capture is already in progress.");

        TaskCompletionSource<byte[]> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        captureTaskCompletionSource = tcs;

        camera.CaptureFrame();
        return await tcs.Task;
    }

    public void Dispose()
    {
        camera.Dispose();
        GC.SuppressFinalize(this);
    }
}