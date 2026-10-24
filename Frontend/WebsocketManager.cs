using Microsoft.JSInterop;
namespace Frontend;

public class WebsocketManager(IJSRuntime js)
{
	private bool ready = false;
	private readonly Queue<string> messageQueue = [];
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

	[JSInvokable]
	public async void CallOnOpen()
	{
		ready = true;
		while (messageQueue.Count > 0)
			await js.InvokeVoidAsync("wsInterop.send", messageQueue.Dequeue());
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
	public void CallOnMessageString(string msg) =>
		OnMessageString?.Invoke(msg);

	[JSInvokable]
	public void CallOnMessageBytes(byte[] bytes) =>
		OnMessageBytes?.Invoke(bytes);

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
