#pragma once

#ifdef __cplusplus
#define CAMERA_HELPER_API extern "C"
#else
#define CAMERA_HELPER_API
#endif

struct CameraSessionHandle;

CAMERA_HELPER_API CameraSessionHandle* camera_session_create();
CAMERA_HELPER_API void camera_session_destroy(CameraSessionHandle* session);
CAMERA_HELPER_API int camera_session_initialize(CameraSessionHandle* session);
CAMERA_HELPER_API int camera_session_open(CameraSessionHandle* session);
CAMERA_HELPER_API int camera_session_take_photo(CameraSessionHandle* session, int photo_index);
CAMERA_HELPER_API void camera_session_close(CameraSessionHandle* session);
