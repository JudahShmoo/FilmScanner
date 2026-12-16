using System.Configuration;
using System.Data;
using System.Windows;

namespace FilmScannerPC;

public partial class App : Application
{
	private const string PiHost = "super8.local";

	public TcpConnection CaptureStream { get; } = new(PiHost, 5092, 18580480);
	public TcpConnection ControlStream { get; } = new(PiHost, 5093, 3);

	public App()
	{
		Logger.Log("PC application started");
		Exit += OnAppExit;
	}

	private void OnAppExit(object sender, ExitEventArgs e)
	{
		Logger.Log("PC application shutting down");
		CaptureStream.Dispose();
		ControlStream.Dispose();
	}
}
