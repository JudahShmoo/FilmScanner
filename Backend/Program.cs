using Backend;
using Backend.Camera;
using Backend.DummyServices;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using WS = Backend.WebSocketManager;
using static Backend.ArduinoManager;

ICameraService cameraService;
try
{
	cameraService = new Backend.Camera.CameraService();
}
catch (DllNotFoundException ex)
{
	Console.WriteLine($"CameraHelper unavailable; using mock camera: {ex.Message}");
	cameraService = new Backend.DummyServices.CameraService();
}

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
WebApplication app = builder.Build();
app.UseWebSockets();
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

app.Map("/ws", async context =>
{
	if (context.WebSockets.IsWebSocketRequest)
	{
		WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
		await WS.HandleSocket(socket);
	}
	else
	{
		context.Response.StatusCode = 400;
	}
});

OnScanStopped += WS.StopScan;

OnNewFrame += async () =>
{
	byte[] imageData = await cameraService.CaptureImage();
	WS.UpdateImage(imageData);
	NextFrame();
};

app.MapFallbackToFile("index.html");

app.Run();