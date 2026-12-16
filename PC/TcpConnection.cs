using System.IO;
using System.Net.Sockets;

namespace FilmScannerPC;
public class TcpConnection : IDisposable
{
	public event Action<byte[]>? OnMessageReceived;

	private readonly string host;
	private readonly int port;
	private readonly int messageSize;
	private readonly Lock streamLock = new();
	private readonly SemaphoreSlim sendLock = new(1, 1);
	private readonly Queue<byte[]> pendingMessages = new();
	private readonly CancellationTokenSource shutdown = new();
	private NetworkStream? activeStream;
	private TcpClient? activeClient;
	private bool open = true;

	public event Action? OnClientConnected;
	public event Action? OnClientDisconnected;
	public bool IsConnected { get; private set; } = false;
	public TcpConnection(string host, int port, int messageSize)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(host);
		if (messageSize <= 0)
			throw new ArgumentOutOfRangeException(nameof(messageSize), "Message size must be greater than zero");

		this.host = host;
		this.port = port;
		this.messageSize = messageSize;
		_ = Task.Run(() => ConnectLoop(shutdown.Token));
	}

	private async Task ConnectLoop(CancellationToken cancellationToken)
	{
		while (open && !cancellationToken.IsCancellationRequested)
		{
			TcpClient? client = null;
			NetworkStream? stream = null;
			bool wasConnected = false;
			try
			{
				client = new TcpClient();
				await client.ConnectAsync(host, port, cancellationToken);
				stream = client.GetStream();

				await sendLock.WaitAsync(cancellationToken);
				try
				{
					lock (streamLock)
					{
						activeClient = client;
						activeStream = stream;
					}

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

				wasConnected = true;
				IsConnected = true;
				Logger.Success($"Connected to {host}:{port}");
				OnClientConnected?.Invoke();

				byte[] message = new byte[messageSize];
				while (open && !cancellationToken.IsCancellationRequested)
				{
					int bytesRead = await ReadExact(stream, message, cancellationToken);
					if (bytesRead != message.Length)
					{
						if (bytesRead > 0)
							Logger.Warning($"Connection ended after only {bytesRead} of {message.Length} message bytes");
						break;
					}

					byte[] copy = new byte[message.Length];
					Buffer.BlockCopy(message, 0, copy, 0, message.Length);
					OnMessageReceived?.Invoke(copy);
				}
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				break;
			}
			catch (SocketException ex)
			{
				if (open) Logger.Warning($"Could not connect to {host}:{port}: {ex.Message}");
			}
			catch (IOException ex)
			{
				if (open) Logger.Warning($"Connection to {host}:{port} ended: {ex.Message}");
			}
			catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex)
			{
				if (open) Logger.Error($"Unexpected client error: {ex.GetType().Name}: {ex.Message}");
			}
			finally
			{
				if (stream is not null)
				{
					await sendLock.WaitAsync();
					try
					{
						lock (streamLock)
						{
							if (ReferenceEquals(activeStream, stream))
							{
								activeStream = null;
								activeClient = null;
							}
						}
					}
					finally
					{
						sendLock.Release();
					}
				}

				client?.Dispose();
				IsConnected = false;
				if (wasConnected)
					OnClientDisconnected?.Invoke();
			}

			if (open && !cancellationToken.IsCancellationRequested)
			{
				Logger.Log($"Retrying connection to {host}:{port}...");
				try
				{
					await Task.Delay(1000, cancellationToken);
				}
				catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
				{
					break;
				}
			}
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

	private static async Task<int> ReadExact(Stream stream, byte[] buffer, CancellationToken cancellationToken)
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

	public void Dispose()
	{
		if (open)
		{
			open = false;
			shutdown.Cancel();
			TcpClient? client;
			lock (streamLock)
				client = activeClient;
			client?.Dispose();
			Logger.Warning("TCP client stopped");
		}
		GC.SuppressFinalize(this);
	}
}
