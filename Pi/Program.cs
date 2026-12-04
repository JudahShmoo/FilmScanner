using Pi;
using System.Diagnostics;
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
				controlClient = new TcpClient();
				await controlClient.ConnectAsync("192.168.1.124", 5093, shutdown.Token);

				frameClient = new TcpClient();
				await frameClient.ConnectAsync("192.168.1.124", 5092, shutdown.Token);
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

		async Task ScanLoop(CancellationToken cancellationToken)
		{
			Console.WriteLine("Scan loop started");
			try
			{
				while (!cancellationToken.IsCancellationRequested)
				{
					frame = await cameraService.CaptureImage();
					ValueTask writeTask = captureStream.WriteAsync(frame, CancellationToken.None);
					Task arduinoTask = arduinoService.GetNextFrame(cancellationToken);
                    await writeTask; await arduinoTask;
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

		void StartScan()
		{
			if (scanning) return;
			Console.WriteLine("Scanning...");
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

		async Task ReadCommands()
		{
			try
			{
				byte[] command = new byte[3];
				while (!shutdown.IsCancellationRequested && await ReadExact(controlStream, command, shutdown.Token) == command.Length)
				{
					short argument = (short)(command[1] | (command[2] << 8));
                    switch ((TCPCommands)command[0])
					{
						case TCPCommands.START_SCAN:
							StartScan();
							break;
						case TCPCommands.STOP_SCAN:
							StopScan();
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
