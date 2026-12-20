using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FilmScannerPC;

internal enum ColorEnum
{
	Red = 0,
	Green = 1,
	Blue = 2
}

internal record ColorFilterArray(ColorEnum A, ColorEnum B, ColorEnum C, ColorEnum D)
{
	private static ColorEnum FromBrush(Brush brush) => brush switch
	{
		SolidColorBrush b when b.Color == Colors.Red => ColorEnum.Red,
		SolidColorBrush b when b.Color == Colors.Green => ColorEnum.Green,
		SolidColorBrush b when b.Color == Colors.Blue => ColorEnum.Blue,
		_ => throw new ArgumentOutOfRangeException(nameof(brush), $"Invalid Brush: {brush}")
	};
	public uint ToUInt32() => ((uint)A << 24) | ((uint)B << 16) | ((uint)C << 8) | (uint)D;
	public static ColorFilterArray FromUInt32(uint value)
	{
		ColorEnum A = (ColorEnum)((value >> 24) & 0xFF);
		ColorEnum B = (ColorEnum)((value >> 16) & 0xFF);
		ColorEnum C = (ColorEnum)((value >> 8) & 0xFF);
		ColorEnum D = (ColorEnum)(value & 0xFF);
		return new ColorFilterArray(A, B, C, D);
	}
	public static ColorFilterArray FromBrushes(Brush a, Brush b, Brush c, Brush d) => new(
		FromBrush(a),
		FromBrush(b),
		FromBrush(c),
		FromBrush(d)
	);
	public (ushort red, ushort green, ushort blue) ToRgb(ushort c0, ushort c1, ushort c2, ushort c3)
	{
		uint r = 0, g = 0, b = 0;
		byte rCount = 0, gCount = 0, bCount = 0;
		foreach ((ColorEnum color, ushort value) in new[] { (A, c0), (B, c1), (C, c2), (D, c3) })
		{
			switch (color)
			{
				case ColorEnum.Red: r += value; rCount++; break;
				case ColorEnum.Green: g += value; gCount++; break;
				case ColorEnum.Blue: b += value; bCount++; break;
			}
		}
		rCount = rCount == 0 ? (byte)1 : rCount;
		gCount = gCount == 0 ? (byte)1 : gCount;
		bCount = bCount == 0 ? (byte)1 : bCount;
		return ((ushort)(r / rCount), (ushort)(g / gCount), (ushort)(b / bCount));
	}
}

internal class Frame
{
	private readonly byte[] content;
	public Frame(byte[] rawContent)
	{
		if (rawContent.Length != 18580480)
		{
			Logger.Error($"Invalid capture frame size: expected 18580480 bytes, got {rawContent.Length}");
			throw new ArgumentException($"Expected raw content length of 18580480 bytes, but got {rawContent.Length} bytes.");
		}

		ushort[] pixels = DecodeCapture12Bit(RemoveRowPadding(rawContent));
		content = EncodeDng12Bit(pixels);
	}

	private static readonly Lazy<byte[]> headerTemplate = new(LoadHeaderTemplate);

	private static byte[] LoadHeaderTemplate()
	{
		using Stream stream = typeof(Frame).Assembly
			.GetManifestResourceStream("FilmScannerPC.headerTemplate.bin")
			?? throw new InvalidOperationException("Embedded headerTemplate.bin resource was not found.");
		using MemoryStream output = new();
		stream.CopyTo(output);
		Logger.Success("DNG header template loaded");
		return output.ToArray();
	}

	private static ushort[] DecodeCapture12Bit(byte[] data)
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

	private static byte[] EncodeDng12Bit(ushort[] pixels)
	{
		if (pixels.Length % 2 != 0)
			throw new ArgumentException("12-bit DNG packing requires an even number of pixels.", nameof(pixels));

		byte[] result = new byte[pixels.Length / 2 * 3];
		int output = 0;

		for (int i = 0; i < pixels.Length; i += 2)
		{
			ushort pixel0 = (ushort)(pixels[i] & 0x0FFF);
			ushort pixel1 = (ushort)(pixels[i + 1] & 0x0FFF);

			result[output++] = (byte)(pixel0 >> 4);
			result[output++] = (byte)(((pixel0 & 0x0F) << 4) | (pixel1 >> 8));
			result[output++] = (byte)pixel1;
		}

		return result;
	}

	private static ushort[] DecodeDng12Bit(byte[] data)
	{
		if (data.Length % 3 != 0)
			throw new ArgumentException("Packed 12-bit DNG content length must be divisible by 3.", nameof(data));

		ushort[] result = new ushort[data.Length / 3 * 2];
		int output = 0;

		for (int i = 0; i < data.Length; i += 3)
		{
			byte b0 = data[i];
			byte b1 = data[i + 1];
			byte b2 = data[i + 2];

			result[output++] = (ushort)((b0 << 4) | (b1 >> 4));
			result[output++] = (ushort)(((b1 & 0x0F) << 8) | b2);
		}

		return result;
	}

