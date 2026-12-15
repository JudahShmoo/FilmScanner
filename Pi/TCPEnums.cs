namespace Pi;
public enum TCPCommands : byte
{
	START_SCAN = 0x01,
	STOP_SCAN = 0x02,
	SET_FILM_TYPE = 0x03,
	SET_PT_LEVEL = 0x04,
	SET_MIN_FRAME_STEPS = 0x05,
	SET_SCAN_SPEED = 0x06,
	SET_STALL_TIME = 0x07,
	SET_UV_LEVEL = 0x08,
    SET_PLOTTER_REPORTING = 0x09,
    REPORT_PLOTTER_INFO_A = 0x0A,
    REPORT_PLOTTER_INFO_B = 0x0B
}
public enum FilmTypes : ushort { Super8, Regular8 }