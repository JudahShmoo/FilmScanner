using TestPi;

using CameraSession camera = CameraSession.Create();
camera.Initialize();
camera.Open();

const int totalPhotos = 2;
for (int photoIndex = 1; photoIndex <= totalPhotos; photoIndex++)
{
	Console.WriteLine($"Taking photo {photoIndex} of {totalPhotos}...");
	camera.TakePhoto(photoIndex);
}