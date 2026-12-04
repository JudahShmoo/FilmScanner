using System.Configuration;
using System.Data;
using System.Windows;

namespace PC;

public partial class App : Application
{
	public TcpConnection CaptureStream { get; } = new(5092, 18580480);
	public TcpConnection ControlStream { get; } = new(5093, 3);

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
