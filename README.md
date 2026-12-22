# FilmScanner
This project is inspired by [ALT-Scann8](https://github.com/jareff-g/ALT-Scann8) and makes use off the [Arduino controller script](https://github.com/jareff-g/ALT-Scann8/blob/master/ALT-Scann8-Controller.ino) that it uses and the hardware design of [T-Scann 8](https://tscann8.torulf.com/).

T-Scan8 is licensed under [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/). ALT-Scann8 is licensed under [MIT](https://github.com/jareff-g/ALT-Scann8/blob/master/LICENSE.md). This project is licensed under [MIT](LICENSE).

## Releases

The `publish` branch workflow creates a new release for each run. Each release includes a 64-bit Raspberry Pi OS image with FilmScannerPi and CameraHelper installed, a Raspberry Pi Imager manifest, and the Windows x64 desktop app (`FilmScannerDesktop-win-x64.zip`). FilmScannerPi runs automatically as a systemd service. The newest release is marked as the GitHub Latest release. The image is listed for Raspberry Pi 4 and Raspberry Pi 5.

To use it in Raspberry Pi Imager, open **App Options > Content Repository**, choose the custom repository option, and enter this manifest URL:

`https://github.com/JudahShmoo/FilmScanner/releases/latest/download/raspi-imager-manifest.json`

Make sure the host name is 'super8' and only enable Wi-Fi if you are not using ethernet.

