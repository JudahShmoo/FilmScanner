using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace FilmScannerPC;

public partial class MainWindow : Window
{
	private readonly TcpConnection captureStream;
	private readonly TcpConnection controlStream;
	private volatile bool windowClosed;

	public MainWindow()
	{
		InitializeComponent();
		App app = (App)Application.Current;
		captureStream = app.CaptureStream;
		controlStream = app.ControlStream;
		Logger.OnLog += OnLog;
		Logger.Log("Main window initialized");
		PreviewBorder.SizeChanged += PreviewBorder_SizeChanged;
		captureStream.OnMessageReceived += OnCaptureFrame;
		controlStream.OnMessageReceived += OnControlStreamMessageReceived;
		Closed += OnMainWindowClosed;
		captureStream.OnClientConnected += OnClientConnectionChanged;
		captureStream.OnClientDisconnected += OnClientConnectionChanged;
		controlStream.OnClientConnected += OnClientConnectionChanged;
		controlStream.OnClientDisconnected += OnClientConnectionChanged;
		OnClientConnectionChanged();
	}
	private ushort? latestPlotterSignal;

	private void OnControlStreamMessageReceived(byte[] message)
	{
		if (message.Length < 3)
			return;
		TCPCommands command = (TCPCommands)message[0];
		ushort parameter = BitConverter.ToUInt16(message, 1);
		switch (command)
		{
			case TCPCommands.REPORT_PLOTTER_INFO_A:
				latestPlotterSignal = parameter;
				break;
			case TCPCommands.REPORT_PLOTTER_INFO_B:
				if (latestPlotterSignal is ushort signal)
					Plotter.PublishSample(signal, parameter);
				break;
			case TCPCommands.REPORT_FPS:
				float fps = parameter / 100f;
				Dispatcher.Invoke(() => FpsText.Text = $"FPS: {fps:F2}");
				break;
			default:
				Logger.Warning($"Unknown control stream command: {command}");
				break;
		}
	}

	private void OnClientConnectionChanged()
	{
		if (windowClosed || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
			return;

		bool connected = captureStream.IsConnected && controlStream.IsConnected;
		Dispatcher.Invoke(() =>
		{
			if (windowClosed)
				return;

			if (connected)
			{
				StatusText.Text = "Connected";
				StatusBorder.Background = Brushes.LightGreen;
			}
			else
			{
				StatusText.Text = "Disconnected";
				StatusBorder.Background = Brushes.Red;
			}
		});
	}

	private void OnLog(string message, Logger.LogLevel level)
	{
		Dispatcher.Invoke(() =>
		{
			if (level == Logger.LogLevel.Error && LoggerRow.Height.Value < 10)
				LoggerRow.Height = new GridLength(100);

			TextBlock textBlock = new()
			{
				Text = message,
				TextWrapping = TextWrapping.Wrap,
				Foreground = level switch
				{
					Logger.LogLevel.Info => Brushes.White,
					Logger.LogLevel.Warning => Brushes.Yellow,
					Logger.LogLevel.Error => Brushes.Red,
					Logger.LogLevel.Success => Brushes.LightGreen,
					_ => Brushes.White
				}
			};
			LogView.Children.Add(textBlock);
			if (LogView.Children.Count > 1000)
				LogView.Children.RemoveAt(0);

			LogScrollViewer.ScrollToEnd();
		});
	}

	private void OnCaptureFrame(byte[] frameBytes)
	{
		try
		{
			Frame frame = new(frameBytes);
			WriteableBitmap bitmap = frame.ToBitmap();
			Dispatcher.Invoke(() => Preview.Source = bitmap);

			if (currentState == State.LivePreview || currentState == State.Idle) return;

			byte[] dngBytes = frame.ToDNG();
			string filePath = Dispatcher.Invoke(() =>
			{
				ushort photoIndex = ++configPanel.CurrentPhotoIndex;
				return System.IO.Path.Combine(
					configPanel.CurrentSaveDirectory,
					$"{configPanel.CurrentFilePrefix}{photoIndex:D4}.dng");
			});
			using FileStream fileStream = new(filePath, FileMode.Create, FileAccess.Write);
			fileStream.Write(dngBytes, 0, dngBytes.Length);
			Logger.Success($"Capture frame saved ({frameBytes.Length} bytes)");

			if (currentState == State.SingleCapture)
				currentState = State.Idle;
		}
		catch (Exception ex)
		{
			Logger.Error($"Could not render capture frame: {ex.GetType().Name}: {ex.Message}");
		}
	}

	private void OnMainWindowClosed(object? sender, EventArgs e)
	{
		windowClosed = true;
		captureStream.OnMessageReceived -= OnCaptureFrame;
		captureStream.OnClientConnected -= OnClientConnectionChanged;
		captureStream.OnClientDisconnected -= OnClientConnectionChanged;
		controlStream.OnClientConnected -= OnClientConnectionChanged;
		controlStream.OnClientDisconnected -= OnClientConnectionChanged;
		Logger.Log("Main window closed");
		Logger.OnLog -= OnLog;
	}

	private void Preview_MouseWheel(object sender, MouseWheelEventArgs e)
	{
		double factor = e.Delta > 0 ? 1.1 : 1.0 / 1.1;
		double oldScale = PreviewScale.ScaleX;
		double newScale = Math.Clamp(oldScale * factor, 1, 50.0);

		Point mouse = e.GetPosition(PreviewBorder);
		Point renderedImageOrigin = Preview.TransformToVisual(PreviewBorder).Transform(new Point(0, 0));
		Point imageOrigin = new(
			renderedImageOrigin.X - PreviewTranslate.X,
			renderedImageOrigin.Y - PreviewTranslate.Y);

		Point imagePoint = new(
			(mouse.X - imageOrigin.X - PreviewTranslate.X) / oldScale,
			(mouse.Y - imageOrigin.Y - PreviewTranslate.Y) / oldScale);

		PreviewTranslate.X = mouse.X - imageOrigin.X - imagePoint.X * newScale;
		PreviewTranslate.Y = mouse.Y - imageOrigin.Y - imagePoint.Y * newScale;

		PreviewScale.ScaleX = newScale;
		PreviewScale.ScaleY = newScale;
		ClampPreviewPan();
		e.Handled = true;
	}

	private Point previewPanStart;
	private Point previewPanOrigin;
	private void Preview_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		previewPanStart = e.GetPosition(PreviewBorder);
		previewPanOrigin = new Point(PreviewTranslate.X, PreviewTranslate.Y);
		PreviewBorder.CaptureMouse();
	}
	private void Preview_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
	{
		PreviewBorder.ReleaseMouseCapture();
	}
	private void Preview_MouseMove(object sender, MouseEventArgs e)
	{
		if (!PreviewBorder.IsMouseCaptured) return;

		Vector delta = e.GetPosition(PreviewBorder) - previewPanStart;
		Debug.WriteLine(delta);
		PreviewTranslate.X = previewPanOrigin.X + delta.X;
		PreviewTranslate.Y = previewPanOrigin.Y + delta.Y;
		ClampPreviewPan();
	}

