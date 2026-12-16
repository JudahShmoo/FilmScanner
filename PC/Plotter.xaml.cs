using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace FilmScannerPC;

public partial class Plotter : Window
{
	private const double MaximumSignalLevel = 1023.0;
	private const double SampleSpacing = 5.0;
	private static event Action<ushort, ushort>? PlotSampleReceived;
	private readonly Queue<(ushort Signal, ushort Threshold)> samples = new();

	public Plotter()
	{
		InitializeComponent();
		PlotSampleReceived += OnPlotSampleReceived;
		Closed += (_, _) => PlotSampleReceived -= OnPlotSampleReceived;
	}

	public static void PublishSample(ushort signal, ushort threshold) =>
		PlotSampleReceived?.Invoke(signal, threshold);

	private void OnPlotSampleReceived(ushort signal, ushort threshold)
	{
		if (!Dispatcher.CheckAccess())
		{
			Dispatcher.BeginInvoke(new Action(() => OnPlotSampleReceived(signal, threshold)));
			return;
		}

		if (!IsVisible)
			return;

		samples.Enqueue((signal, threshold));
		int maxSamples = Math.Max(2, (int)Math.Ceiling(PlotSurface.ActualWidth / SampleSpacing) + 1);
		while (samples.Count > maxSamples)
			samples.Dequeue();

		SignalValueText.Text = $"PT: {signal}";
		ThresholdValueText.Text = $"Threshold: {threshold}";
		UpdatePlot();
	}

	private void OnPlotSurfaceSizeChanged(object sender, SizeChangedEventArgs e) => UpdatePlot();

	private void UpdatePlot()
	{
		double width = PlotSurface.ActualWidth;
		double height = PlotSurface.ActualHeight;
		if (width <= 0 || height <= 0)
			return;

		int maxSamples = Math.Max(2, (int)Math.Ceiling(width / SampleSpacing) + 1);
		while (samples.Count > maxSamples)
			samples.Dequeue();

		PointCollection signalPoints = [];
        PointCollection thresholdPoints = [];
		(ushort Signal, ushort Threshold)[] sampleArray = [..samples];
		if (sampleArray.Length == 0) return;

		double minLevel = sampleArray.Min(sample => Math.Min(sample.Signal, sample.Threshold));
		double maxLevel = sampleArray.Max(sample => Math.Max(sample.Signal, sample.Threshold));
		double levelRange = Math.Max(1, maxLevel - minLevel);
		double padding = levelRange * 0.05;
		minLevel = Math.Max(0, minLevel - padding);
		maxLevel = Math.Min(MaximumSignalLevel, maxLevel + padding);
		levelRange = Math.Max(1, maxLevel - minLevel);

		for (int i = 0; i < sampleArray.Length; i++)
		{
			double x = width - (sampleArray.Length - 1 - i) * SampleSpacing;
			if (x < 0) continue;

			signalPoints.Add(new Point(x, height * (1 - (sampleArray[i].Signal - minLevel) / levelRange)));
			thresholdPoints.Add(new Point(x, height * (1 - (sampleArray[i].Threshold - minLevel) / levelRange)));
		}

		SignalLine.Points = signalPoints;
		ThresholdLine.Points = thresholdPoints;
	}
}
