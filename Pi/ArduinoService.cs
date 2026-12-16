using static FilmScannerPi.ArduinoCommands;
using System.Device.I2c;
using System.Diagnostics;
namespace FilmScannerPi;

internal sealed class ArduinoScanException : InvalidOperationException
{
	public ArduinoScanException(string message) : base(message) { }
}

internal sealed class ArduinoScanEndedException : InvalidOperationException
{
	public ArduinoScanEndedException(string message) : base(message) { }
}

internal class ArduinoService: IDisposable
{
	private readonly I2cDevice i2c;
	private int frameIndex = 0;
	private bool plotterReporting;
	public ArduinoService(byte ArduinoAddress = 0x10, int I2cBus = 1)
	{
		i2c = I2cDevice.Create(new I2cConnectionSettings(I2cBus, ArduinoAddress));
		SendCommand(RESET_CONTROLLER);
		DisablePlotterReporting();
	}

	public event Action<ArduinoResponses, ushort, ushort>? OnResponse;
	public FilmTypes FilmType
	{
		get;
		set { field = value; SendCommand(value == FilmTypes.Super8 ? SET_SUPER_8 : SET_REGULAR_8); }
	} = FilmTypes.Super8;
	public ushort PTLevel { get; set { field = value; SendCommand(SET_PT_LEVEL, field); } } = 0;
	public ushort MinFrameSteps { get; set { field = value; SendCommand(SET_MIN_FRAME_STEPS, field); } } = 0;
	public ushort ScanSpeed { get; set { field = value; SendCommand(SET_SCAN_SPEED, field); } } = 5;
	public ushort StallTime { get; set { field = value; SendCommand(SET_STALL_TIME, field); } } = 350;
	public ushort UVLevel { get; set { field = value; SendCommand(SET_UV_LEVEL, field); } } = 145;

	public void Start()
	{
		frameIndex = 0;
		SendCommand(START_SCAN);
	}

	public async Task GetNextFrame(CancellationToken cancellationToken = default)
	{
		SendCommand(GET_NEXT_FRAME);
		if (frameIndex++ % 3 == 0)
			SendCommand(RUN_FILM_COLLECTION);

		Stopwatch elapsed = Stopwatch.StartNew();
		while (elapsed.Elapsed < TimeSpan.FromSeconds(30))
		{
			cancellationToken.ThrowIfCancellationRequested();

			var response = PollResponse();
			if (response.HasValue)
			{
				var (code, parameter1, parameter2) = response.Value;
				if (code == ArduinoResponses.FRAME_AVAILABLE) return;

				if (code == ArduinoResponses.SCAN_ERROR)
					throw new ArduinoScanException($"Arduino scan error: {parameter1}, {parameter2}");

				if (code == ArduinoResponses.SCAN_ENDED)
					throw new ArduinoScanEndedException("Arduino scan ended before a frame was available.");

				if (code == ArduinoResponses.FORCE_INIT)
					ApplySettings();

				OnResponse?.Invoke(code, parameter1, parameter2);
			}

			await Task.Delay(10, cancellationToken);
		}

		throw new TimeoutException("Timed out waiting for the Arduino to report a frame.");
	}

	public void Stop()
	{
		SendCommand(STOP_SCAN);
	}

	public async Task ReinitializeAsync(CancellationToken cancellationToken = default)
	{
		SendCommand(RESET_CONTROLLER);
		Stopwatch elapsed = Stopwatch.StartNew();
		IOException? lastIoException = null;
		while (elapsed.Elapsed < TimeSpan.FromSeconds(10))
		{
			cancellationToken.ThrowIfCancellationRequested();
			try
			{
				var response = PollResponse();
				if (response is { } value && value.Item1 == ArduinoResponses.FORCE_INIT)
				{
					ApplySettings();
					return;
				}

				lastIoException = null;
			}
			catch (IOException ex)
			{
				lastIoException = ex;
			}

			await Task.Delay(20, cancellationToken);
		}

		throw new TimeoutException("Timed out waiting for the Arduino to reinitialize.", lastIoException);
	}

	public void Dispose()
	{
		try
		{
			SendCommand(TERMINATE);
		}
		catch (IOException ex)
		{
			Console.Error.WriteLine($"Unable to send Arduino terminate command: {ex.Message}");
		}
		finally
		{
			i2c.Dispose();
		}
	}
	public void EnablePlotterReporting()
	{
		plotterReporting = true;
		SendCommand(REPORT_PLOTTER_INFO, 1);
	}

	public void DisablePlotterReporting()
	{
		plotterReporting = false;
		SendCommand(REPORT_PLOTTER_INFO, 0);
	}

	private void ApplySettings()
	{
		SendCommand(FilmType == FilmTypes.Super8 ? SET_SUPER_8 : SET_REGULAR_8);
		SendCommand(SET_PT_LEVEL, PTLevel);
		SendCommand(SET_MIN_FRAME_STEPS, MinFrameSteps);
		SendCommand(SET_SCAN_SPEED, ScanSpeed);
		SendCommand(SET_STALL_TIME, StallTime);
		SendCommand(SET_UV_LEVEL, UVLevel);
		SendCommand(REPORT_PLOTTER_INFO, plotterReporting ? 1 : 0);
	}

	private void SendCommand(ArduinoCommands command, int parameter = -1)
	{
		byte[] payload;
		if (parameter < 0) payload = [(byte)command];
		else payload = [(byte)command, (byte)(parameter & 0xff), (byte)((parameter >> 8) & 0xff)];

		i2c.Write(payload);
	}

	(ArduinoResponses, ushort, ushort)? PollResponse()
	{
		byte[] response = new byte[5];
		i2c.Read(response);
		byte responseCode = response[0];
		ushort parameter1 = (ushort)(response[1] * 256 + response[2]);
		ushort parameter2 = (ushort)(response[3] * 256 + response[4]);
		if (Enum.IsDefined(typeof(ArduinoResponses), responseCode))
			return ((ArduinoResponses)responseCode, parameter1, parameter2);
		else return null;
	}
}