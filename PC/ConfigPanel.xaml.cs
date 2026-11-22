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
		InitializeComponent();
	}
	private void OnRedGainChanged(object sender, RoutedEventArgs e)
	{
		Debug.WriteLine($"Red Gain: {RedGain.Value}");
	}
	private void OnBlueGainChanged(object sender, RoutedEventArgs e)
	{
		Debug.WriteLine($"Blue Gain: {BlueGain.Value}");
	}
	private void OnExposureTimeChanged(object sender, RoutedEventArgs e)
	{
		Debug.WriteLine($"Exposure Time: {ExposureTime.Value}");
	}
	private void OnBlackLevelChanged(object sender, RoutedEventArgs e)
	{
		Debug.WriteLine($"Black Level: {BlackLevel.Value}");
	}
	private void OnWhiteLevelChanged(object sender, RoutedEventArgs e)
	{
		Debug.WriteLine($"White Level: {WhiteLevel.Value}");
	}
	private void OnPlotterEnabledChanged(object sender, RoutedEventArgs e)
	{
		Debug.WriteLine($"Plotter Enabled: {PlotterEnabled.IsChecked}");
	}
	private void OnCFAChanged(object sender, RoutedEventArgs e)
	{
		if (ColourButton0 == null || ColourButton1 == null || ColourButton2 == null || ColourButton3 == null) return;
		static char ToChar(Brush brush) => brush switch
		{
			SolidColorBrush { Color: Color c } when c == Colors.Red => 'R',
			SolidColorBrush { Color: Color c } when c == Colors.Green => 'G',
			SolidColorBrush { Color: Color c } when c == Colors.Blue => 'B',
			_ => '_'
		};
		Debug.WriteLine($"Colour Filter Array: {ToChar(ColourButton0.Colour)}{ToChar(ColourButton1.Colour)}{ToChar(ColourButton2.Colour)}{ToChar(ColourButton3.Colour)}");
	}
}