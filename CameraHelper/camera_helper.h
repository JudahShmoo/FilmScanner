#pragma once

#include <stdint.h>

#ifdef __cplusplus
#define CAMERA_HELPER_API extern "C"
#else
#define CAMERA_HELPER_API
#endif

struct CameraSessionHandle;

struct CameraDngSettings {
    uint32_t black_level[4];
    uint32_t white_level;
    uint32_t as_shot_neutral[3];
    int32_t color_matrix_numerators[9];
    int32_t color_matrix_denominators[9];
};

CAMERA_HELPER_API CameraSessionHandle* camera_session_create();
CAMERA_HELPER_API void camera_session_destroy(CameraSessionHandle* session);
CAMERA_HELPER_API int camera_session_initialize(CameraSessionHandle* session);
CAMERA_HELPER_API int camera_session_set_dng_settings(
    CameraSessionHandle* session, const CameraDngSettings* settings);
CAMERA_HELPER_API int camera_session_open(CameraSessionHandle* session);
CAMERA_HELPER_API int camera_session_take_photo(CameraSessionHandle* session, int photo_index);
CAMERA_HELPER_API void camera_session_end_file(CameraSessionHandle* session);
CAMERA_HELPER_API void camera_session_close(CameraSessionHandle* session);
