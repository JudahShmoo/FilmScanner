using System.Net.WebSockets;
using System.Text;
using System.Diagnostics;

Stopwatch watch = new();


WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
WebApplication app = builder.Build();

app.MapGet("/", () => "Hello World!");
app.UseWebSockets();


app.Map("/ws", async context =>
{
	if (context.WebSockets.IsWebSocketRequest)
	{
		WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
		byte[] buffer = new byte[1024];

		try
		{
			while (true)
			{
				WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, CancellationToken.None);

				if (result.MessageType == WebSocketMessageType.Close)
				{
					await socket.CloseAsync(
						result.CloseStatus ?? WebSocketCloseStatus.NormalClosure,
						result.CloseStatusDescription,
						CancellationToken.None);
					break;
				}

				string msg = Encoding.UTF8.GetString(buffer, 0, result.Count);

				Console.WriteLine("Received from client: " + msg);

				byte[] responseBytes = Encoding.UTF8.GetBytes("Hello Client");
				await socket.SendAsync(responseBytes, WebSocketMessageType.Text, true, CancellationToken.None);
			}
		}
		finally
		{
			socket.Dispose();
		}
	}
	else
	{
		context.Response.StatusCode = 400;
	}
});

Task task = app.RunAsync();



Uri uri = new("ws://localhost:5092/ws");
using ClientWebSocket client = new();

await client.ConnectAsync(uri, default);

watch.Start();
byte[] bytes = Encoding.UTF8.GetBytes("Hello Server");
await client.SendAsync(bytes, WebSocketMessageType.Text, true, default);
watch.Stop();
Console.WriteLine($"Time taken to send message: {watch.ElapsedMilliseconds} ms");

byte[] buffer = new byte[1024];
WebSocketReceiveResult result = await client.ReceiveAsync(buffer, default);
string response = Encoding.UTF8.GetString(buffer, 0, result.Count);

Console.WriteLine("Response from server: " + response);


await client.CloseAsync(WebSocketCloseStatus.NormalClosure, "Done", default);


await task;