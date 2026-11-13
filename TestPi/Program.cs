using TestPi;

using CameraSession camera = CameraSession.Create();
camera.Initialize();

camera.SetDngSettings(new CameraDngSettings
{
    BlackLevel = [64, 64, 64, 64],
    WhiteLevel = 4095,
    AsShotNeutral = [1, 1, 1],
    ColorMatrixNumerators = [1, 0, 0, 0, 1, 0, 0, 0, 1],
    ColorMatrixDenominators = [1, 1, 1, 1, 1, 1, 1, 1, 1]
});
camera.Open();

const int totalPhotos = 3;
for (int photoIndex = 1; photoIndex <= totalPhotos; photoIndex++)
{
	Console.WriteLine($"Taking photo {photoIndex} of {totalPhotos}...");
	camera.TakePhoto(photoIndex);
}