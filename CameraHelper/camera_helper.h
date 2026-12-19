#pragma once

#include <stdint.h>

#ifdef __cplusplus
#define CAMERA_HELPER_API extern "C"
#else
#define CAMERA_HELPER_API
#endif

struct CameraSessionHandle;

typedef void (*FrameCallback)(const uint8_t* data, int size, int width, int height);

CAMERA_HELPER_API CameraSessionHandle* camera_session_create();
CAMERA_HELPER_API void camera_session_destroy(CameraSessionHandle* session);
CAMERA_HELPER_API int camera_session_initialize(CameraSessionHandle* session);
CAMERA_HELPER_API int camera_session_open(CameraSessionHandle* session);
CAMERA_HELPER_API int camera_session_set_callback(CameraSessionHandle* session, FrameCallback callback);
CAMERA_HELPER_API int camera_session_capture_frame(CameraSessionHandle* session);
CAMERA_HELPER_API int camera_session_set_exposure_time(CameraSessionHandle* session, uint16_t exposure_time_us);
CAMERA_HELPER_API void camera_session_close(CameraSessionHandle* session);