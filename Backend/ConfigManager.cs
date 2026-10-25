using Common;
namespace Backend;

public static class ConfigManager
{
	private static readonly string configPath = Path.Combine(AppContext.BaseDirectory, "Resources", "config.csv");

	private static readonly Dictionary<string, object> ConfigDictionary = [];
	private static readonly Dictionary<string, List<Action<object>>> OnConfigChange = [];
	public static Dictionary<string, string> AllSettings => ConfigDictionary.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.ToString() ?? "");

	static ConfigManager()
	{
		if (!File.Exists(configPath)) throw new FileNotFoundException("Config file not found", configPath);

		string csv = File.ReadAllText(configPath);
		string[] lines = csv.Split('\n');
		foreach (string line in lines)
		{
			if (string.IsNullOrWhiteSpace(line)) continue;
			string[] parts = line.Split(':');
			if (parts.Length != 2) continue;
			ConfigDictionary[parts[0]] = ConfigHelper.Parse(parts[1]);
			OnConfigChange[parts[0]] = [];
		}
	}
	public static void SubscribeToChange<T>(string key, Action<T> action)
	{
		if (!OnConfigChange.TryGetValue(key, out var list))
		{
			list = [];
			OnConfigChange[key] = list;
		}
		list.Add(obj =>
		{
			if (obj is T typedObj)
				action(typedObj);
		});
	}

	public static T GetSetting<T>(string key)
	{
		if (!ConfigDictionary.TryGetValue(key, out object? value))
			throw new KeyNotFoundException($"Setting '{key}' not found");
		if (value is T typedValue)
			return typedValue;
		if (value is IConvertible && typeof(T).IsPrimitive)
			return (T)Convert.ChangeType(value, typeof(T));
		if (typeof(T) == typeof(string))
			return (T)(object)(value?.ToString() ?? "");

		throw new KeyNotFoundException($"Setting '{key}' is not of type {typeof(T).Name}");
	}

	public static void ChangeSetting(string key, string value)
	{
		object parsedValue = ConfigHelper.Parse(value);
		ConfigDictionary[key] = parsedValue;
		if (!OnConfigChange.ContainsKey(key)) OnConfigChange[key] = [];
		OnConfigChange[key].ForEach(action => action(parsedValue));
		File.WriteAllText(configPath, string.Join("\n", ConfigDictionary.Select(kvp => $"{kvp.Key}:{kvp.Value}")));
	}
}