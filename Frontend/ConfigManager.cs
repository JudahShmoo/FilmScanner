using Common;
namespace Frontend;
public static class ConfigManager
{
	private static WebsocketManager? WS { get; set; }
	public static void Initialize(WebsocketManager ws)
	{
		WS = ws;
		WS.OnMessageString += OnMessageReceived;
	}
	private static readonly Dictionary<string, Action<object>> _settingHandlers = [];
	public static Action<T> RegisterSetting<T>(string key, Action<T> onSettingChanged)
	{
		_settingHandlers[key] = value => onSettingChanged((T)value);
		return value =>
		{
			WS?.Send($"{key}:{value}");
		};
	}
	private static void OnMessageReceived(string msg)
	{
		string[] parts = msg.Split(':', 2);
		if (parts.Length != 2) return;
		string key = parts[0];
		string value = parts[1];
		if (_settingHandlers.TryGetValue(key, out Action<object>? handler))
			handler(ConfigHelper.Parse(value));
	}
}