# FilmScanner
This project is inspired by [ALT-Scann8](https://github.com/jareff-g/ALT-Scann8) and makes use off the [Arduino controller script](https://github.com/jareff-g/ALT-Scann8/blob/master/ALT-Scann8-Controller.ino) that it uses and the hardware design of [T-Scann 8](https://tscann8.torulf.com/).

T-Scan8 is licensed under [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/). ALT-Scann8 is licensed under [MIT](https://github.com/jareff-g/ALT-Scann8/blob/master/LICENSE.md). This project is licensed under [MIT](LICENSE).

## FilmScannerPiOs

The `publish` branch workflow builds a 64-bit Raspberry Pi OS image with FilmScannerPi and CameraHelper installed. FilmScannerPi runs automatically as a systemd service. The workflow publishes the image and a Raspberry Pi Imager manifest to the public [`raspios-latest` release](https://github.com/JudahShmoo/FilmScanner/releases/tag/raspios-latest). The image is listed for Raspberry Pi 4 and Raspberry Pi 5.

To use it in Raspberry Pi Imager, open **App Options > Content Repository**, choose the custom repository option, and enter this manifest URL:

`https://github.com/JudahShmoo/FilmScanner/releases/download/raspios-latest/raspi-imager-manifest.json`

Enable I²C in Imager's OS customization settings for FilmScannerPi to communicate with the Arduino.

