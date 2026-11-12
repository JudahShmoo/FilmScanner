using System.Diagnostics.CodeAnalysis;

namespace Common;
public static class ConfigHelper
{
	private static readonly Type[] EnumTypes =
	[
		typeof(FilmType),
		typeof(AutoStopMode),
		typeof(CameraResolutions),
		typeof(FileTypes),
		typeof(ScanState)
	];
	private static bool TryParseEnum(string str, [NotNullWhen(true)] out object? result)
	{
		result = EnumTypes
			.Select(type =>
			{
				bool success = Enum.TryParse(type, str, ignoreCase: true, out object? parsed);
				return (success, parsed);
			})
			.FirstOrDefault(tuple => tuple.success).parsed;

		return result != null;
	}

	public static object Parse(string str)
	{
		string trimmed = str.Trim();
		if (bool.TryParse(trimmed, out bool boolResult)) return boolResult;
		if (int.TryParse(trimmed, out int intResult)) return intResult;
		if (double.TryParse(trimmed, out double doubleResult)) return doubleResult;
		if (TryParseEnum(trimmed, out object? enumResult)) return enumResult;
		return trimmed;
	}
}