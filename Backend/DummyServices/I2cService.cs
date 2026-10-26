namespace Backend.DummyServices;
public class I2cService : II2cService
{
	public event Action<byte, int, int>? OnResponseReceived;
	public void SetAddress(byte address)
	{
		Console.WriteLine($"[MOCK I2C] Set address {address}");
	}
	public void WriteByte(byte value)
	{
		Console.WriteLine($"[MOCK I2C] Write {value}");
	}

	public byte ReadByte()
	{
		Console.WriteLine("[MOCK I2C] Read");
		return 123; // fake value
	}

	public async void StartListeningForResponses()
	{
		Span<byte> buffer = stackalloc byte[9];
		while (true)
		{
			for (int i = 0; i < buffer.Length; i++)
				if (!TryReadByte(out buffer[i]))
					continue;
			byte rsp = buffer[0];
			int p1 = buffer[1] | (buffer[2] << 8);
			int p2 = buffer[3] | (buffer[4] << 8);
			OnResponseReceived?.Invoke(rsp, p1, p2);
			await Task.Delay(1);
		}
	}

	private static bool TryReadByte(out byte value)
	{
		try
		{
			value = 0;
			return true;
		}
		catch
		{
			value = 0;
			return false;
		}
	}
}