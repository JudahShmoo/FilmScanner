using static Pi.ArduinoCommands;
using System.Device.I2c;
namespace Pi;

internal class ArduinoService: IDisposable
{
    private readonly I2cDevice i2c;
    private int frameIndex = 0;
    public ArduinoService(byte ArduinoAddress = 0x10, int I2cBus = 1)
    {
        i2c = I2cDevice.Create(new I2cConnectionSettings(I2cBus, ArduinoAddress));

        SendCommand(RESET_CONTROLLER);
        SendCommand(REPORT_PLOTTER_INFO);
        SendCommand(SET_SUPER_8);
        SendCommand(SET_PT_LEVEL, 0);
        SendCommand(SET_MIN_FRAME_STEPS, 0);
        SendCommand(SET_SCAN_SPEED, 5);
        SendCommand(SET_STALL_TIME, 350);
        SendCommand(SET_UV_LEVEL, 145);
    }

    public void Start()
    {
        frameIndex = 0;
        SendCommand(START_SCAN);
    }

    public void GetNextFrame()
    {
        SendCommand(GET_NEXT_FRAME);
        if (frameIndex++ % 3 == 0)
            SendCommand(RUN_FILM_COLLECTION);
    }

    public void Stop()
    {
        SendCommand(STOP_SCAN);
    }

    public void Dispose()
    {
        SendCommand(TERMINATE);
        i2c?.Dispose();
    }

    private void SendCommand(ArduinoCommands command, int parameter = -1)
    {
        PollResponses();
        byte[] payload;
        if (parameter < 0) payload = [(byte)command];
        else payload = [(byte)command, (byte)(parameter & 0xff), (byte)((parameter >> 8) & 0xff)];

        i2c.Write(payload);
        Console.WriteLine($"Sent {command} ({(byte)command})" + (parameter >= 0 ? $" with parameter {parameter}" : ""));
        PollResponses();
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
}