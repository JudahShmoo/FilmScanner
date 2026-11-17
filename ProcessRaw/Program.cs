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
			ColorFilterArray = new ColorFilterArray(ColorEnum.Blue, ColorEnum.Green, ColorEnum.Green, ColorEnum.Red),
			BitsPerSample = 16,
			WhiteLevel = 0xFFFF
		};
	}
}

const string filePath = "../../../../raw_chunk_0.bin";
const string outputPath = "../../../../output.dng";
const int chunkSize = 18580480;

Frame frame = ReadFrames(filePath, chunkSize).First();
File.WriteAllBytes(outputPath, frame.ToDNG());