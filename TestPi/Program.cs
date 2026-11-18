using System.Runtime.InteropServices;
using TestPi;

using CameraSession camera = CameraSession.Create();
camera.Initialize();
camera.Open();
camera.SetCallback((data, size, width, height) =>
{
	byte[] frame = new byte[size];
	Marshal.Copy(data, frame, 0, size);
	Console.WriteLine($"Received frame: {width}x{height}, size: {size} bytes");
});

camera.CaptureFrame();
Thread.Sleep(1000);
camera.CaptureFrame();