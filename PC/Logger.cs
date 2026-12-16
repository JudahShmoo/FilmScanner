namespace FilmScannerPC;

public static class Logger
{
	public enum LogLevel { Info, Warning, Error, Success }
	public static event Action<string, LogLevel>? OnLog;
	public static void Log(string message) =>
		OnLog?.Invoke($"[{DateTime.Now:HH:mm:ss}] {message}", LogLevel.Info);
	public static void Error(string message) =>
		OnLog?.Invoke($"[{DateTime.Now:HH:mm:ss}] {message}", LogLevel.Error);
	public static void Warning(string message) =>
		OnLog?.Invoke($"[{DateTime.Now:HH:mm:ss}] {message}", LogLevel.Warning);
	public static void Success(string message) =>
		OnLog?.Invoke($"[{DateTime.Now:HH:mm:ss}] {message}", LogLevel.Success);
}