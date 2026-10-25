using Microsoft.JSInterop;
namespace Frontend;

public class WebsocketManager(IJSRuntime js)
{
	private bool ready = false;
	private string messageQueue = "";
	private readonly IJSRuntime js = js;
	private DotNetObjectReference<WebsocketManager>? objRef;
	public event Action<string>? OnMessageString;
	public event Action<byte[]>? OnMessageBytes;
	public event Action? OnOpen;
	public event Action? OnClose;
	public event Action? OnError;

	public void Initialize()
	{
		objRef = DotNetObjectReference.Create(this);
		js.InvokeVoidAsync("wsInterop.initialize", objRef);
	}

	public void Reconnect()
	{
		js.InvokeVoidAsync("wsInterop.initialize", objRef);
	}

	[JSInvokable]
	public async void CallOnOpen()
	{
		ready = true;
		if (messageQueue.Length > 0)
		{
			await js.InvokeVoidAsync("wsInterop.send", messageQueue);
			messageQueue = "";
		}
		OnOpen?.Invoke();
	}

	[JSInvokable]
	public void CallOnClose()
	{
		ready = false;
		OnClose?.Invoke();
	}

	[JSInvokable]
	public void CallOnError() => OnError?.Invoke();


	[JSInvokable]
	public void CallOnMessageString(string msg)
	{
		foreach (string message in msg.Split('\n').Where(m => !string.IsNullOrWhiteSpace(m)))
			OnMessageString?.Invoke(message);
	}

	[JSInvokable]
	public void CallOnMessageBytes(byte[] bytes) =>
		OnMessageBytes?.Invoke(bytes);

	public async void Send(string msg)
	{
		if (!ready)
		{
			messageQueue += msg + "\n";
			return;
		}
		await js.InvokeVoidAsync("wsInterop.send", msg);
	}
}
