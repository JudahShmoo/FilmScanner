namespace Frontend;
public static class ConfigManager
{
	private static WebsocketManager? WS { get; set; }
	public static void Initialize(WebsocketManager ws) => WS = ws;
	private static readonly Dictionary<string, Action<object>> _settingHandlers = [];
	public static Action<T> RegisterSetting<T>(string key, Action<T> onSettingChanged)
	{
		_settingHandlers[key] = value => onSettingChanged((T)value);
		return value =>
		{
			WS?.Send($"{key}:{value}");
		};
	}
	public static void UpdateSettingFromBackend(string key, object value)
	{
		if (_settingHandlers.TryGetValue(key, out var handler)) handler(value);
	}
}