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
		Dispatcher.Invoke(() =>
		{
			Preview.Source = new Frame(frame)
			{
				ColorFilterArray = new ColorFilterArray(ColorEnum.Red, ColorEnum.Green, ColorEnum.Green, ColorEnum.Blue),
				BitsPerSample = 16,
				BlackLevel = 0x100,
				WhiteLevel = 0xFFFF,

				RedGain = 2.3f,
				BlueGain = 1.9f
			}.ToBitmap();
		});
	}
}