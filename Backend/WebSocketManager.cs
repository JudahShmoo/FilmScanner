using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
namespace Backend;
public static class WebSocketManager
{
	private static readonly ConcurrentDictionary<WebSocket, byte> sockets = new();

	public static async Task HandleSocket(WebSocket webSocket)
	{
		byte[] buffer = new byte[1024];
		sockets.TryAdd(webSocket, 0);

		try
		{
			while (true)
			{
				WebSocketReceiveResult result = await webSocket.ReceiveAsync(buffer, CancellationToken.None);

				if (result.MessageType == WebSocketMessageType.Close) break;

				string msg = Encoding.UTF8.GetString(buffer, 0, result.Count).Trim();
				
				foreach (string message in msg.Split('\n').Where(m => !string.IsNullOrWhiteSpace(m)))
					HandleMessage(message, webSocket);
			}
		}
		finally
		{
			sockets.TryRemove(webSocket, out _);
			webSocket.Dispose();
		}
	}

	private static async void HandleMessage(string msg, WebSocket webSocket)
	{
		Console.WriteLine("Received: " + msg);

		// Handle control commands first
		switch (msg)
		{
			case "get_settings":
				await SendMessage(
					webSocket,
					ConfigManager.AllSettings
						.Select(kvp => $"{kvp.Key}:{kvp.Value}")
						.Aggregate((a, b) => a + "\n" + b)
				);
				return;
		}

		// Parse settings format: "setting:value"
		string[] parts = msg.Split(':', 2);
		if (parts.Length != 2)
		{
			await SendError(webSocket, "Invalid format. Use 'setting:value' or a valid command.");
			await SendError(webSocket, "Message: " + msg);
			return;
		}

		string setting = parts[0].Trim();
		string value = parts[1].Trim();

		ConfigManager.ChangeSetting(setting, value);
		await SendMessage(webSocket, $"Set {setting} to {value}");
	}

	public static void UpdateImage(byte[] imageData)
	{
		foreach (WebSocket socket in sockets.Keys.Where(s => s.State == WebSocketState.Open))
		{
			socket.SendAsync(
				Encoding.UTF8.GetBytes("image"),
				WebSocketMessageType.Text,
				true,
				CancellationToken.None
			).Wait();
			socket.SendAsync(
				new ArraySegment<byte>(imageData),
				WebSocketMessageType.Binary,
				true,
				CancellationToken.None
			).Wait();
		}
	}
	public static void StopScan() => Broadcast("ScanStopped");

	private static async Task SendError(WebSocket webSocket, string errorMessage) =>
		await SendMessage(webSocket, "Error: " + errorMessage);
	private static async Task SendMessage(WebSocket webSocket, string message)
	{
		if (webSocket.State == WebSocketState.Open)
		{
			await webSocket.SendAsync(
				Encoding.UTF8.GetBytes(message),
				WebSocketMessageType.Text,
				true,
				CancellationToken.None
			);
		}
	}

	private static async void Broadcast(string message)
	{
		foreach (WebSocket socket in sockets.Keys)
			await SendMessage(socket, message);
	}
}
