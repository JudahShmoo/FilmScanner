using Backend;
using Backend.DummyServices;
using System.Net.WebSockets;
using WS = Backend.WebSocketManager;
using static Backend.ArduinoManager;

ICameraService cameraService = new CameraService();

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

WS.Start += StartScan;
WS.Stop += StopScan;
OnScanStopped += WS.StopScan;

OnNewFrame += () =>
{
	byte[] imageData = cameraService.CaptureImage();
	WS.UpdateImage(imageData);
	NextFrame();
};

app.Run();