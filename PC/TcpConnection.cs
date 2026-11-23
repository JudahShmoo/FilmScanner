using System.IO;
using System.Net;
using System.Net.Sockets;

namespace PC;
public class TcpConnection : IDisposable
{
	public event Action<byte[]>? OnMessageReceived;

	private readonly TcpListener listener;
	private bool open = false;
	public TcpConnection(int port, int messageSize)
	{
		listener = new(IPAddress.Any, port);
		listener.Start();
		open = true;
		Task.Run(async () =>
		{
			while (open)
			{
				Console.WriteLine("Waiting for client...");
				using TcpClient client = await listener.AcceptTcpClientAsync();
				Console.WriteLine("Client connected");

				using NetworkStream stream = client.GetStream();

				byte[] message = new byte[messageSize];
				while (await ReadExact(stream, message) == message.Length)
					OnMessageReceived?.Invoke(message);

				Console.WriteLine("Client disconnected");
			}
		});
	}

	private static async Task<int> ReadExact(Stream stream, byte[] buffer)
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

	public void Dispose()
	{
		open = false;
		listener.Stop();
		GC.SuppressFinalize(this);
	}
}