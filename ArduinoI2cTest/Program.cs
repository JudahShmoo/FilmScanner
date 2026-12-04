using ArduinoI2cTest;
using static ArduinoI2cTest.ArduinoCommands;
using System.Device.I2c;

const byte ArduinoAddress = 0x10;
const int I2cBus = 1;

Console.WriteLine($"Opening I2C bus {I2cBus} at Arduino address 0x{ArduinoAddress:X2}...");

using I2cDevice i2c = I2cDevice.Create(new I2cConnectionSettings(I2cBus, ArduinoAddress));

int frameIndex = 0;

SendCommand(RESET_CONTROLLER);
SendCommand(REPORT_PLOTTER_INFO);
SendCommand(SET_SUPER_8);
SendCommand(SET_PT_LEVEL, 0);
SendCommand(SET_MIN_FRAME_STEPS, 0);
SendCommand(SET_SCAN_SPEED, 5);
SendCommand(SET_STALL_TIME, 350);
SendCommand(SET_UV_LEVEL, 145);
SendCommand(START_SCAN);
while (true)
{
	PollResponses();
	Console.WriteLine("Press any key to get next frame, or ESC to exit...");
	ConsoleKeyInfo key = Console.ReadKey(true);
	if (key.Key == ConsoleKey.Escape) break;
	SendCommand(GET_NEXT_FRAME);
	if (frameIndex++ % 3 == 0)
		SendCommand(RUN_FILM_COLLECTION);
}
SendCommand(STOP_SCAN);
PollResponses();
SendCommand(TERMINATE);


void SendCommand(ArduinoCommands command, int parameter = -1)
{
	byte[] payload;
	if (parameter < 0)
	{
		payload = [(byte)command];
	}
	else
	{
		payload = [(byte)command, (byte)(parameter & 0xff), (byte)((parameter >> 8) & 0xff)];
	}

	i2c.Write(payload);
	Console.WriteLine($"Sent {command} ({(byte)command})" +
		(parameter >= 0 ? $" with parameter {parameter}" : ""));
}

void PollResponses()
{
	while (true)
	{
		byte[] response = new byte[5];
		i2c.Read(response);
		if (response.All(b => b == 0)) break;
		PrintResponse(response);
	}
}

static void PrintResponse(byte[] response)
{
	byte responseCode = response[0];
	int parameter1 = response[1] * 256 + response[2];
	int parameter2 = response[3] * 256 + response[4];
	string name = Enum.IsDefined(typeof(ArduinoResponses), responseCode)
		? ((ArduinoResponses)responseCode).ToString()
		: "UNKNOWN";

	Console.WriteLine($"Received {name} ({responseCode}), p1={parameter1}, p2={parameter2}, bytes={Convert.ToHexString(response)}");
}
