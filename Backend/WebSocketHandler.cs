using System.Net.WebSockets;
using System.Text;
namespace Backend;
public static class WebSocketHandler
{
	public static async Task HandleAsync(WebSocket socket)
	{
		byte[] buffer = new byte[1024 * 4];

		while (socket.State == WebSocketState.Open)
		{
			WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, CancellationToken.None);

			if (result.MessageType == WebSocketMessageType.Close)
			{
				await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
				break;
			}

			// Echo message back for testing
			string message = Encoding.UTF8.GetString(buffer, 0, result.Count);
			byte[] response = Encoding.UTF8.GetBytes("Echo: " + message);

			await socket.SendAsync(response, WebSocketMessageType.Text, true, CancellationToken.None);
		}
	}
}
