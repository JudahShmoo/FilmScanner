static void Write16BitDng(string templatePath, string outputPath, byte[] unpacked16Bit)
{
    byte[] template = File.ReadAllBytes(templatePath);

    // Patch CFA pattern.
    template[0x00C6] = 2;
    template[0x00C7] = 1;
    template[0x00C8] = 1;
    template[0x00C9] = 0;


    // BitsPerSample = 16
    template[0x36] = 16;
    template[0x37] = 0;

    // WhiteLevel = 65535
    template[0x11A] = 0xFF;
    template[0x11B] = 0xFF;

    // StripByteCounts
    BitConverter.GetBytes(unpacked16Bit.Length)
        .CopyTo(template, 0x96);

    const int imageOffset = 736;

    byte[] output =  new byte[imageOffset + unpacked16Bit.Length];

    // Copy metadata/header
    Buffer.BlockCopy(template, 0, output, 0, imageOffset);

    // Copy image payload
    Buffer.BlockCopy(unpacked16Bit, 0, output, imageOffset, unpacked16Bit.Length);

    File.WriteAllBytes(outputPath, output);
}
static ushort[] Decode12Bit(byte[] data)
{
    ushort[] result = new ushort[data.Length / 3 * 2];

    int output = 0;

    for (int i = 0; i + 2 < data.Length; i += 3)
    {
        byte b0 = data[i];
        byte b1 = data[i + 1];
        byte b2 = data[i + 2];

        result[output++] = (ushort)((b0 << 4) | (b2 & 0x0F));
        result[output++] = (ushort)((b1 << 4) | (b2 >> 4));
    }

    return result;
}
static IEnumerable<byte[]> ReadFrames(string path, int chunkSizeBytes)
{
    using FileStream stream = File.OpenRead(path);

    while (stream.Position < stream.Length)
    {
        int size = (int)Math.Min(chunkSizeBytes, stream.Length - stream.Position);
        byte[] chunk = new byte[size];
        stream.ReadExactly(chunk);
        yield return chunk;
    }
}
static byte[] RemoveRowPadding(byte[] frame, int height = 3040, int stride = 6112, int usefulBytesPerRow = 6084)
{
    byte[] result = new byte[height * usefulBytesPerRow];
    for (int row = 0; row < height; row++)
        Buffer.BlockCopy(frame, row * stride, result, row * usefulBytesPerRow, usefulBytesPerRow);
    return result;
}

const string filePath = "../../../../raw_chunk_0.bin";
const int chunkSize = 18580480;
byte[] raw = ReadFrames(filePath, chunkSize).First();
byte[] frame = RemoveRowPadding(raw);
ushort[] pixels = Decode12Bit(frame);
byte[] unpacked = new byte[pixels.Length * 2];
Buffer.BlockCopy(pixels, 0, unpacked, 0, unpacked.Length);
Write16BitDng("../../../../reference.dng", "../../../../unpacked.dng", unpacked);