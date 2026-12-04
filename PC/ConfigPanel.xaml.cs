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
    TcpConnection ControlStream => ((App)Application.Current).ControlStream;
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
				..BitConverter.GetBytes((ushort)9000),														// Exposure time
				..BitConverter.GetBytes((ushort)FilmTypes.Super8),											// Film type
				0b11,																						// flags: Auto PT level, Auto min steps
				..BitConverter.GetBytes((ushort)0),															// PT level
				..BitConverter.GetBytes((ushort)0),															// Min frame steps
				5,																							// Scan speed
				..BitConverter.GetBytes((ushort)350),														// Stall time
				..BitConverter.GetBytes((ushort)145)														// UV level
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

        FilmType.SelectedIndex = BitConverter.ToUInt16(bytes, 20);
		AutoPTLevel.IsChecked = (bytes[22] & 0b01) != 0;
		AutoMinSteps.IsChecked = (bytes[22] & 0b10) != 0;
        PTLevel.SetValue(BitConverter.ToUInt16(bytes, 23));
        MinSteps.SetValue(BitConverter.ToUInt16(bytes, 25));
        ScanSpeed.SetValue(bytes[27]);
        StallTime.SetValue(BitConverter.ToUInt16(bytes, 28));
        UVLevel.SetValue(BitConverter.ToUInt16(bytes, 30));
    }

	private void SaveCurrentConfigs()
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
				..BitConverter.GetBytes((ushort)9000),
				..BitConverter.GetBytes((ushort)FilmType.SelectedIndex),
				(byte)(	(AutoPTLevel.IsChecked  == true ? 0b01 : 0) |
						(AutoMinSteps.IsChecked == true ? 0b10 : 0)),
                ..BitConverter.GetBytes(PTLevel.Value),
				..BitConverter.GetBytes(MinSteps.Value),
				(byte)ScanSpeed.Value,
				..BitConverter.GetBytes(StallTime.Value),
				..BitConverter.GetBytes(UVLevel.Value)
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

	private void OnAutoPTLevelChanged(object sender, RoutedEventArgs e)
	{
		if (PTLevelRow == null || PTLevel == null || AutoPTLevel == null) return;
		PTLevelRow.Visibility = AutoPTLevel.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
		ushort ptValue = (ushort)(AutoPTLevel.IsChecked == true ? 0 : PTLevel.Value);
        ControlStream.SendAsync([(byte)TCPCommands.SET_PT_LEVEL, ..BitConverter.GetBytes(ptValue)]);
        Logger.Log($"PT Level set to {ptValue}");
	}
	private void OnPTLevelChanged(object sender, RoutedEventArgs e)
    {
        if (PTLevel == null) return;
        ControlStream.SendAsync([(byte)TCPCommands.SET_PT_LEVEL, ..BitConverter.GetBytes(PTLevel.Value)]);
        Logger.Log($"PT level set to {PTLevel.Value}");
    }
	private void OnAutoMinStepsChanged(object sender, RoutedEventArgs e)
	{
		if (MinStepsRow == null || MinSteps == null || AutoMinSteps == null) return;
		MinStepsRow.Visibility = AutoMinSteps.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
		ushort minStepsValue = (ushort)(AutoMinSteps.IsChecked == true ? 0 : MinSteps.Value);
        ControlStream.SendAsync([(byte)TCPCommands.SET_MIN_FRAME_STEPS, ..BitConverter.GetBytes(minStepsValue)]);
        Logger.Log($"Minimum frame steps set to {minStepsValue}");
	}
	private void OnMinStepsChanged(object sender, RoutedEventArgs e)
    {
        if (MinSteps == null) return;
        ControlStream.SendAsync([(byte)TCPCommands.SET_MIN_FRAME_STEPS, ..BitConverter.GetBytes(MinSteps.Value)]);
        Logger.Log($"Minimum frame steps set to {MinSteps.Value}");
    }
	private void OnScanSpeedChanged(object sender, RoutedEventArgs e)
    {
        if (ScanSpeed == null) return;
        ControlStream.SendAsync([(byte)TCPCommands.SET_SCAN_SPEED, ..BitConverter.GetBytes(ScanSpeed.Value)]);
        Logger.Log($"Scan speed set to {ScanSpeed.Value}");
    }
    private void OnStallTimeChanged(object sender, RoutedEventArgs e)
    {
        if (StallTime == null) return;
        ControlStream.SendAsync([(byte)TCPCommands.SET_STALL_TIME, ..BitConverter.GetBytes(StallTime.Value)]);
        Logger.Log($"Stall time set to {StallTime.Value}");
    }
	private void OnUVLevelChanged(object sender, RoutedEventArgs e)
    {
        if (UVLevel == null) return;
        ControlStream.SendAsync([(byte)TCPCommands.SET_UV_LEVEL, ..BitConverter.GetBytes(UVLevel.Value)]);
        Logger.Log($"UV level set to {UVLevel.Value}");
    }
    private void OnFilmTypeChanged(object sender, RoutedEventArgs e)
    {
        if (FilmType == null) return;
        ControlStream.SendAsync([(byte)TCPCommands.SET_FILM_TYPE, ..BitConverter.GetBytes((ushort)FilmType.SelectedIndex)]);
        Logger.Log($"Film type set to {FilmType.SelectionBoxItem}");
    }
}