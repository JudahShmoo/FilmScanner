using Microsoft.JSInterop;
namespace Frontend;

public class WebsocketManager(IJSRuntime js)
{
	private bool ready = false;
	private readonly Queue<string> messageQueue = [];
	private readonly IJSRuntime js = js;
	private DotNetObjectReference<WebsocketManager>? objRef;

	public void Initialize()
	{
		objRef = DotNetObjectReference.Create(this);
		js.InvokeVoidAsync("wsInterop.initialize", objRef);
	}

	[JSInvokable]
	public async void OnOpen()
	{
		ready = true;
		while (messageQueue.Count > 0)
			await js.InvokeVoidAsync("wsInterop.send", messageQueue.Dequeue());
	}

	[JSInvokable]
	public void OnClose()
	{
		ready = false;
	}

	[JSInvokable]
	public void OnError() { }

	[JSInvokable]
	public void OnMessageString(string msg)
	{
		if (msg.Contains(':'))
		{
			var parts = msg.Split(':', 2);
			ConfigManager.UpdateSettingFromBackend(parts[0], parts[1]);
		}
	}

	[JSInvokable]
	public void OnMessageBytes(byte[] bytes) { }

	public async void Send(string msg)
	{
		if (!ready)
		{
			messageQueue.Enqueue(msg);
			return;
		}
		await js.InvokeVoidAsync("wsInterop.send", msg);
	}
}
