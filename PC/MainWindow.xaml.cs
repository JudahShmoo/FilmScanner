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

namespace PC;

public partial class MainWindow : Window
{
	public MainWindow()
	{
		InitializeComponent();
		Logger.OnLog += OnLog;
		Logger.Log("Main window initialized");
		PreviewBorder.SizeChanged += PreviewBorder_SizeChanged;
		((App)Application.Current).CaptureStream.OnMessageReceived += OnCaptureFrame;
		Closed += OnMainWindowClosed;
		TcpConnection captureStream = ((App)Application.Current).CaptureStream;
		TcpConnection controlStream = ((App)Application.Current).ControlStream;
		captureStream.OnClientConnected += OnClientConnectionChanged;
		captureStream.OnClientDisconnected += OnClientConnectionChanged;
		controlStream.OnClientConnected += OnClientConnectionChanged;
		controlStream.OnClientDisconnected += OnClientConnectionChanged;
	}

	private void OnClientConnectionChanged()
	{
		TcpConnection captureStream = ((App)Application.Current).CaptureStream;
		TcpConnection controlStream = ((App)Application.Current).ControlStream;
		bool connected = captureStream.IsConnected && controlStream.IsConnected;
		Dispatcher.Invoke(() =>
		{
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

	private void OnCaptureFrame(byte[] frame)
	{
		try
		{
			WriteableBitmap bitmap = new Frame(frame).ToBitmap();
			Dispatcher.Invoke(() => Preview.Source = bitmap);
			Logger.Success($"Capture frame rendered ({frame.Length} bytes)");
		}
		catch (Exception ex)
		{
			Logger.Error($"Could not render capture frame: {ex.GetType().Name}: {ex.Message}");
		}
	}

	private void OnMainWindowClosed(object? sender, EventArgs e)
	{
		((App)Application.Current).CaptureStream.OnMessageReceived -= OnCaptureFrame;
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

	private bool isScanning = false;
	private readonly Brush greenBrush = new SolidColorBrush(Color.FromRgb(76, 175, 80));
	private async void OnScanClicked(object sender, RoutedEventArgs e)
	{
		TcpConnection controlStream = ((App)Application.Current).ControlStream;
        if (isScanning = !isScanning)
		{
			await controlStream.SendAsync([0x01, 0, 0]);
            ScanButton.Background = Brushes.Red;
			ScanButton.Content = "Stop";
		}
		else
        {
            await controlStream.SendAsync([0x02, 0, 0]);
			ScanButton.Background = greenBrush;
			ScanButton.Content = "Scan";
		}
	}
}