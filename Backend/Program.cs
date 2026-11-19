using Backend.Camera;
using System.Net.WebSockets;
using WS = Backend.WebSocketManager;
using static Backend.ArduinoManager;

CameraService cameraService = new();

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
WebApplication app = builder.Build();
app.UseWebSockets();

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

app.Run();