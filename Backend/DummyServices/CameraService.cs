namespace Backend.DummyServices;

public class CameraService : ICameraService
{
	int index = 0;

	public async Task<byte[]> CaptureImage()
	{
		Console.WriteLine("[MOCK CAMERA] Capture");
		await Task.Delay(600); // Simulate delay
		return File.ReadAllBytes(++index % 2 == 0 ? "DummyServices/fake1.jpg" : "DummyServices/fake2.jpg");
	}
}