using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
namespace Frontend.Pages;
public partial class Home
{
	[Inject] public IJSRuntime JS { get; set; } = default!;
	[Inject] NavigationManager NavigationManager { get; set; } = default!;

	private DotNetObjectReference<Home> objRef = default!;

	protected override async Task OnInitializedAsync()
	{
		objRef = DotNetObjectReference.Create(this);

		#if DEBUG
			var wsUrl = "ws://localhost:5135/ws"; // backend HTTP port
		#else
			var uri = new Uri(NavigationManager.Uri);
			var wsUrl = $"ws://{uri.Host}:{uri.Port}/ws";
		#endif

		await JS.InvokeVoidAsync("wsInterop.connect", wsUrl, objRef);
		ConfigManager.OnSettingChanged += (setting, value) => Send($"{setting}:{value}");
		Send("InitFrontend");
	}

	[JSInvokable]
	public void OnOpen()
	{

	}

	[JSInvokable]
	public void OnClose()
	{

	}

	[JSInvokable]
	public void OnError()
	{

	}

	[JSInvokable]
	public void OnMessageString(string msg)
	{
		if (msg.Contains(':'))
		{
			string[] parts = msg.Split(':', 2);
			string setting = parts[0];
			string value = parts[1];
			ConfigManager.UpdateSettingFromBackend(setting, value);
		}
	}

	[JSInvokable]
	public void OnMessageBytes(byte[] bytes)
	{

	}

	private async void Send(string msg) =>
		await JS.InvokeVoidAsync("wsInterop.send", msg);
}