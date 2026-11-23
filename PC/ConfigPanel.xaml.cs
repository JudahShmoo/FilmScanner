using System;
using System.Collections.Generic;
using System.Diagnostics;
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
public partial class ConfigPanel : UserControl
{
	public ConfigPanel()
	{
		Frame.ColorFilterArray = new ColorFilterArray(ColorEnum.Red, ColorEnum.Green, ColorEnum.Green, ColorEnum.Blue);
		Frame.BitsPerSample = 16;
		Frame.BlackLevel = 0x100;
		Frame.WhiteLevel = 0xFFFF;
		Frame.RedGain = 2.3f;
		Frame.BlueGain = 1.9f;

		InitializeComponent();
	}
	private void OnRedGainChanged(object sender, RoutedEventArgs e)
	{
		Frame.RedGain = RedGain.Value;
	}
	private void OnBlueGainChanged(object sender, RoutedEventArgs e)
	{
		Frame.BlueGain = BlueGain.Value;
	}
	private void OnExposureTimeChanged(object sender, RoutedEventArgs e)
	{
		Debug.WriteLine($"Exposure Time: {ExposureTime.Value}");
	}
	private void OnBlackLevelChanged(object sender, RoutedEventArgs e)
	{
		Frame.BlackLevel = BlackLevel.Value;
	}
	private void OnWhiteLevelChanged(object sender, RoutedEventArgs e)
	{
		Frame.WhiteLevel = WhiteLevel.Value;
	}
	private void OnPlotterEnabledChanged(object sender, RoutedEventArgs e)
	{
		Debug.WriteLine($"Plotter Enabled: {PlotterEnabled.IsChecked}");
	}
	private void OnCFAChanged(object sender, RoutedEventArgs e)
	{
		if (ColourButton0 == null || ColourButton1 == null || ColourButton2 == null || ColourButton3 == null) return;
		static ColorEnum ToEnum(Brush brush) => brush switch
		{
			SolidColorBrush { Color: Color c } when c == Colors.Red => ColorEnum.Red,
			SolidColorBrush { Color: Color c } when c == Colors.Green => ColorEnum.Green,
			SolidColorBrush { Color: Color c } when c == Colors.Blue => ColorEnum.Blue,
			_ => throw new InvalidOperationException($"Unexpected brush color: {brush}")
		};
		Frame.ColorFilterArray = new ColorFilterArray(ToEnum(ColourButton0.Colour), ToEnum(ColourButton1.Colour), ToEnum(ColourButton2.Colour), ToEnum(ColourButton3.Colour));
	}
}