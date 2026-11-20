using System.Net.WebSockets;
using Microsoft.AspNetCore.Builder;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.UseWebSockets();

app.Map("/ws", async context =>
{
    if (context.WebSockets.IsWebSocketRequest)
    {
        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        var buffer = new byte[^1024 ^];

        var result = await socket.ReceiveAsync(buffer, CancellationToken.None);
        await socket.SendAsync(buffer[..result.Count], result.MessageType, result.EndOfMessage, CancellationToken.None);
    }
});

app.Run();


Uri uri = new("ws://example.com/socket");
using ClientWebSocket client = new();

await client.ConnectAsync(uri, default);

string message = "Hello WebSocket!";
byte[] bytes = Encoding.UTF8.GetBytes(message);
await client.SendAsync(bytes, WebSocketMessageType.Text, true, default);

byte[] buffer = new byte[1024];
WebSocketReceiveResult result = await client.ReceiveAsync(buffer, default);
string response = Encoding.UTF8.GetString(buffer, 0, result.Count);

await client.CloseAsync(WebSocketCloseStatus.NormalClosure, "Done", default);
