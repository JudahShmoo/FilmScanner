using ArduinoI2cTest;
using System.Device.I2c;

const byte ArduinoAddress = 0x10;
const int I2cBus = 1;

Console.WriteLine($"Opening I2C bus {I2cBus} at Arduino address 0x{ArduinoAddress:X2}...");

using I2cDevice i2c = I2cDevice.Create(new I2cConnectionSettings(I2cBus, ArduinoAddress));

while (true)
{
	Console.WriteLine();
	Console.WriteLine("Arduino I2C test");
	Console.WriteLine(" 1  - Reset controller");
	Console.WriteLine(" 2  - Request version");
	Console.WriteLine(" 3  - Set Super 8");
	Console.WriteLine(" 4  - Set Regular 8");
	Console.WriteLine(" 5  - Start scan (traditional/PT mode)");
	Console.WriteLine(" 6  - Start scan (VFD mode)");
	Console.WriteLine(" 7  - Stop scan");
	Console.WriteLine(" 8  - Request next frame");
	Console.WriteLine(" 9  - Single step");
	Console.WriteLine(" 10 - Advance frame");
	Console.WriteLine(" 11 - Advance frame fraction (enter steps)");
	Console.WriteLine(" 12 - Film forward");
	Console.WriteLine(" 13 - Film backward");
	Console.WriteLine(" 14 - Rewind");
	Console.WriteLine(" 15 - Fast forward");
	Console.WriteLine(" 16 - Toggle UV LED");
	Console.WriteLine(" 17 - Set PT level (0 = automatic)");
	Console.WriteLine(" 18 - Set minimum frame steps (0 = automatic)");
	Console.WriteLine(" 19 - Set scan speed (1-10)");
	Console.WriteLine(" 20 - Read one Arduino response");
	Console.WriteLine(" 21 - Poll responses for 10 seconds");
	Console.WriteLine(" 0  - Exit");
	Console.Write("Choice: ");

	string? choiceText = Console.ReadLine();
	if (!int.TryParse(choiceText, out int choice))
	{
		Console.WriteLine("Invalid choice.");
		continue;
	}

	try
	{
		switch (choice)
		{
			case 0:
				return;
			case 1:
				SendCommand(i2c, ArduinoCommands.RESET_CONTROLLER);
				break;
			case 2:
				SendCommand(i2c, ArduinoCommands.VERSION_ID);
				break;
			case 3:
				SendCommand(i2c, ArduinoCommands.SET_SUPER_8);
				break;
			case 4:
				SendCommand(i2c, ArduinoCommands.SET_REGULAR_8);
				break;
			case 5:
				SendCommand(i2c, ArduinoCommands.START_SCAN, 0);
				break;
			case 6:
				SendCommand(i2c, ArduinoCommands.START_SCAN, 1);
				break;
			case 7:
				SendCommand(i2c, ArduinoCommands.STOP_SCAN);
				break;
			case 8:
				SendCommand(i2c, ArduinoCommands.GET_NEXT_FRAME);
				break;
			case 9:
				SendCommand(i2c, ArduinoCommands.SINGLE_STEP);
				break;
			case 10:
				SendCommand(i2c, ArduinoCommands.ADVANCE_FRAME);
				break;
			case 11:
				SendCommand(i2c, ArduinoCommands.ADVANCE_FRAME_FRACTION, ReadInt("Steps (1-400)"));
				break;
			case 12:
				SendCommand(i2c, ArduinoCommands.FILM_FORWARD);
				break;
			case 13:
				SendCommand(i2c, ArduinoCommands.FILM_BACKWARD);
				break;
			case 14:
				SendCommand(i2c, ArduinoCommands.REWIND);
				break;
			case 15:
				SendCommand(i2c, ArduinoCommands.FAST_FORWARD);
				break;
			case 16:
				SendCommand(i2c, ArduinoCommands.MANUAL_UV_LED);
				break;
			case 17:
				SendCommand(i2c, ArduinoCommands.SET_PT_LEVEL, ReadInt("PT level (0-900; 0 is automatic)"));
				break;
			case 18:
				SendCommand(i2c, ArduinoCommands.SET_MIN_FRAME_STEPS, ReadInt("Minimum frame steps (0 or 100-600)"));
				break;
			case 19:
				SendCommand(i2c, ArduinoCommands.SET_SCAN_SPEED, ReadInt("Scan speed (1-10)"));
				break;
			case 20:
				ReadResponse(i2c);
				break;
			case 21:
				PollResponses(i2c, TimeSpan.FromSeconds(10));
				break;
			default:
				Console.WriteLine("Unknown choice.");
				break;
		}

		if (choice is >= 1 and <= 20)
			await Task.Delay(50);
	}
	catch (Exception ex)
	{
		Console.WriteLine($"I2C error: {ex.GetType().Name}: {ex.Message}");
	}
}

static int ReadInt(string prompt)
{
	Console.Write($"{prompt}: ");
	int value;
	while (!int.TryParse(Console.ReadLine(), out value))
	{
		Console.Write($"Invalid value. {prompt}: ");
	}
	return value;
}

static void SendCommand(I2cDevice i2c, ArduinoCommands command, int parameter = -1)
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

static void ReadResponse(I2cDevice i2c)
{
	byte[] response = new byte[5];
	i2c.Read(response);

	if (response.All(b => b == 0))
	{
		Console.WriteLine("No queued response.");
		return;
	}

	PrintResponse(response);
}

static void PollResponses(I2cDevice i2c, TimeSpan duration)
{
	DateTime end = DateTime.UtcNow + duration;
	while (DateTime.UtcNow < end)
	{
		ReadResponse(i2c);
		Thread.Sleep(100);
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
