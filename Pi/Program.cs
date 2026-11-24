using System.Diagnostics;
using System.Net.Sockets;

static async Task<int> ReadExact(Stream stream, byte[] buffer)
{
	int offset = 0;
	while (offset < buffer.Length)
	{
		int read = await stream.ReadAsync(buffer.AsMemory(offset));
		if (read == 0) return offset;
		offset += read;
	}
	return offset;
}

TcpClient controlClient = new();
await controlClient.ConnectAsync("localhost", 5093);
using NetworkStream controlStream = controlClient.GetStream();

TcpClient frameClient = new();
await frameClient.ConnectAsync("localhost", 5092);
using NetworkStream captureStream = frameClient.GetStream();

byte[] frame = File.ReadAllBytes("../../../../example.raw");

async Task CaptureFrame()
{
	Stopwatch watch = Stopwatch.StartNew();
	await captureStream.WriteAsync(frame);
	watch.Stop();
	Console.WriteLine($"Write time: {watch.ElapsedMilliseconds} ms");
}

CancellationTokenSource cancellationTokenSource = new();

bool scanning = false;

async void ScanLoop(CancellationToken cancellationToken)
{
	while (!cancellationToken.IsCancellationRequested)
	{
		await CaptureFrame();
		try
		{
			await Task.Delay(1000, cancellationToken);
		}
		catch (OperationCanceledException)
		{
			break;
		}
	}
}

void StartScan()
{
	if (scanning) return;
	Console.WriteLine("Scanning...");
	scanning = true;
	cancellationTokenSource = new CancellationTokenSource();
	ScanLoop(cancellationTokenSource.Token);
}
void StopScan()
{
	if (!scanning) return;
	Console.WriteLine("Stopping...");
	cancellationTokenSource.Cancel();
	scanning = false;
}

while (true)
{
	// Read commands from control stream
	byte[] command = new byte[3];
	await ReadExact(controlStream, command);

	switch (command[0])
	{
		case 0x01: // Start scan
			StartScan();
			break;
		case 0x02: // Stop scan
			StopScan();
			break;
		default:
			Console.WriteLine($"Unknown command: {command[0]}");
			break;
	}
}