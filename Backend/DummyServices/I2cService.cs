namespace Backend.DummyServices;
public class I2cService : II2cService
{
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
}