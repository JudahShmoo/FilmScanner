namespace Common;
public static class ConfigHelper
{
	public static object Parse(string str)
	{
		string trimmed = str.Trim();
		if (bool.TryParse(trimmed, out bool boolResult)) return boolResult;
		if (int.TryParse(trimmed, out int intResult)) return intResult;
		if (double.TryParse(trimmed, out double doubleResult)) return doubleResult;
		if (Enum.TryParse(trimmed, out FilmType filmTypeResult)) return filmTypeResult;
		if (Enum.TryParse(trimmed, out AutoStopMode autoStopModeResult)) return autoStopModeResult;
		if (Enum.TryParse(trimmed, out CameraResolutions cameraResResult)) return cameraResResult;
		if (Enum.TryParse(trimmed, out FileTypes fileTypes)) return fileTypes;
		return trimmed;
	}
}