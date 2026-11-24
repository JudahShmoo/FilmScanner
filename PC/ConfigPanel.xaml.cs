using System;
using System.Collections.Generic;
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
public partial class ConfigPanel : UserControl
{
	public ConfigPanel()
	{
		InitializeComponent();
		LoadStartingConfigs();
		Loaded += OnLoaded;
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
	{
		if (Window.GetWindow(this) is Window window)
		{
			window.Closed -= OnClosed;
			window.Closed += OnClosed;
		}
	}

	private void OnClosed(object? sender, EventArgs e)
	{
		SaveCurrentConfigs();
	}

	private void LoadStartingConfigs()
	{
		byte[] bytes;
		if (!File.Exists("config.bin"))
		{
			Logger.Warning("No config file found; creating one");
			bytes = [
				(byte)ColorEnum.Red, (byte)ColorEnum.Green, (byte)ColorEnum.Green, (byte)ColorEnum.Blue,	// CFA
				..BitConverter.GetBytes((ushort)16),														// Bits per sample
				..BitConverter.GetBytes((ushort)0x100),														// Black level
				..BitConverter.GetBytes((ushort)0xFFFF),													// White level
				..BitConverter.GetBytes(2.3f),																// Red gain
				..BitConverter.GetBytes(1.9f),																// Blue gain
				..BitConverter.GetBytes((ushort)9000)														// Exposure time
			];
			File.WriteAllBytes("config.bin", bytes);
		}
		else bytes = File.ReadAllBytes("config.bin");

		ColourButton0.ColourIndex = bytes[0];
		ColourButton1.ColourIndex = bytes[1];
		ColourButton2.ColourIndex = bytes[2];
		ColourButton3.ColourIndex = bytes[3];
		Frame.BitsPerSample = BitConverter.ToUInt16(bytes, 4);
		BlackLevel.SetValue(BitConverter.ToUInt16(bytes, 6));
		WhiteLevel.SetValue(BitConverter.ToUInt16(bytes, 8));
		RedGain.SetValue(BitConverter.ToSingle(bytes, 10));
		BlueGain.SetValue(BitConverter.ToSingle(bytes, 14));
		ExposureTime.SetValue(BitConverter.ToUInt16(bytes, 18));
	}

	private static void SaveCurrentConfigs()
	{
		try
		{
			byte[] bytes =
			[
				(byte)Frame.ColorFilterArray.A, (byte)Frame.ColorFilterArray.B, (byte)Frame.ColorFilterArray.C, (byte)Frame.ColorFilterArray.D,
				..BitConverter.GetBytes(Frame.BitsPerSample),
				..BitConverter.GetBytes(Frame.BlackLevel),
				..BitConverter.GetBytes(Frame.WhiteLevel),
				..BitConverter.GetBytes(Frame.RedGain),
				..BitConverter.GetBytes(Frame.BlueGain),
				..BitConverter.GetBytes((ushort)9000)
			];
			File.WriteAllBytes("config.bin", bytes);
			Logger.Log("Current configs saved");
		}
		catch (Exception ex)
		{
			Logger.Error($"Could not save configs: {ex.GetType().Name}: {ex.Message}");
		}
	}

	private void OnRedGainChanged(object sender, RoutedEventArgs e)
	{
		Frame.RedGain = RedGain.Value;
		Logger.Log($"Red gain set to {Frame.RedGain:F3}");
	}
	private void OnBlueGainChanged(object sender, RoutedEventArgs e)
	{
		Frame.BlueGain = BlueGain.Value;
		Logger.Log($"Blue gain set to {Frame.BlueGain:F3}");
	}
	private void OnExposureTimeChanged(object sender, RoutedEventArgs e)
	{
		Logger.Log($"Exposure time set to {ExposureTime.Value} us");
	}
	private void OnBlackLevelChanged(object sender, RoutedEventArgs e)
	{
		Frame.BlackLevel = BlackLevel.Value;
		Logger.Log($"Black level set to {Frame.BlackLevel}");
	}
	private void OnWhiteLevelChanged(object sender, RoutedEventArgs e)
	{
		Frame.WhiteLevel = WhiteLevel.Value;
		Logger.Log($"White level set to {Frame.WhiteLevel}");
	}
	private void OnPlotterEnabledChanged(object sender, RoutedEventArgs e)
	{
		Logger.Log($"Plotter {(PlotterEnabled.IsChecked == true ? "enabled" : "disabled")}");
	}
	private void OnCFAChanged(object sender, RoutedEventArgs e)
	{
		if (ColourButton0 == null || ColourButton1 == null || ColourButton2 == null || ColourButton3 == null) return;
		Frame.ColorFilterArray = ColorFilterArray.FromBrushes(ColourButton0.Colour, ColourButton1.Colour, ColourButton2.Colour, ColourButton3.Colour);
		Logger.Log($"Colour filter array set to {Frame.ColorFilterArray.A}/{Frame.ColorFilterArray.B}/{Frame.ColorFilterArray.C}/{Frame.ColorFilterArray.D}");
	}
}