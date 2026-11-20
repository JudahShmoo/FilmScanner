using System.Net;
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

TcpListener listener = new(IPAddress.Any, 5092);

listener.Start();

while (true)
{

	Console.WriteLine("Waiting for client...");

	using TcpClient client = await listener.AcceptTcpClientAsync();

	Console.WriteLine("Client connected");

	using NetworkStream stream = client.GetStream();


	byte[] frame = new byte[18580480];
	while (await ReadExact(stream, frame) == frame.Length)
		Console.WriteLine("Received frame");

	Console.WriteLine("Client disconnected");

}