	private static byte[] RemoveRowPadding(byte[] frame, int height = 3040, int stride = 6112, int usefulBytesPerRow = 6084)
	{
		byte[] result = new byte[height * usefulBytesPerRow];
		for (int row = 0; row < height; row++)
			Buffer.BlockCopy(frame, row * stride, result, row * usefulBytesPerRow, usefulBytesPerRow);
		return result;
	}

	public static ColorFilterArray ColorFilterArray { get; set; } = new ColorFilterArray(ColorEnum.Red, ColorEnum.Green, ColorEnum.Green, ColorEnum.Blue);
	public static ushort ExposureTimeMicroseconds { get; set; } = 9000;
	public static ushort WhiteLevel { get; set; }
	public static ushort BlackLevel { get; set; }
	public static float RedGain { get; set; }
	public static float BlueGain { get; set; }

	private byte[] BuildHeader()
	{
		byte[] template = headerTemplate.Value;
		byte[] output = new byte[template.Length];
		Buffer.BlockCopy(template, 0, output, 0, template.Length);
		const int scale = 10000;

		// colour gains
		BitConverter.GetBytes((int)(scale / RedGain)).CopyTo(output, 0x292); // red numerator
		BitConverter.GetBytes(scale).CopyTo(output, 0x29A); // green numerator
		BitConverter.GetBytes((int)(scale / BlueGain)).CopyTo(output, 0x2A2); // blue numerator
		BitConverter.GetBytes(scale).CopyTo(output, 0x296); // red denominator
		BitConverter.GetBytes(scale).CopyTo(output, 0x29E); // green denominator
		BitConverter.GetBytes(scale).CopyTo(output, 0x2A6); // blue denominator

		// black level
		BitConverter.GetBytes(BlackLevel).CopyTo(output, 0x1B2);
		BitConverter.GetBytes(BlackLevel).CopyTo(output, 0x1B4);
		BitConverter.GetBytes(BlackLevel).CopyTo(output, 0x1B6);
		BitConverter.GetBytes(BlackLevel).CopyTo(output, 0x1B8);

		// white level
		BitConverter.GetBytes(WhiteLevel).CopyTo(output, 0x11A);

		// exposure time, stored in seconds as a rational
		BitConverter.GetBytes((uint)ExposureTimeMicroseconds).CopyTo(output, 0x1AA);
		BitConverter.GetBytes(1_000_000u).CopyTo(output, 0x1AE);

		// content length
		BitConverter.GetBytes(content.Length).CopyTo(output, 0x96);

		// cfa pattern
		BitConverter.GetBytes(ColorFilterArray.ToUInt32()).CopyTo(output, 0xC6);

		// bits per sample
		BitConverter.GetBytes((ushort)12).CopyTo(output, 0x36);

		return output;
	}

	public byte[] ToDNG()
	{
		try
		{
			byte[] template = headerTemplate.Value;
			byte[] output = new byte[template.Length + content.Length];
			Buffer.BlockCopy(BuildHeader(), 0, output, 0, template.Length);
			Buffer.BlockCopy(content, 0, output, template.Length, content.Length);
			Logger.Success($"DNG created ({output.Length} bytes)");
			return output;
		}
		catch (Exception ex)
		{
			Logger.Error($"Could not create DNG: {ex.GetType().Name}: {ex.Message}");
			throw;
		}
	}

	public WriteableBitmap ToBitmap()
	{
		const int rawWidth = 4056;
		const int rawHeight = 3040;

		const int previewWidth = rawWidth / 2;
		const int previewHeight = rawHeight / 2;

		ushort[] pixels = DecodeDng12Bit(content);
		byte[] pixelsRgb = new byte[previewWidth * previewHeight * 4];
		float scale = (255f / (WhiteLevel - BlackLevel)) * 4f;

		for (int y = 0; y < rawHeight; y += 2)
		{
			int previewY = y / 2;

			for (int x = 0; x < rawWidth; x += 2)
			{
				int previewX = x / 2;

				(ushort r, ushort g, ushort b) = ColorFilterArray.ToRgb(
					pixels[(y + 1) * rawWidth + x + 1],
					pixels[y * rawWidth + x + 1],
					pixels[(y + 1) * rawWidth + x],
					pixels[y * rawWidth + x]
				);

				int pixelOffset = (previewY * previewWidth + previewX) * 4;
				pixelsRgb[pixelOffset] = (byte)Math.Clamp((int)((b - BlackLevel) * scale * BlueGain), 0, 255);
				pixelsRgb[pixelOffset + 1] = (byte)Math.Clamp((int)((g - BlackLevel) * scale * 1.0f), 0, 255);
				pixelsRgb[pixelOffset + 2] = (byte)Math.Clamp((int)((r - BlackLevel) * scale * RedGain), 0, 255);
				pixelsRgb[pixelOffset + 3] = 255;
			}
		}

		WriteableBitmap image = new(previewWidth, previewHeight, 96, 96, PixelFormats.Bgra32, null);
		image.WritePixels(
			new Int32Rect(0, 0, previewWidth, previewHeight),
			pixelsRgb,
			previewWidth * 4,
			0);

		image.Freeze();
		return image;
	}
}