namespace Backend;
public interface II2cService
{
	event Action<byte, int, int>? OnResponseReceived;
	void SetAddress(byte address);
	void WriteByte(byte value);
	void SendCommand(ArduinoCommands value, byte[]? data)
	{
		WriteByte((byte)value);
		if (data == null) return;
		foreach (byte b in data)
			WriteByte(b);
	}
	void SendCommand(ArduinoCommands value, int data) => SendCommand(value, BitConverter.GetBytes(data));
	void SendCommand(ArduinoCommands value, bool data) => SendCommand(value, data ? (byte)1 : (byte)0);
	void SendCommand(ArduinoCommands value, float data) => SendCommand(value, BitConverter.GetBytes(data));
	void SendCommand(ArduinoCommands value, double data) => SendCommand(value, BitConverter.GetBytes(data));
	void SendCommand(ArduinoCommands value, string data) => SendCommand(value, System.Text.Encoding.UTF8.GetBytes(data));
	void SendCommand(ArduinoCommands value) => SendCommand(value, (byte[]?)null);
	void SendCommand(ArduinoCommands value, byte data) => SendCommand(value, [data]);

	void StartListeningForResponses();
}