using TestPi;

using CameraSession camera = CameraSession.Create();
camera.Initialize();
camera.Open();
camera.StartStreaming();

Console.WriteLine("Camera streaming. Press Enter to stop...");
Console.ReadLine();
