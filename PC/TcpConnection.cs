using System.IO;
using System.Net;
using System.Net.Sockets;

namespace PC;
public class TcpConnection : IDisposable
{
	public event Action<byte[]>? OnMessageReceived;

	private readonly TcpListener listener;
	private readonly int messageSize;
	private readonly Lock streamLock = new();
	private readonly SemaphoreSlim sendLock = new(1, 1);
	private readonly Queue<byte[]> pendingMessages = new();
	private NetworkStream? activeStream;
	private bool open = false;

	public event Action? OnClientConnected;
	public event Action? OnClientDisconnected;
	public bool IsConnected { get; private set; } = false;
	public TcpConnection(int port, int messageSize)
	{
		if (messageSize <= 0)
			throw new ArgumentOutOfRangeException(nameof(messageSize), "Message size must be greater than zero");

		this.messageSize = messageSize;
		listener = new(IPAddress.Any, port);
		try
		{
			listener.Start();
			open = true;
			Logger.Success($"Server started on port {port}");
			Logger.Log($"Waiting for client on port {port}...");

			Task.Run(async () =>
			{
				while (open)
				{
					NetworkStream? connectedStream = null;
					try
					{
						using TcpClient client = await listener.AcceptTcpClientAsync();
						string remoteEndPoint = client.Client.RemoteEndPoint?.ToString() ?? "unknown";
						Logger.Success($"Client connected from {remoteEndPoint}");
						IsConnected = true;
						OnClientConnected?.Invoke();

						using NetworkStream stream = client.GetStream();
						connectedStream = stream;
						await sendLock.WaitAsync();
						try
						{
							lock (streamLock)
								activeStream = stream;

							while (pendingMessages.TryPeek(out byte[]? pendingMessage))
							{
								await WriteExact(stream, pendingMessage);
								pendingMessages.Dequeue();
							}
						}
						finally
						{
							sendLock.Release();
						}

						byte[] message = new byte[messageSize];
						while (open)
						{
							int bytesRead = await ReadExact(stream, message);
							if (bytesRead != message.Length)
							{
								if (bytesRead > 0)
									Logger.Warning($"Connection ended after only {bytesRead} of {message.Length} frame bytes");
								break;
							}
                            byte[] copy = new byte[message.Length];
                            Buffer.BlockCopy(message, 0, copy, 0, message.Length);

                            OnMessageReceived?.Invoke(copy);
						}

						Logger.Warning($"Client disconnected from {remoteEndPoint}");
					}
					catch (ObjectDisposedException)
					{
						if (open) Logger.Warning("Listener closed unexpectedly");
					}
					catch (SocketException ex)
					{
						if (open) Logger.Error($"Connection failed: {ex.Message}");
					}
					catch (IOException ex)
					{
						if (open) Logger.Error($"Stream failed: {ex.Message}");
					}
					catch (Exception ex)
					{
						if (open) Logger.Error($"Unexpected server error: {ex.GetType().Name}: {ex.Message}");
					}
					finally
					{
						if (connectedStream is not null)
						{
							await sendLock.WaitAsync();
							try
							{
								lock (streamLock)
								{
									if (ReferenceEquals(activeStream, connectedStream))
										activeStream = null;
								}
							}
							finally
							{
								sendLock.Release();
							}
						}

						IsConnected = false;
						OnClientDisconnected?.Invoke();
					}
				}
			});
		}
		catch (Exception ex)
		{
			Logger.Error($"Could not start server on port {port}: {ex.Message}");
			throw;
		}
	}

	public async void SendAsync(byte[] message)
	{
		ArgumentNullException.ThrowIfNull(message);
		if (message.Length != messageSize)
			throw new ArgumentException($"Message must contain exactly {messageSize} bytes", nameof(message));

		await sendLock.WaitAsync();
		try
		{
			NetworkStream? stream;
			lock (streamLock)
				stream = activeStream;

			if (!open)
				throw new InvalidOperationException("Connection is closed");

			if (stream is null)
			{
				pendingMessages.Enqueue((byte[])message.Clone());
				return;
			}

			await WriteExact(stream, message);
		}
		finally
		{
			sendLock.Release();
		}
	}
	private static async Task WriteExact(Stream stream, byte[] buffer) => await stream.WriteAsync(buffer.AsMemory());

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
			lock (streamLock)
				activeStream = null;
			listener.Stop();
			Logger.Warning("Capture server stopped");
		}
		GC.SuppressFinalize(this);
	}
}