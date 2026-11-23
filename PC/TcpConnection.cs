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
		try
		{
			listener.Start();
			open = true;
			Logger.Success($"Capture server started on port {port}");
			Logger.Log($"Waiting for capture client on port {port}...");

			Task.Run(async () =>
			{
				while (open)
				{
					try
					{
						using TcpClient client = await listener.AcceptTcpClientAsync();
						string remoteEndPoint = client.Client.RemoteEndPoint?.ToString() ?? "unknown";
						Logger.Success($"Capture client connected from {remoteEndPoint}");

						using NetworkStream stream = client.GetStream();
						byte[] message = new byte[messageSize];
						while (open)
						{
							int bytesRead = await ReadExact(stream, message);
							if (bytesRead != message.Length)
							{
								if (bytesRead > 0)
									Logger.Warning($"Capture connection ended after only {bytesRead} of {message.Length} frame bytes");
								break;
							}

							OnMessageReceived?.Invoke(message);
						}

						Logger.Warning($"Capture client disconnected from {remoteEndPoint}");
					}
					catch (ObjectDisposedException)
					{
						if (open)
							Logger.Warning("Capture listener closed unexpectedly");
					}
					catch (SocketException ex)
					{
						if (open)
							Logger.Error($"Capture connection failed: {ex.Message}");
					}
					catch (IOException ex)
					{
						if (open)
							Logger.Error($"Capture stream failed: {ex.Message}");
					}
					catch (Exception ex)
					{
						if (open)
							Logger.Error($"Unexpected capture server error: {ex.GetType().Name}: {ex.Message}");
					}
				}
			});
		}
		catch (Exception ex)
		{
			Logger.Error($"Could not start capture server on port {port}: {ex.Message}");
			throw;
		}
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
		if (open)
		{
			open = false;
			listener.Stop();
			Logger.Warning("Capture server stopped");
		}
		GC.SuppressFinalize(this);
	}
}