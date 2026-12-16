using System;
using System.Collections.Generic;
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

namespace FilmScannerPC.Controls;
public class SettingsRow : ContentControl
{
	static SettingsRow()
	{
		DefaultStyleKeyProperty.OverrideMetadata(typeof(SettingsRow), new FrameworkPropertyMetadata(typeof(SettingsRow)));
	}

	public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
		nameof(Label), typeof(string), typeof(SettingsRow), new PropertyMetadata(string.Empty));

	public string Label
	{
		get => (string)GetValue(LabelProperty);
		set => SetValue(LabelProperty, value);
	}

	public object? SettingContent
	{
		get => GetValue(SettingContentProperty);
		set => SetValue(SettingContentProperty, value);

	}
	public static readonly DependencyProperty SettingContentProperty = DependencyProperty.Register(
		nameof(SettingContent), typeof(object), typeof(SettingsRow));
}
