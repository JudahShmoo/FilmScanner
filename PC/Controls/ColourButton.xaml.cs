using System;
using System.Collections.Generic;
using System.ComponentModel;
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
public partial class ColourButton : UserControl
{
	private static SolidColorBrush ToBrush(ColorEnum color) => color switch
	{
		ColorEnum.Red => Brushes.Red,
		ColorEnum.Green => Brushes.Green,
		ColorEnum.Blue => Brushes.Blue,
		_ => throw new ArgumentOutOfRangeException(nameof(color), $"Invalid ColorEnum value: {color}")
	};
	public event RoutedEventHandler? ColourChanged;
	public ColourButton()
	{
		InitializeComponent();
		UpdateColour();
	}
	public int ColourIndex
	{
		get => (int)GetValue(ColourIndexProperty);
		set => SetValue(ColourIndexProperty, value);
	}

	public static readonly DependencyProperty ColourIndexProperty = DependencyProperty.Register(
		nameof(ColourIndex), typeof(int), typeof(ColourButton), new PropertyMetadata(0, OnColourIndexChanged));

	public Brush Colour
	{
		get => (Brush)GetValue(ColourProperty);
		private set => SetValue(ColourPropertyKey, value);
	}

	private static readonly DependencyPropertyKey ColourPropertyKey = DependencyProperty.RegisterReadOnly(
		nameof(Colour), typeof(Brush), typeof(ColourButton), new PropertyMetadata(Brushes.Red));

	public static readonly DependencyProperty ColourProperty =
		ColourPropertyKey.DependencyProperty;

	private static void OnColourIndexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
		((ColourButton)d).UpdateColour();

	private void UpdateColour()
	{
		Colour = ToBrush((ColorEnum)ColourIndex);
		ColourChanged?.Invoke(this, new RoutedEventArgs());
	}

	private void OnColourButtonClicked(object sender, RoutedEventArgs e)
	{
		ColourIndex = (ColourIndex + 1) % 3;
	}
}