	private void ClampPreviewPan()
	{
		double scaledWidth = Preview.ActualWidth * PreviewScale.ScaleX;
		double scaledHeight = Preview.ActualHeight * PreviewScale.ScaleY;

		Point transformedOrigin = Preview.TransformToVisual(PreviewBorder).Transform(new Point(0, 0));
		double originX = transformedOrigin.X - PreviewTranslate.X;
		double originY = transformedOrigin.Y - PreviewTranslate.Y;

		if (scaledWidth <= PreviewBorder.ActualWidth)
		{
			PreviewTranslate.X = (PreviewBorder.ActualWidth - scaledWidth) / 2 - originX;
		}
		else
		{
			double minX = PreviewBorder.ActualWidth - originX - scaledWidth;
			double maxX = -originX;
			PreviewTranslate.X = Math.Clamp(PreviewTranslate.X, minX, maxX);
		}

		if (scaledHeight <= PreviewBorder.ActualHeight)
		{
			PreviewTranslate.Y = (PreviewBorder.ActualHeight - scaledHeight) / 2 - originY;
		}
		else
		{
			double minY = PreviewBorder.ActualHeight - originY - scaledHeight;
			double maxY = -originY;
			PreviewTranslate.Y = Math.Clamp(PreviewTranslate.Y, minY, maxY);
		}
	}

	private void PreviewBorder_SizeChanged(object sender, SizeChangedEventArgs e)
	{
		ClampPreviewPan();
	}

	private enum State { Idle, Scanning, LivePreview, SingleCapture }
	private State currentState = State.Idle;
	private readonly Brush greenBrush = new SolidColorBrush(Color.FromRgb(76, 175, 80));
	private void OnScanClicked(object sender, RoutedEventArgs e)
	{
		switch (currentState)
		{
			case State.Scanning:
				StopCurrent();
				break;

			case State.LivePreview:
				StopCurrent();
				goto case State.Idle;

			case State.SingleCapture:
			case State.Idle:
				if (configPanel.CurrentSaveDirectory.Length == 0)
				{
					Logger.Error("Cannot start scan: Save directory not set");
					return;
				}
				currentState = State.Scanning;
				SendControlCommand(TCPCommands.START_SCAN);
				ScanButton.Background = Brushes.Red;
				ScanButton.Content = "Stop";
				break;
		}
	}
	private void OnSingleCaptureClicked(object sender, RoutedEventArgs e)
	{
		StopCurrent();
		currentState = State.SingleCapture;
		SendControlCommand(TCPCommands.SINGLE_CAPTURE);
	}

	private void OnLivePreviewClicked(object sender, RoutedEventArgs e)
	{
		switch (currentState)
		{
			case State.LivePreview:
				StopCurrent();
				break;

			case State.Scanning:
				StopCurrent();
				goto case State.Idle;

			case State.SingleCapture:
			case State.Idle:
				currentState = State.LivePreview;
				SendControlCommand(TCPCommands.START_LIVE_PREVIEW);
				LivePreviewButton.Background = Brushes.Red;
				LivePreviewButton.Content = "Stop";
				break;
		}
	}

	private void StopCurrent()
	{
		switch (currentState)
		{
			case State.Scanning:
				SendControlCommand(TCPCommands.STOP_SCAN);
				ScanButton.Background = greenBrush;
				ScanButton.Content = "Scan";
				break;
			case State.LivePreview:
				SendControlCommand(TCPCommands.STOP_LIVE_PREVIEW);
				LivePreviewButton.Background = greenBrush;
				LivePreviewButton.Content = "Live Preview";
				break;
		}
		currentState = State.Idle;
	}

	private void SendControlCommand(TCPCommands command, ushort parameter = 0) =>
		controlStream.SendAsync([
			(byte)command,
			..BitConverter.GetBytes(parameter)
		]);
}