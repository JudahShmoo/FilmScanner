using System.Runtime.InteropServices;
using ProcessRaw;
using TestPi;

int imageIndex = 0;

List<Task> runningCallbacks = [];

using CameraSession camera = CameraSession.Create();
camera.Initialize();
camera.Open();
camera.SetCallback((data, size, width, height) =>
{
	byte[] frameData = new byte[size];
	Marshal.Copy(data, frameData, 0, size);

    Task thisTask = Task.Run(() =>
    {
        int myIndex = Interlocked.Increment(ref imageIndex);
        Frame frame = new(frameData)
        {
            ColorFilterArray = new ColorFilterArray(ColorEnum.Red, ColorEnum.Green, ColorEnum.Green, ColorEnum.Blue),
            BitsPerSample = 16,
            BlackLevel = 0x100,
            WhiteLevel = 0xFFFF,

            RedGain = 2.3f,
            BlueGain = 1.9f
        };

        File.WriteAllBytes($"frame_{myIndex}.dng", frame.ToDNG());
        File.WriteAllBytes($"preview_{myIndex}.png", frame.ToPng());

        imageIndex++;
    });
    runningCallbacks.Add(thisTask);
    thisTask.ContinueWith(_ => runningCallbacks.Remove(thisTask));
});


camera.CaptureFrame();
Thread.Sleep(1000);
camera.CaptureFrame();

await Task.WhenAll(runningCallbacks);