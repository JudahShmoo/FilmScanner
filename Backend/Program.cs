using Backend;
using Backend.DummyServices;
using Common;
using System.Net.WebSockets;
using static Backend.ArduinoCommands;
using Rsp = Backend.ArduinoResponses;
using WS = Backend.WebSocketManager;
using static Backend.ConfigManager;

ICameraService cameraService = new CameraService();
II2cService i2c = new I2cService();
i2c.SetAddress(0x10);

SubscribeToChange<bool>("PlotterEnabled", value =>
	i2c.SendCommand(REPORT_PLOTTER_INFO, value)
);

SubscribeToChange<FilmType>("FilmType", value =>
	i2c.SendCommand(value == FilmType.Super8 ? SET_SUPER_8 : SET_REGULAR_8)
);

SubscribeToChange<int>("PTLevel", value =>
	i2c.SendCommand(SET_PT_LEVEL, value)
);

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

bool recentError = false;

WS.Start += () => i2c.SendCommand(START_SCAN);
WS.Stop += () => i2c.SendCommand(STOP_SCAN);

i2c.SendCommand(RESET_CONTROLLER);
i2c.SendCommand(REPORT_PLOTTER_INFO, GetSetting<bool>("PlotterEnabled"));

void HandleResponse((byte rsp, int p1, int p2) msg)
{
	switch ((Rsp)msg.rsp)
	{
		case Rsp.FORCE_INIT:
			i2c.SendCommand(SET_PT_LEVEL, GetSetting<bool>("AutoPTLevel") ? 0 : GetSetting<int>("PTLevel"));
			i2c.SendCommand(SET_MIN_FRAME_STEPS, GetSetting<bool>("AutoFrameSteps") ? 0 : GetSetting<int>("StepsPerFrame"));
			i2c.SendCommand(GetSetting<FilmType>("FilmType") == FilmType.Super8 ? SET_SUPER_8 : SET_REGULAR_8);
			i2c.SendCommand(SET_FRAME_FINE_TUNE, GetSetting<int>("FrameFineTune"));
			i2c.SendCommand(SET_EXTRA_STEPS, GetSetting<int>("ExtraSteps"));
			i2c.SendCommand(SET_SCAN_SPEED, GetSetting<int>("ScanSpeed"));
			break;
		case Rsp.FRAME_AVAILABLE:
			HandleFrameAvailable(msg.p1, msg.p2);
			break;
		case Rsp.SCAN_ERROR:
			Console.WriteLine($"Received SCAN_ERROR response from Arduino: ({msg.p1}, {msg.p2})");
			if (recentError)
			{
				Console.WriteLine("Too many errors in a short time. Stopping scan.");
				i2c.SendCommand(STOP_SCAN);
				WS.StopScan();
			}
			else
			{
				recentError = true;
				Task.Run(async () =>
				{
					await Task.Delay(5000);
					recentError = false;
				});
			}
			break;
		case Rsp.REWIND_ERROR:
			// Handle REWIND_ERROR response
			break;
		case Rsp.FAST_FORWARD_ERROR:
			// Handle FAST_FORWARD_ERROR response
			break;
		case Rsp.REWIND_ENDED:
			// Handle REWIND_ENDED response
			break;
		case Rsp.FAST_FORWARD_ENDED:
			// Handle FAST_FORWARD_ENDED response
			break;
		case Rsp.REPORT_AUTO_LEVELS:
			// Handle REPORT_AUTO_LEVELS response
			break;
		case Rsp.REPORT_PLOTTER_INFO:
			// Handle REPORT_PLOTTER_INFO response
			break;
		case Rsp.SCAN_ENDED:
			// Handle SCAN_ENDED response
			break;
		case Rsp.FILM_FORWARD_ENDED:
			// Handle FILM_FORWARD_ENDED response
			break;
		case Rsp.ADVANCE_FRAME_FRACTION:
			// Handle ADVANCE_FRAME_FRACTION response
			break;
	}
}

void HandleFrameAvailable(int steps, int ptLevel)
{
	Console.WriteLine($"Frame available: {steps} steps, PT Level: {ptLevel}");
	byte[] imageData = cameraService.CaptureImage();
	WS.UpdateImage(imageData);
	i2c.SendCommand(GET_NEXT_FRAME);
}

app.Run();
