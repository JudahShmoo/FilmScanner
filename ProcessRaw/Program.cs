using ProcessRaw;

static IEnumerable<Frame> ReadFrames(string path, int chunkSizeBytes)
{
	using FileStream stream = File.OpenRead(path);

	while (stream.Position < stream.Length)
	{
		int size = (int)Math.Min(chunkSizeBytes, stream.Length - stream.Position);
		byte[] chunk = new byte[size];
		stream.ReadExactly(chunk);
		yield return new Frame(chunk)
		{
			ColorFilterArray = new ColorFilterArray(ColorEnum.Red, ColorEnum.Green, ColorEnum.Green, ColorEnum.Blue),
			BitsPerSample = 16,
			BlackLevel = 0x100,
			WhiteLevel = 0xFFFF,

			RedGain = 2.3f,
			BlueGain = 1.9f
		};
	}
}

const string filePath = "../../../../raw_chunk_0.bin";
const int chunkSize = 18580480;


// Exploading the raw file into frames and saving them as DNG files
//int frameIndex = 0;
//foreach (Frame frame in ReadFrames(filePath, chunkSize))
//	File.WriteAllBytes($"frame_{frameIndex++}.dng", frame.ToDNG());

// Create single dng
File.WriteAllBytes("single_frame.dng", ReadFrames(filePath, chunkSize).First().ToDNG());

// Create preview image from the first frame and save it as PNG
Frame firstFrame = ReadFrames(filePath, chunkSize).First();
File.WriteAllBytes("preview.png", firstFrame.ToPng());