using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace PC.Controls;

public class NumberBox<T> : UserControl where T : INumber<T>
{
	private TextBox inputBox = null!;
	private RepeatButton upBtn = null!;
	private RepeatButton downBtn = null!;

	public T DefaultValue
	{
		get => (T)GetValue(DefaultValueProperty);
		set => SetValue(DefaultValueProperty, value);
	}
	public T StepAmount
	{
		get => (T)GetValue(StepAmountProperty);
		set => SetValue(StepAmountProperty, value);
	}

	public static readonly DependencyProperty DefaultValueProperty = DependencyProperty.Register(
		nameof(DefaultValue), typeof(T), typeof(NumberBox<T>), new PropertyMetadata(T.Zero));
	public static readonly DependencyProperty StepAmountProperty = DependencyProperty.Register(
		nameof(StepAmount), typeof(T), typeof(NumberBox<T>), new PropertyMetadata(T.One));

	protected void InitializeNumberBox(TextBox inputBox, RepeatButton upBtn, RepeatButton downBtn)
	{
		Debug.WriteLine(DefaultValue);
		inputBox.Text = DefaultValue.ToString(null, CultureInfo.CurrentCulture);
		this.inputBox = inputBox;
		this.upBtn = upBtn;
		this.downBtn = downBtn;
	}

	protected void OnUpClicked(object sender, RoutedEventArgs e)
	{
		var number = ParseInput();
		inputBox.Text = (number + StepAmount).ToString(null, CultureInfo.CurrentCulture);
	}

	protected void OnDownClicked(object sender, RoutedEventArgs e)
	{
		var number = ParseInput();
		inputBox.Text = (number - StepAmount).ToString(null, CultureInfo.CurrentCulture);
	}

	protected void PreviewKeyDownHandler(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Up)
		{
			upBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
			typeof(Button).GetMethod("set_IsPressed", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(upBtn, [true]);
		}
		else if (e.Key == Key.Down)
		{
			downBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
			typeof(Button).GetMethod("set_IsPressed", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(downBtn, [true]);
		}
	}

	protected void PreviewKeyUpHandler(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Up)
			typeof(Button).GetMethod("set_IsPressed", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(upBtn, [false]);
		else if (e.Key == Key.Down)
			typeof(Button).GetMethod("set_IsPressed", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(downBtn, [false]);
	}

	protected void OnTextChanged(object sender, TextChangedEventArgs e)
	{
		var textBox = (TextBox)sender;
		if (textBox.Text.Length > 0 && !T.TryParse(textBox.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out _))
			textBox.Text = DefaultValue.ToString(null, CultureInfo.CurrentCulture);
		textBox.SelectionStart = textBox.Text.Length;
	}

	private T ParseInput()
	{
		return T.TryParse(inputBox.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var number)
			? number
			: DefaultValue;
	}
}

public partial class UIntBox : NumberBox<ushort>
{
	public UIntBox()
	{
		InitializeComponent();
		InitializeNumberBox(inputBox, upBtn, downBtn);
	}
}

public partial class IntBox : NumberBox<short>
{
	public IntBox()
	{
		InitializeComponent();
		InitializeNumberBox(inputBox, upBtn, downBtn);
	}
}

public partial class FloatBox : NumberBox<float>
{
	public FloatBox()
	{
		InitializeComponent();
		InitializeNumberBox(inputBox, upBtn, downBtn);
	}
}
