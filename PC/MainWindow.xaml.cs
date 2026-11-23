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
		((App)Application.Current).CaptureStream.OnMessageReceived += OnCaptureFrame;
	}

	private void OnCaptureFrame(byte[] frame)
	{
		Dispatcher.Invoke(() => Preview.Source = new Frame(frame).ToBitmap());
	}
}