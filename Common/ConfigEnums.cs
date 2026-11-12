namespace Common;

public enum FilmType { Super8, Regular8 }
public enum AutoStopMode { NoFilmLeft, ZeroFramesLeft }
public enum CameraResolutions { R1024x768, R640x480 } // Add more resolutions
public enum FileTypes { JPEG, PNG, DNG }
public enum ScanState { IDLE, SCANNING, FAST_FORWARD, REWIND }