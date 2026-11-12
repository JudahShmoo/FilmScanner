using Backend.DummyServices;
using Common;
using Rsp = Backend.ArduinoResponses;
using static Backend.ArduinoCommands;
using static Backend.ConfigManager;

namespace Backend;
public static class ArduinoManager
{
	private static readonly II2cService i2c = new I2cService();
	public static event Action? OnNewFrame;
	public static event Action? OnScanStopped;
	private static bool recentError = false;
	static ArduinoManager()
	{
		i2c.SetAddress(0x10);

		i2c.SendCommand(RESET_CONTROLLER);
		i2c.SendCommand(REPORT_PLOTTER_INFO, GetSetting<bool>("PlotterEnabled"));

		SubscribeToChange<ScanState>("ScanState", value => i2c.SendCommand(value switch
		{
			ScanState.IDLE => STOP_SCAN,
			ScanState.SCANNING => START_SCAN,
			ScanState.FAST_FORWARD => FAST_FORWARD,
			ScanState.REWIND => REWIND,
			_ => throw new ArgumentOutOfRangeException()
		}));

		SubscribeToChange<bool>("PlotterEnabled", value =>
			i2c.SendCommand(REPORT_PLOTTER_INFO, value)
		);

		SubscribeToChange<FilmType>("FilmType", value =>
			i2c.SendCommand(value == FilmType.Super8 ? SET_SUPER_8 : SET_REGULAR_8)
		);

		SubscribeToChange<int>("PTLevel", value =>
			i2c.SendCommand(SET_PT_LEVEL, value)
		);

		i2c.StartListeningForResponses();
		i2c.OnResponseReceived += HandleResponse;
	}

	public static void StartScan() => i2c.SendCommand(START_SCAN);
	public static void Stop()
	{
		i2c.SendCommand(STOP_SCAN);
	}
	public static void NextFrame() => i2c.SendCommand(GET_NEXT_FRAME);

	private static void HandleResponse(byte rsp, int p1, int p2)
	{
		switch ((Rsp)rsp)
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
				OnNewFrame?.Invoke();
				break;
			case Rsp.SCAN_ERROR:
				Console.WriteLine($"Received SCAN_ERROR response from Arduino: ({p1}, {p2})");
				if (recentError)
				{
					Console.WriteLine("Too many errors in a short time. Stopping scan.");
					i2c.SendCommand(STOP_SCAN);
					OnScanStopped?.Invoke();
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

}