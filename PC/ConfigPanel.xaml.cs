using Microsoft.Win32;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using static System.Text.Encoding;

namespace FilmScannerPC;
public partial class ConfigPanel : UserControl
{
	public ConfigPanel()
	{
		InitializeComponent();
		Loaded += OnLoaded;
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
	{
		if (Window.GetWindow(this) is Window window)
		{
			LoadStartingConfigs();
			window.Closed -= OnClosed;
			window.Closed += OnClosed;
		}
	}

	private void OnClosed(object? sender, EventArgs e)
	{
		SaveCurrentConfigs();
	}

	public string CurrentSaveDirectory => SaveDirectoryText.Text;
	public string CurrentFilePrefix => FilePrefix.Text;
	public ushort CurrentPhotoIndex
	{
		get => PhotoIndex.Value;
		set => PhotoIndex.SetValue(value);
	}
	private void OnSaveButtonClicked(object sender, RoutedEventArgs e)
	{
		OpenFolderDialog dialog = new();
		if (dialog.ShowDialog() == true)
			SetSaveDirectory(dialog.FolderName);
	}
	private void SetSaveDirectory(string path)
	{
		if (string.IsNullOrEmpty(path)) { SaveDirectoryText.Visibility = Visibility.Collapsed; return; }
		if (!Directory.Exists(path)) { Logger.Error($"{path} does not exist"); return; }

		Logger.Log($"Set save location to {path}");
		SaveDirectoryText.Text = path;
		SaveDirectoryText.Visibility = Visibility.Visible;
	}
	private void OnFilePrefixChanged(object sender, TextChangedEventArgs e)
	{
		if (FilePrefix == null) return;
		Logger.Log($"File prefix set to {FilePrefix.Text}");
	}
	private void OnPhotoIndexChanged(object sender, RoutedEventArgs e)
	{
		if (PhotoIndex == null) return;
		Logger.Log($"Photo index set to {PhotoIndex.Value}");
	}

	private void LoadStartingConfigs()
	{
		byte[] bytes;
		if (!File.Exists("config.bin"))
		{
			Logger.Warning("No config file found; creating one");
			bytes = [
				(byte)ColorEnum.Red, (byte)ColorEnum.Green, (byte)ColorEnum.Green, (byte)ColorEnum.Blue,	// CFA
				..BitConverter.GetBytes((ushort)0x100),														// Black level
				..BitConverter.GetBytes((ushort)0x0FFF),													// White level
				..BitConverter.GetBytes(2.3f),																// Red gain
				..BitConverter.GetBytes(1.9f),																// Blue gain
				..BitConverter.GetBytes((ushort)9000),														// Exposure time
				..BitConverter.GetBytes((ushort)FilmTypes.Super8),											// Film type
				0b11,																						// flags: Auto PT level, Auto min steps
				..BitConverter.GetBytes((ushort)0),															// PT level
				..BitConverter.GetBytes((ushort)0),															// Min frame steps
				5,																							// Scan speed
				..BitConverter.GetBytes((ushort)350),														// Stall time
				..BitConverter.GetBytes((ushort)100),														// Stabilization delay
				..BitConverter.GetBytes((ushort)145),														// UV level
				..BitConverter.GetBytes((ushort)0),															// Current frame index
				..BitConverter.GetBytes((ushort)0),															// Path size
				0																							// Prefix size
			];
			File.WriteAllBytes("config.bin", bytes);
		}
		else bytes = File.ReadAllBytes("config.bin");

		ColourButton0.ColourIndex = bytes[0];
		ColourButton1.ColourIndex = bytes[1];
		ColourButton2.ColourIndex = bytes[2];
		ColourButton3.ColourIndex = bytes[3];
		BlackLevel.SetValue(BitConverter.ToUInt16(bytes, 4));
		ushort storedWhiteLevel = BitConverter.ToUInt16(bytes, 6);
		WhiteLevel.SetValue(storedWhiteLevel > 0x0FFF ? (ushort)(storedWhiteLevel >> 4) : storedWhiteLevel);
		RedGain.SetValue(BitConverter.ToSingle(bytes, 8));
		BlueGain.SetValue(BitConverter.ToSingle(bytes, 12));
		ExposureTime.SetValue(BitConverter.ToUInt16(bytes, 16));
		Frame.ExposureTimeMicroseconds = ExposureTime.Value;

		FilmType.SelectedIndex = BitConverter.ToUInt16(bytes, 18);
		AutoPTLevel.IsChecked = (bytes[22] & 0b01) != 0;
		AutoMinSteps.IsChecked = (bytes[22] & 0b10) != 0;
		PTLevel.SetValue(BitConverter.ToUInt16(bytes, 21));
		MinSteps.SetValue(BitConverter.ToUInt16(bytes, 23));
		ScanSpeed.SetValue(bytes[25]);
		StallTime.SetValue(BitConverter.ToUInt16(bytes, 26));
		StabilizationDelay.SetValue(BitConverter.ToUInt16(bytes, 28));
		UVLevel.SetValue(BitConverter.ToUInt16(bytes, 30));

		PhotoIndex.SetValue(BitConverter.ToUInt16(bytes, 32));
		ushort parthSize = BitConverter.ToUInt16(bytes, 34);
		SetSaveDirectory(UTF8.GetString(bytes, 36, parthSize));
		byte prefixSize = bytes[36 + parthSize];
		FilePrefix.Text = UTF8.GetString(bytes, 37 + parthSize, prefixSize);
	}

	private void SaveCurrentConfigs()
	{
		try
		{
			byte[] bytes =
			[
				(byte)Frame.ColorFilterArray.A, (byte)Frame.ColorFilterArray.B, (byte)Frame.ColorFilterArray.C, (byte)Frame.ColorFilterArray.D,
				..BitConverter.GetBytes(Frame.BlackLevel),
				..BitConverter.GetBytes(Frame.WhiteLevel),
				..BitConverter.GetBytes(Frame.RedGain),
				..BitConverter.GetBytes(Frame.BlueGain),
				..BitConverter.GetBytes(ExposureTime.Value),
				..BitConverter.GetBytes((ushort)FilmType.SelectedIndex),
				(byte)(	(AutoPTLevel.IsChecked  == true ? 0b01 : 0) |
						(AutoMinSteps.IsChecked == true ? 0b10 : 0)),
				..BitConverter.GetBytes(PTLevel.Value),
				..BitConverter.GetBytes(MinSteps.Value),
				(byte)ScanSpeed.Value,
				..BitConverter.GetBytes(StallTime.Value),
				..BitConverter.GetBytes(StabilizationDelay.Value),
				..BitConverter.GetBytes(UVLevel.Value),
				..BitConverter.GetBytes(PhotoIndex.Value),
				..BitConverter.GetBytes((ushort)CurrentSaveDirectory.Length),
				..UTF8.GetBytes(CurrentSaveDirectory),
				(byte)CurrentFilePrefix.Length,
				..UTF8.GetBytes(CurrentFilePrefix)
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
		if (ExposureTime.Value == 0)
		{
			Logger.Warning("Exposure time must be greater than zero");
			return;
		}
		Frame.ExposureTimeMicroseconds = ExposureTime.Value;
		SetSetting(TCPCommands.SET_EXPOSURE_TIME, ExposureTime.Value);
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
	private void OnCFAChanged(object sender, RoutedEventArgs e)
	{
		if (ColourButton0 == null || ColourButton1 == null || ColourButton2 == null || ColourButton3 == null) return;
		Frame.ColorFilterArray = ColorFilterArray.FromBrushes(ColourButton0.Colour, ColourButton1.Colour, ColourButton2.Colour, ColourButton3.Colour);
		Logger.Log($"Colour filter array set to {Frame.ColorFilterArray.A}/{Frame.ColorFilterArray.B}/{Frame.ColorFilterArray.C}/{Frame.ColorFilterArray.D}");
	}
	
	private void SetSetting(TCPCommands command, ushort value)
	{
		if (DesignerProperties.GetIsInDesignMode(this)) return;
		((App)Application.Current).ControlStream?.SendAsync([(byte)command, .. BitConverter.GetBytes(value)]);
	}
	private void OnAutoPTLevelChanged(object sender, RoutedEventArgs e)
	{
		if (PTLevelRow == null || PTLevel == null || AutoPTLevel == null) return;
		PTLevelRow.Visibility = AutoPTLevel.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
		ushort ptValue = (ushort)(AutoPTLevel.IsChecked == true ? 0 : PTLevel.Value);
		SetSetting(TCPCommands.SET_PT_LEVEL, ptValue);
		Logger.Log($"PT Level set to {ptValue}");
	}
	private void OnPTLevelChanged(object sender, RoutedEventArgs e)
	{
		if (PTLevel == null) return;
		SetSetting(TCPCommands.SET_PT_LEVEL, PTLevel.Value);
		Logger.Log($"PT level set to {PTLevel.Value}");
	}
	private void OnAutoMinStepsChanged(object sender, RoutedEventArgs e)
	{
		if (MinStepsRow == null || MinSteps == null || AutoMinSteps == null) return;
		MinStepsRow.Visibility = AutoMinSteps.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
		ushort minStepsValue = (ushort)(AutoMinSteps.IsChecked == true ? 0 : MinSteps.Value);
		SetSetting(TCPCommands.SET_MIN_FRAME_STEPS, minStepsValue);
		Logger.Log($"Minimum frame steps set to {minStepsValue}");
	}
	private void OnMinStepsChanged(object sender, RoutedEventArgs e)
	{
		if (MinSteps == null) return;
		SetSetting(TCPCommands.SET_MIN_FRAME_STEPS, MinSteps.Value);
		Logger.Log($"Minimum frame steps set to {MinSteps.Value}");
	}
	private void OnScanSpeedChanged(object sender, RoutedEventArgs e)
	{
		if (ScanSpeed == null) return;
		SetSetting(TCPCommands.SET_SCAN_SPEED, (ushort)ScanSpeed.Value);
		Logger.Log($"Scan speed set to {ScanSpeed.Value}");
	}
	private void OnStallTimeChanged(object sender, RoutedEventArgs e)
	{
		if (StallTime == null) return;
		SetSetting(TCPCommands.SET_STALL_TIME, StallTime.Value);
		Logger.Log($"Stall time set to {StallTime.Value}");
	}
	private void OnStabilizationDelayChanged(object sender, RoutedEventArgs e)
	{
		if (StabilizationDelay == null) return;
		SetSetting(TCPCommands.SET_STABILIZATION_DELAY, StabilizationDelay.Value);
		Logger.Log($"Stabilization delay set to {StabilizationDelay.Value}");
	}
	private void OnUVLevelChanged(object sender, RoutedEventArgs e)
	{
		if (UVLevel == null) return;
		SetSetting(TCPCommands.SET_UV_LEVEL, UVLevel.Value);
		Logger.Log($"UV level set to {UVLevel.Value}");
	}
	private void OnFilmTypeChanged(object sender, RoutedEventArgs e)
	{
		if (FilmType == null) return;
		SetSetting(TCPCommands.SET_FILM_TYPE, (ushort)FilmType.SelectedIndex);
		Logger.Log($"Film type set to {FilmType.SelectionBoxItem}");
	}
	Plotter? plotter = null;
	private void OnPlotterButtonClicked(object sender, RoutedEventArgs e)
	{
		void OnPlotterClosed(object? sender, EventArgs e)
		{
			plotter = null;
			PlotterButton.Content = "View Plotter";
			SetSetting(TCPCommands.SET_PLOTTER_REPORTING, 0);
		}
		if (plotter == null)
		{
			plotter = new();
			plotter.Closed += OnPlotterClosed;
			plotter.Show();
			PlotterButton.Content = "Close Plotter";
			SetSetting(TCPCommands.SET_PLOTTER_REPORTING, 1);
		}
		else plotter.Close();
	}
}