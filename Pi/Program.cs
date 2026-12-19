using FilmScannerPi;
using System.Net;
using System.Net.Sockets;

static async Task<int> ReadExact(Stream stream, byte[] buffer, CancellationToken cancellationToken)
{
	int offset = 0;
	while (offset < buffer.Length)
	{
		int read = await stream.ReadAsync(buffer.AsMemory(offset), cancellationToken);
		if (read == 0) return offset;
		offset += read;
	}
	return offset;
}

FpsTracker fpsTracker = new();

using ArduinoService arduinoService = new();
using CameraService cameraService = new();

byte[] frame = new byte[18580480];
using CancellationTokenSource shutdown = new();

Console.CancelKeyPress += (sender, e) =>
{
	e.Cancel = true;
	Console.WriteLine("Stopping...");
	shutdown.Cancel();
};

TcpListener controlListener = new(IPAddress.Any, 5093);
TcpListener frameListener = new(IPAddress.Any, 5092);
controlListener.Start();
frameListener.Start();
Console.WriteLine("Listening for PC connections on ports 5093 and 5092...");

ushort stabilizationDelay = 100;

while (!shutdown.IsCancellationRequested)
{
	TcpClient? controlClient = null;
	TcpClient? frameClient = null;
	CancellationTokenSource? scanCancellation = null;
	Task? scanTask = null;
	bool scanning = false;

	try
	{
		while (!shutdown.IsCancellationRequested)
		{
			try
			{
				controlClient = await controlListener.AcceptTcpClientAsync(shutdown.Token);
				frameClient = await frameListener.AcceptTcpClientAsync(shutdown.Token);
				Console.WriteLine("PC connected");
				break;
			}
			catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
			{
				break;
			}
			catch (SocketException)
			{
				controlClient?.Dispose();
				frameClient?.Dispose();
				controlClient = null;
				frameClient = null;
				Console.WriteLine("Server unavailable; waiting...");
				await Task.Delay(1000, shutdown.Token);
			}
		}

		if (shutdown.IsCancellationRequested || controlClient is null || frameClient is null)
			break;

		using NetworkStream controlStream = controlClient.GetStream();
		using NetworkStream captureStream = frameClient.GetStream();
		TaskCompletionSource connectionLost = new(TaskCreationOptions.RunContinuationsAsynchronously);

		arduinoService.OnResponse += (code, parameter1, parameter2) =>
		{
			switch (code)
			{
				case ArduinoResponses.REPORT_PLOTTER_INFO:
					controlStream.Write([(byte)TCPCommands.REPORT_PLOTTER_INFO_A, ..BitConverter.GetBytes(parameter1)], 0, 3);
					controlStream.Write([(byte)TCPCommands.REPORT_PLOTTER_INFO_B, ..BitConverter.GetBytes(parameter2)], 0, 3);
					break;
				default:
					Console.WriteLine($"Arduino response: {code} ({parameter1}, {parameter2})");
					break;
			}
		};

		async Task ScanLoop(CancellationToken cancellationToken)
		{
			Console.WriteLine("Scan loop started");
			try
			{
				Task stabilisationTask = Task.CompletedTask;
                while (!cancellationToken.IsCancellationRequested)
				{
					await stabilisationTask;
                    fpsTracker.FrameCaptured();
					controlStream.Write([(byte)TCPCommands.REPORT_FPS, ..BitConverter.GetBytes((ushort)(fpsTracker.Fps * 100))], 0, 3);
					frame = await cameraService.CaptureImage();
					ValueTask writeTask = captureStream.WriteAsync(frame, CancellationToken.None);
					Task arduinoTask = arduinoService.GetNextFrame(cancellationToken);
					try
					{
						await arduinoTask;
                        stabilisationTask = Task.Delay(stabilizationDelay, cancellationToken);
                    }
					catch (ArduinoScanEndedException ex)
					{
						scanning = false;
						Console.WriteLine(ex.Message);
						return;
					}
					catch (ArduinoScanException ex)
					{
						Console.WriteLine($"{ex.Message} Continuing with the next frame.");
                    }
                    await writeTask;
                }
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested || shutdown.IsCancellationRequested)
			{
			}
			catch (IOException)
			{
				connectionLost.TrySetResult();
			}
			catch (SocketException)
			{
				connectionLost.TrySetResult();
			}
			catch (ObjectDisposedException)
			{
				connectionLost.TrySetResult();
			}
			finally
			{
				Console.WriteLine("Scan loop ended");
			}
		}

		async Task LivePreviewLoop(CancellationToken cancellationToken)
		{
			Console.WriteLine("Live preview loop started");
			try
			{
				while (!cancellationToken.IsCancellationRequested)
				{
					frame = await cameraService.CaptureImage();
					await captureStream.WriteAsync(frame, CancellationToken.None);
				}
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested || shutdown.IsCancellationRequested)
			{
			}
			catch (IOException)
			{
				connectionLost.TrySetResult();
			}
			catch (SocketException)
			{
				connectionLost.TrySetResult();
			}
			catch (ObjectDisposedException)
			{
				connectionLost.TrySetResult();
			}
			finally
			{
				Console.WriteLine("Live preview loop ended");
			}
		}


		async void SingleCapture()
		{
			Console.WriteLine("Single capture...");
			frame = await cameraService.CaptureImage();
			await captureStream.WriteAsync(frame);
		}

		void StartLivePreview()
		{
			Console.WriteLine("Live preview...");
			fpsTracker.Reset();
			scanCancellation = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
			scanTask = LivePreviewLoop(scanCancellation.Token);
		}
		void StopLivePreview()
		{
			Console.WriteLine("Stopping live preview...");
			scanCancellation?.Cancel();
		}

		void StartScan()
		{
			if (scanning) return;
			Console.WriteLine("Scanning...");
			fpsTracker.Reset();
			scanning = true;
			arduinoService.Start();
			scanCancellation = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
			scanTask = ScanLoop(scanCancellation.Token);
		}

		void StopScan()
		{
			if (!scanning) return;
			Console.WriteLine("Stopping...");
			scanCancellation!.Cancel();
			scanning = false;
			arduinoService.Stop();
		}

		async void SetExposure(ushort exposureTimeUs)
		{
            if (exposureTimeUs == 0)
            {
                Console.WriteLine("Ignoring zero exposure time");
                return;
            }
            cameraService.SetExposureTime(exposureTimeUs);
			await Task.Delay(10); // wait for the value to be set
            await cameraService.CaptureImage();
        }

		async Task ReadCommands()
		{
			try
			{
				byte[] command = new byte[3];
				while (!shutdown.IsCancellationRequested && await ReadExact(controlStream, command, shutdown.Token) == command.Length)
				{
					ushort argument = (ushort)(command[1] | (command[2] << 8));
					switch ((TCPCommands)command[0])
					{
						case TCPCommands.START_SCAN:
							StartScan();
							break;
						case TCPCommands.STOP_SCAN:
							StopScan();
							break;
						case TCPCommands.START_LIVE_PREVIEW:
							StartLivePreview();
							break;
						case TCPCommands.STOP_LIVE_PREVIEW:
							StopLivePreview();
							break;
						case TCPCommands.SINGLE_CAPTURE:
							SingleCapture();
							break;
						case TCPCommands.SET_FILM_TYPE:
							arduinoService.FilmType = (FilmTypes)argument;
							break;
						case TCPCommands.SET_PT_LEVEL:
							arduinoService.PTLevel = argument;
							break;
						case TCPCommands.SET_MIN_FRAME_STEPS:
							arduinoService.MinFrameSteps = argument;
							break;
						case TCPCommands.SET_SCAN_SPEED:
							arduinoService.ScanSpeed = argument;
							break;
						case TCPCommands.SET_STALL_TIME:
							arduinoService.StallTime = argument;
							break;
						case TCPCommands.SET_UV_LEVEL:
							arduinoService.UVLevel = argument;
							break;
						case TCPCommands.SET_PLOTTER_REPORTING:
							if (argument > 0) arduinoService.EnablePlotterReporting();
							else arduinoService.DisablePlotterReporting();
							break;
						case TCPCommands.SET_STABILIZATION_DELAY:
							stabilizationDelay = argument;
							break;
						case TCPCommands.SET_EXPOSURE_TIME:
							SetExposure(argument);
                            break;
						default:
							Console.WriteLine($"Unknown command: {command[0]}");
							break;
					}
				}
			}
			catch (OperationCanceledException) when (shutdown.IsCancellationRequested) {}
			catch (IOException) {}
			catch (SocketException) {}
			finally
			{
				connectionLost.TrySetResult();
			}
		}

		Task commandTask = ReadCommands();
		await Task.WhenAny(commandTask, connectionLost.Task);
	}
	catch (OperationCanceledException) when (shutdown.IsCancellationRequested) {}
	finally
	{
		scanCancellation?.Cancel();
		if (scanTask is not null)
			await scanTask;
		controlClient?.Dispose();
		frameClient?.Dispose();
	}

	if (!shutdown.IsCancellationRequested)
		Console.WriteLine("Server disconnected; waiting...");
}
