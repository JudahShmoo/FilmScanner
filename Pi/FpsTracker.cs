using System.Diagnostics;
namespace FilmScannerPi;
internal class FpsTracker
{
	private readonly Stopwatch stopwatch = new();
	private readonly Queue<long> frameTimesMs = new();

	public void FrameCaptured()
	{
		if (!stopwatch.IsRunning)
		{
			stopwatch.Start();
			return;
		}
		stopwatch.Stop();
		frameTimesMs.Enqueue(stopwatch.ElapsedMilliseconds);
		stopwatch.Reset();
		stopwatch.Start();
		while (frameTimesMs.Count > 10)
			frameTimesMs.Dequeue();
	}

	public double Fps => frameTimesMs.Count == 0 ? 0 : 1000.0 / frameTimesMs.Average();

	public void Reset()
	{
		stopwatch.Reset();
		frameTimesMs.Clear();
	}
}