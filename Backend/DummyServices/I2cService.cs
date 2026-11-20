namespace Backend.DummyServices;
public class I2cService : II2cService
{
	private readonly Lock sync = new();
	private Timer? frameTimer;
	private bool scanning;

	public event Action<byte, int, int>? OnResponseReceived;
	public void SetAddress(byte address)
	{
		Console.WriteLine($"[MOCK I2C] Set address {address}");
	}
	public void WriteByte(byte value)
	{
		Console.WriteLine($"[MOCK I2C] Write {value}");
		Console.WriteLine("Check change being applied");

        if (value == (byte)ArduinoCommands.START_SCAN)
		{
			lock (sync)
			{
				if (scanning)
				{
					Console.WriteLine("[MOCK I2C] Dummy timer already running");
					return;
				}

				scanning = true;
			}

			Console.WriteLine("[MOCK I2C] Starting dummy timer");
			frameTimer = new Timer(
				_ => OnFrameTimerElapsed(),
				null,
				TimeSpan.FromSeconds(1),
				TimeSpan.FromSeconds(1));
		}
		else if (value == (byte)ArduinoCommands.STOP_SCAN)
		{
			Console.WriteLine("[MOCK I2C] Stopping dummy timer");
			lock (sync)
			{
				scanning = false;
			}
			frameTimer?.Dispose();
			frameTimer = null;
		}
	}

	public byte ReadByte()
	{
		Console.WriteLine("[MOCK I2C] Read");
		return 0;
	}

	public void StartListeningForResponses() {}

	private void OnFrameTimerElapsed()
    {
        Console.WriteLine($"[MOCK I2C] Timer fired");
        lock (sync)
		{
			if (scanning)
				OnResponseReceived?.Invoke((byte)ArduinoResponses.FRAME_AVAILABLE, 0, 0);
		}
	}
}