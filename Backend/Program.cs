using Backend;
using Backend.DummyServices;
using System.Net.WebSockets;
using Common;
using static Backend.ArduinoCommands;

ICameraService cameraService = new CameraService();
II2cService i2cService = new I2cService();
i2cService.SetAddress(0x10);

ConfigManager.SubscribeToChange<bool>("PlotterEnabled", value =>
	i2cService.SendCommand(REPORT_PLOTTER_INFO, value)
);

ConfigManager.SubscribeToChange<FilmType>("FilmType", value =>
	i2cService.SendCommand(value == FilmType.Super8 ? SET_SUPER_8 : SET_REGULAR_8)
);

ConfigManager.SubscribeToChange<int>("PTLevel", value =>
	i2cService.SendCommand(SET_PT_LEVEL, value)
);

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
WebApplication app = builder.Build();
app.UseWebSockets();

app.Map("/ws", async context =>
{
	if (context.WebSockets.IsWebSocketRequest)
	{
		WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
		await Backend.WebSocketManager.HandleSocket(socket);
	}
	else
	{
		context.Response.StatusCode = 400;
	}
});

bool isRunning = false;

Backend.WebSocketManager.Start += async () =>
{
	if (isRunning) return;
	isRunning = true;
	await CaptureLoop();
};
Backend.WebSocketManager.Stop += () => isRunning = false;

i2cService.SendCommand(RESET_CONTROLLER);
i2cService.SendCommand(VERSION_ID);
i2cService.SendCommand(REPORT_PLOTTER_INFO, ConfigManager.GetSetting<bool>("PlotterEnabled"));

async Task CaptureLoop()
{
	while (isRunning)
	{
		byte[] imageData = cameraService.CaptureImage();
		Console.WriteLine($"Captured image of size: {imageData.Length} bytes");
		Backend.WebSocketManager.UpdateImage(imageData);
		await Task.Delay(500); // Capture every 500ms
	}
}

app.Run();
