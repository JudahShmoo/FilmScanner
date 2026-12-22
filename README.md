# FilmScanner
This project is inspired by [ALT-Scann8](https://github.com/jareff-g/ALT-Scann8) and makes use off the [Arduino controller script](https://github.com/jareff-g/ALT-Scann8/blob/master/ALT-Scann8-Controller.ino) that it uses and the hardware design of [T-Scann 8](https://tscann8.torulf.com/).

T-Scan8 is licensed under [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/). ALT-Scann8 is licensed under [MIT](https://github.com/jareff-g/ALT-Scann8/blob/master/LICENSE.md). This project is licensed under [MIT](LICENSE).

# Setup
Apart from the Arduino script (which this repo doesn't touch), there are 2 components to this software. These are FilmScannerPi and FilmScannerPC. 

## FilmScannerPC
To install or update the PC component of FilmScanner on Windows, download and run the [installer](https://github.com/JudahShmoo/FilmScanner/releases/latest/download/FilmScannerDesktop-Setup-win-x64.exe).

## FilmScannerPi
To setup the Pi component of FilmScanner use the Raspberry Pi Imager, open **App Options > Content Repository**, choose the custom repository option, and enter this manifest URL:

`https://github.com/JudahShmoo/FilmScanner/releases/latest/download/raspi-imager-manifest.json`

After selecting your Pi select `FilmScannerPiOs` and continue setup like normal. Make sure the host name is 'super8' and only enable Wi-Fi if you are not using ethernet.


# Usage
To use both the Pi and the PC have to be on the same network. It is highly recommended that both the PC and the Pi are connected using ethernet. Turn the Pi on and open the FilmScanner app on your PC. The status should say `connected`. Configure settings and use the buttons in the top right corner to either start scanning, get a live preview or take a single photo.