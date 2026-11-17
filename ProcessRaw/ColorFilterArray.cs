namespace ProcessRaw;
internal enum ColorEnum
{
	Red = 0,
	Green = 1,
	Blue = 2
}

internal record ColorFilterArray(ColorEnum A, ColorEnum B, ColorEnum C, ColorEnum D)
{
	public uint ToUInt32() => ((uint)A << 24) | ((uint)B << 16) | ((uint)C << 8) | (uint)D;
}