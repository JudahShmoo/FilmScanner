@echo off
setlocal

set PI_HOST=super8@super8.local
set PI_DIR=/scan8
set PUBLISH_DIR=%TEMP%\Scan8-publish
set SSH_OPTIONS=-4 -o BatchMode=yes -o ConnectTimeout=15

cd /d "%~dp0\.."

if exist "%PUBLISH_DIR%" rmdir /s /q "%PUBLISH_DIR%"

dotnet publish "Backend\Backend.csproj" -c Debug -r linux-arm64 --self-contained false -o "%PUBLISH_DIR%"
if errorlevel 1 exit /b %errorlevel%

powershell -NoProfile -ExecutionPolicy Bypass -Command "$publish='%PUBLISH_DIR%'; $framework=Join-Path $publish 'wwwroot\_framework'; $boot=Get-ChildItem $framework -Filter 'blazor.webassembly.*.js' | Where-Object { $_.Name -notlike '*.gz' -and $_.Name -notlike '*.br' } | Select-Object -First 1; if (-not $boot) { exit 1 }; $dotnet=Get-ChildItem $framework -Filter 'dotnet.*.js' | Where-Object { $_.Name -match '^dotnet\.[^.]+.*\.js$' -and $_.Name -notmatch '^(dotnet\.native|dotnet\.runtime)' -and $_.Name -notlike '*.gz' -and $_.Name -notlike '*.br' } | Select-Object -First 1; $native=Get-ChildItem $framework -Filter 'dotnet.native.*.js' | Where-Object { $_.Name -notlike '*.gz' -and $_.Name -notlike '*.br' } | Select-Object -First 1; $runtime=Get-ChildItem $framework -Filter 'dotnet.runtime.*.js' | Where-Object { $_.Name -notlike '*.gz' -and $_.Name -notlike '*.br' } | Select-Object -First 1; if (-not $dotnet -or -not $native -or -not $runtime) { exit 1 }; Copy-Item $dotnet.FullName (Join-Path $framework 'dotnet.js') -Force; Copy-Item $native.FullName (Join-Path $framework 'dotnet.native.js') -Force; Copy-Item $runtime.FullName (Join-Path $framework 'dotnet.runtime.js') -Force; $index=Join-Path $publish 'wwwroot\index.html'; $html=Get-Content -Raw $index; $html=$html.Replace('<link rel="preload" id="webassembly" />','').Replace('_framework/blazor.webassembly#[.{fingerprint}].js','_framework/'+$boot.Name); Set-Content -NoNewline -Encoding utf8 $index $html"
if errorlevel 1 exit /b %errorlevel%

ssh %SSH_OPTIONS% "%PI_HOST%" "sudo -n install -d -o super8 -g super8 %PI_DIR% %PI_DIR%/CameraHelper %PI_DIR%/CameraHelper/build; sudo -n find %PI_DIR% -mindepth 1 -maxdepth 1 -not -name CameraHelper -exec rm -rf -- {} +"
if errorlevel 1 exit /b %errorlevel%

ssh %SSH_OPTIONS% "%PI_HOST%" "if [ -f %PI_DIR%/scan8.pid ]; then pid=$(cat %PI_DIR%/scan8.pid); kill $pid 2>/dev/null || true; sleep 1; fi"

scp %SSH_OPTIONS% -r "%PUBLISH_DIR%\*" "%PI_HOST%:%PI_DIR%/"
if errorlevel 1 exit /b %errorlevel%

scp %SSH_OPTIONS% "CameraHelper\CMakeLists.txt" "CameraHelper\camera_helper.h" "CameraHelper\main.cpp" "%PI_HOST%:%PI_DIR%/CameraHelper/"
if errorlevel 1 exit /b %errorlevel%

ssh %SSH_OPTIONS% "%PI_HOST%" "cmake -S %PI_DIR%/CameraHelper -B %PI_DIR%/CameraHelper/build -DCMAKE_BUILD_TYPE=Release && cmake --build %PI_DIR%/CameraHelper/build --config Release && cp %PI_DIR%/CameraHelper/build/libCameraHelper.so %PI_DIR%/libCameraHelper.so"
if errorlevel 1 exit /b %errorlevel%

ssh %SSH_OPTIONS% "%PI_HOST%" "cd %PI_DIR%; nohup env ASPNETCORE_URLS=http://0.0.0.0:8080 dotnet Backend.dll >scan8.log 2>&1 </dev/null & echo $! > scan8.pid"
if errorlevel 1 exit /b %errorlevel%

start "" "http://super8.local:8080"
exit /b 0
