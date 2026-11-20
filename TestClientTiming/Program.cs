using System.Diagnostics;
using System.Net.Sockets;

TcpClient client = new();
await client.ConnectAsync("localhost", 5092);
using NetworkStream stream = client.GetStream();


byte[] frame = File.ReadAllBytes("../../../../example.raw");

Stopwatch watch = Stopwatch.StartNew();
await stream.WriteAsync(frame);
watch.Stop();

Console.WriteLine($"Write time: {watch.ElapsedMilliseconds} ms");
Console.ReadKey();