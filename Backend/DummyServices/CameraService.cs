namespace Backend.DummyServices;

public class CameraService : ICameraService
{
	int index = 0;

	public byte[] CaptureImage()
	{
		Console.WriteLine("[MOCK CAMERA] Capture");
		Thread.Sleep(600); // Simulate delay
		return File.ReadAllBytes(++index % 2 == 0 ? "DummyServices/fake1.jpg" : "DummyServices/fake2.jpg");
	}
}