# Arduino I2C Test

Console application for manually testing `Controller.ino` over I2C.

## Configure

Before deploying, update these properties in `ArduinoI2cTest.csproj` if needed:

- `PiHost`: SSH user and address
- `PiSshOptions`: SSH options
- `PiDirectory`: directory on the Pi

The app uses I2C bus `1` and Arduino address `0x10`.

## Deploy and run

From Windows, publish the ARM64 app:

```powershell
dotnet publish ArduinoI2cTest/ArduinoI2cTest.csproj -c Release
```

The project automatically copies the published files to the Pi. SSH in and run:

```bash
cd ~/ArduinoI2cTest
./ArduinoI2cTest
```

On Raspberry Pi OS, the user running the app must have access to `/dev/i2c-1`. For example:

```bash
sudo adduser $USER i2c
```

Then log out and back in.

I2C commands are sent as one command byte plus an optional two-byte little-endian parameter. Responses are read as five bytes:

- byte 0: response code
- bytes 1-2: parameter 1
- bytes 3-4: parameter 2
