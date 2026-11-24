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

byte[] frame = File.ReadAllBytes("../../../../example.raw");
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
				await controlClient.ConnectAsync("localhost", 5093, shutdown.Token);

				frameClient = new TcpClient();
				await frameClient.ConnectAsync("localhost", 5092, shutdown.Token);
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

		async Task CaptureFrame(CancellationToken cancellationToken)
		{
			Stopwatch watch = Stopwatch.StartNew();
			await captureStream.WriteAsync(frame, cancellationToken);
			watch.Stop();
			Console.WriteLine($"Write time: {watch.ElapsedMilliseconds} ms");
		}

		async Task ScanLoop(CancellationToken cancellationToken)
		{
			try
			{
				while (!cancellationToken.IsCancellationRequested)
				{
					await CaptureFrame(cancellationToken);
					await Task.Delay(1000, cancellationToken);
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
		}

		void StartScan()
		{
			if (scanning) return;
			Console.WriteLine("Scanning...");
			scanning = true;
			scanCancellation = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
			scanTask = ScanLoop(scanCancellation.Token);
		}

		void StopScan()
		{
			if (!scanning) return;
			Console.WriteLine("Stopping...");
			scanCancellation!.Cancel();
			scanning = false;
		}

		async Task ReadCommands()
		{
			try
			{
				byte[] command = new byte[3];
				while (!shutdown.IsCancellationRequested && await ReadExact(controlStream, command, shutdown.Token) == command.Length)
				{
					switch (command[0])
					{
						case 0x01:
							StartScan();
							break;
						case 0x02:
							StopScan();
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
