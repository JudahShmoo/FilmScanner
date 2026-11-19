namespace Backend;
public interface ICameraService
{
	Task<byte[]> CaptureImage();
}