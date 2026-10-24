using Backend;
using System.Net.WebSockets;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
WebApplication app = builder.Build();
app.UseWebSockets();

app.Map("/ws", async context =>
{
	if (context.WebSockets.IsWebSocketRequest)
	{
		WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
		await WebSocketHandler.HandleAsync(socket);
	}
	else
	{
		context.Response.StatusCode = 400;
	}
});

app.MapGet("/", () => "Hello World!");

app.Run();
