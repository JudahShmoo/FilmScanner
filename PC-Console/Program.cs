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

while (true)
{
	Console.WriteLine("Connecting to Pi...");
	try
	{
		using TcpClient client = new();
		await client.ConnectAsync("super8.local", 5092);
		Console.WriteLine("Connected to Pi");

		using NetworkStream stream = client.GetStream();
		byte[] frame = new byte[18580480];
		while (await ReadExact(stream, frame) == frame.Length)
			Console.WriteLine("Received frame");

		Console.WriteLine("Pi disconnected");
	}
	catch (SocketException ex)
	{
		Console.WriteLine($"Could not connect to Pi: {ex.Message}");
	}
	catch (IOException ex)
	{
		Console.WriteLine($"Frame stream ended: {ex.Message}");
	}

	await Task.Delay(1000);
}