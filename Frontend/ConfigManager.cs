namespace Frontend;
public static class ConfigManager
{
	private static readonly Dictionary<string, Action<object>> _settingHandlers = [];
	public static event Action<string, object>? OnSettingChanged;
	public static Action<T> RegisterSetting<T>(string key, Action<T> onSettingChanged)
	{
		_settingHandlers[key] = value => onSettingChanged((T)value);
		return value => OnSettingChanged?.Invoke(key, value ?? (object)string.Empty);
	}
	public static void UpdateSettingFromBackend(string key, object value)
	{
		if (_settingHandlers.TryGetValue(key, out var handler)) handler(value);
	}
}