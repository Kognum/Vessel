#pragma once

#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

#if defined(_WIN32)
    #if defined(EFFEKSEER_C_EXPORTS)
        #define EFFEKSEER_C_API __declspec(dllexport)
    #else
        #define EFFEKSEER_C_API __declspec(dllimport)
    #endif
#else
    #define EFFEKSEER_C_API __attribute__((visibility("default")))
#endif

#ifdef __cplusplus
extern "C" {
#endif

/* Opaque handles */
typedef struct EfkManager* EfkManagerHandle;
typedef struct EfkSetting* EfkSettingHandle;
typedef struct EfkEffect* EfkEffectHandle;
typedef struct EfkEffectNode* EfkEffectNodeHandle;
typedef struct EfkRenderer* EfkRendererHandle;
typedef struct EfkFileInterface* EfkFileInterfaceHandle;
typedef struct EfkEffectLoader* EfkEffectLoaderHandle;
typedef struct EfkTextureLoader* EfkTextureLoaderHandle;
typedef struct EfkModelLoader* EfkModelLoaderHandle;
typedef struct EfkMaterialLoader* EfkMaterialLoaderHandle;
typedef struct EfkCurveLoader* EfkCurveLoaderHandle;
typedef struct EfkVectorFieldLoader* EfkVectorFieldLoaderHandle;
typedef struct EfkSoundLoader* EfkSoundLoaderHandle;
typedef struct EfkSoundPlayer* EfkSoundPlayerHandle;
typedef struct EfkTexture* EfkTextureHandle;
typedef struct EfkModel* EfkModelHandle;
typedef struct EfkMaterial* EfkMaterialHandle;
typedef struct EfkMaterialFile* EfkMaterialFileHandle;
typedef struct EfkCurve* EfkCurveHandle;
typedef struct EfkVectorField* EfkVectorFieldHandle;
typedef struct EfkSoundData* EfkSoundDataHandle;

/* POD math and value types */
typedef struct EfkVector2f {
    float x;
    float y;
} EfkVector2f;

typedef struct EfkVector3f {
    float x;
    float y;
    float z;
} EfkVector3f;

typedef struct EfkVector4f {
    float x;
    float y;
    float z;
    float w;
} EfkVector4f;

typedef struct EfkColor {
    uint8_t r;
    uint8_t g;
    uint8_t b;
    uint8_t a;
} EfkColor;

typedef struct EfkRectF {
    float x;
    float y;
    float width;
    float height;
} EfkRectF;

typedef struct EfkMatrix43 {
    float values[4][3];
} EfkMatrix43;

typedef struct EfkMatrix44 {
    float values[4][4];
} EfkMatrix44;

/* Vertex layouts matching EffekseerRendererCommon and Effekseer::Model::Vertex */
typedef struct EfkSimpleVertex {
    EfkVector3f pos;
    EfkColor col;
    float uv[2];
} EfkSimpleVertex;

typedef struct EfkLightingVertex {
    EfkVector3f pos;
    EfkColor col;
    EfkColor normal;
    EfkColor tangent;
    float uv1[2];
    float uv2[2];
} EfkLightingVertex;

typedef struct EfkAdvancedSimpleVertex {
    EfkVector3f pos;
    EfkColor col;
    float uv[2];
    float alpha_uv[2];
    float uv_distortion_uv[2];
    float blend_uv[2];
    float blend_alpha_uv[2];
    float blend_uv_distortion_uv[2];
    float flipbook_index_and_next_rate;
    float alpha_threshold;
} EfkAdvancedSimpleVertex;

typedef struct EfkAdvancedLightingVertex {
    EfkVector3f pos;
    EfkColor col;
    EfkColor normal;
    EfkColor tangent;
    float uv1[2];
    float uv2[2];
    float alpha_uv[2];
    float uv_distortion_uv[2];
    float blend_uv[2];
    float blend_alpha_uv[2];
    float blend_uv_distortion_uv[2];
    float flipbook_index_and_next_rate;
    float alpha_threshold;
} EfkAdvancedLightingVertex;

typedef struct EfkDynamicVertex {
    EfkVector3f pos;
    EfkColor col;
    EfkColor normal;
    EfkColor tangent;
    float uv1[2];
    float uv2[2];
    float particle_times[2];
} EfkDynamicVertex;

typedef struct EfkModelVertex {
    EfkVector3f position;
    EfkVector3f normal;
    EfkVector3f binormal;
    EfkVector3f tangent;
    EfkVector2f uv1;
    EfkVector2f uv2;
    EfkColor vcolor;
} EfkModelVertex;

typedef struct EfkModelFace {
    int32_t indexes[3];
} EfkModelFace;

/* Parameter structs */
typedef struct EfkUpdateParameter {
    float delta_frame;
    float update_interval;
    uint8_t sync_update;
} EfkUpdateParameter;

typedef struct EfkDrawParameter {
    EfkMatrix44 view_projection_matrix;
    EfkMatrix44 rendering_coordinate_matrix;
    float z_near;
    float z_far;
    EfkVector3f camera_position;
    EfkVector3f camera_front_direction;
    int32_t camera_culling_mask;
    uint8_t is_sorting_effects_enabled;
} EfkDrawParameter;

typedef struct EfkDrawTime {
    int32_t worker_thread_wait;
    int32_t mutex_lock;
    int32_t culling;
    int32_t sorting;
    int32_t draw_sets;
    int32_t gpu_particles;
    int32_t total;
} EfkDrawTime;

typedef struct EfkLayerParameter {
    EfkVector3f viewer_position;
    float distance_bias;
} EfkLayerParameter;

typedef struct EfkEffectFlipParameter {
    uint8_t flip_x;
    uint8_t flip_y;
    uint8_t flip_z;
} EfkEffectFlipParameter;

typedef struct EfkExternalModel {
    EfkModelHandle model;
    EfkMatrix43 transform;
} EfkExternalModel;

typedef struct EfkPlayParameter {
    EfkEffectHandle effect;
    EfkVector3f position;
    EfkVector3f rotation;
    EfkVector3f scale;
    int32_t start_frame;
    const EfkExternalModel* external_models;
    int32_t external_model_count;
    EfkEffectFlipParameter flip;
} EfkPlayParameter;

typedef struct EfkEffectTerm {
    int32_t term_min;
    int32_t term_max;
} EfkEffectTerm;

typedef struct EfkDepthReconstructionParameter {
    float depth_buffer_scale;
    float depth_buffer_offset;
    float projection_matrix_33;
    float projection_matrix_34;
    float projection_matrix_43;
    float projection_matrix_44;
} EfkDepthReconstructionParameter;

typedef struct EfkTextureParameter {
    uint32_t usage;
    int32_t format;
    int32_t dimension;
    int32_t size[3];
    int32_t mip_level_count;
    int32_t sample_count;
} EfkTextureParameter;

typedef struct EfkMaterialCreateInfo {
    uintptr_t user_handle;
    int32_t shading_model;
    uint8_t is_simple_vertex;
    uint8_t is_refraction_required;
    int32_t custom_data1;
    int32_t custom_data2;
    int32_t texture_count;
    int32_t uniform_count;
    int32_t texture_wrap_types[6];
} EfkMaterialCreateInfo;

typedef struct EfkDrawState {
    int32_t shader_type;
    int32_t alpha_blend;
    int32_t culling_type;
    int32_t render_mode;
    uint8_t depth_test;
    uint8_t depth_write;
    uint8_t is_refraction_pass;
    uintptr_t material_user_handle;
    int32_t texture_count;
    uintptr_t textures[8];
    int32_t texture_filters[8];
    int32_t texture_wraps[8];
    int32_t custom_data1_count;
    int32_t custom_data2_count;
} EfkDrawState;

typedef struct EfkSoundInstanceParameter {
    EfkSoundDataHandle data;
    float volume;
    float pan;
    float pitch;
    uint8_t mode_3d;
    EfkVector3f position;
    float distance;
    void* user_data;
} EfkSoundInstanceParameter;

/* Shared callback helpers */
typedef void (*EfkBytesCallback)(void* ctx, const uint8_t* data, size_t length);
typedef void (*EfkLogCallback)(void* user_data, int32_t log_type, const char* message);
typedef uint8_t (*EfkCollisionCallback)(void* user_data, EfkVector3f start, EfkVector3f end, EfkVector3f* out_pos, EfkVector3f* out_normal);
typedef void (*EfkEffectRemovingCallback)(void* user_data, int32_t handle, uint8_t is_removing_manager);

/* Renderer callbacks */
typedef struct EfkRendererCallbacks {
    void* user_data;
    uint8_t (*on_begin_rendering)(void* user_data);
    uint8_t (*on_end_rendering)(void* user_data);
    void (*on_draw_sprites)(
        void* user_data,
        const EfkDrawState* state,
        const uint8_t* vertex_data,
        int32_t vertex_count,
        int32_t vertex_stride,
        const uint8_t* vs_constant_buffer,
        int32_t vs_constant_buffer_size,
        const uint8_t* ps_constant_buffer,
        int32_t ps_constant_buffer_size);
    void (*on_draw_model)(
        void* user_data,
        const EfkDrawState* state,
        uintptr_t vertex_buffer_id,
        const uint8_t* vertex_data,
        int32_t vertex_data_size,
        int32_t vertex_count,
        int32_t vertex_stride,
        uintptr_t index_buffer_id,
        const uint8_t* index_data,
        int32_t index_data_size,
        int32_t index_count,
        int32_t index_stride,
        int32_t instance_count,
        const uint8_t* vs_constant_buffer,
        int32_t vs_constant_buffer_size,
        const uint8_t* ps_constant_buffer,
        int32_t ps_constant_buffer_size);
    uintptr_t (*on_create_texture)(void* user_data, const EfkTextureParameter* param, const uint8_t* initial_data, size_t initial_data_size);
    void (*on_release_texture)(void* user_data, uintptr_t texture_handle);
    void (*on_release_buffer)(void* user_data, uintptr_t buffer_id, uint8_t is_index_buffer);
    uint8_t (*on_distorting)(void* user_data);
    void (*on_reset_render_state)(void* user_data);
} EfkRendererCallbacks;

/* FileInterface callbacks */
typedef struct EfkFileInterfaceCallbacks {
    void* user_data;
    uintptr_t (*open_read)(void* user_data, const char* path);
    uintptr_t (*try_open_read)(void* user_data, const char* path);
    void (*close_read)(void* user_data, uintptr_t reader);
    size_t (*read)(void* user_data, uintptr_t reader, void* buffer, size_t size);
    void (*seek_read)(void* user_data, uintptr_t reader, int32_t position);
    int32_t (*get_position_read)(void* user_data, uintptr_t reader);
    size_t (*get_length_read)(void* user_data, uintptr_t reader);
} EfkFileInterfaceCallbacks;

/* Loader callbacks */
typedef struct EfkEffectLoaderCallbacks {
    void* user_data;
    uint8_t (*load)(void* user_data, const char* path, EfkBytesCallback set_bytes, void* ctx);
} EfkEffectLoaderCallbacks;

typedef struct EfkTextureLoaderCallbacks {
    void* user_data;
    EfkTextureHandle (*load_path)(void* user_data, const char* path, int32_t texture_type);
    EfkTextureHandle (*load_memory)(void* user_data, const void* data, int32_t size, int32_t texture_type, uint8_t is_mipmap_enabled);
    void (*unload)(void* user_data, EfkTextureHandle texture);
} EfkTextureLoaderCallbacks;

typedef struct EfkModelLoaderCallbacks {
    void* user_data;
    EfkModelHandle (*load_path)(void* user_data, const char* path);
    EfkModelHandle (*load_memory)(void* user_data, const void* data, int32_t size);
    void (*unload)(void* user_data, EfkModelHandle model);
} EfkModelLoaderCallbacks;

typedef struct EfkMaterialLoaderCallbacks {
    void* user_data;
    EfkMaterialHandle (*load_path)(void* user_data, const char* path);
    EfkMaterialHandle (*load_memory)(void* user_data, const void* data, int32_t size, int32_t file_type);
    void (*unload)(void* user_data, EfkMaterialHandle material);
} EfkMaterialLoaderCallbacks;

typedef struct EfkCurveLoaderCallbacks {
    void* user_data;
    EfkCurveHandle (*load_path)(void* user_data, const char* path);
    EfkCurveHandle (*load_memory)(void* user_data, const void* data, int32_t size);
    void (*unload)(void* user_data, EfkCurveHandle curve);
} EfkCurveLoaderCallbacks;

typedef struct EfkVectorFieldLoaderCallbacks {
    void* user_data;
    EfkVectorFieldHandle (*load_path)(void* user_data, const char* path);
    EfkVectorFieldHandle (*load_memory)(void* user_data, const void* data, int32_t size);
    void (*unload)(void* user_data, EfkVectorFieldHandle vector_field);
} EfkVectorFieldLoaderCallbacks;

typedef struct EfkSoundLoaderCallbacks {
    void* user_data;
    EfkSoundDataHandle (*load_path)(void* user_data, const char* path);
    EfkSoundDataHandle (*load_memory)(void* user_data, const void* data, int32_t size);
    void (*unload)(void* user_data, EfkSoundDataHandle sound_data);
} EfkSoundLoaderCallbacks;

/* SoundPlayer callbacks */
typedef struct EfkSoundPlayerCallbacks {
    void* user_data;
    uintptr_t (*play)(void* user_data, uintptr_t tag, const EfkSoundInstanceParameter* parameter);
    void (*stop)(void* user_data, uintptr_t handle, uintptr_t tag);
    void (*pause)(void* user_data, uintptr_t handle, uintptr_t tag, uint8_t pause);
    uint8_t (*check_playing)(void* user_data, uintptr_t handle, uintptr_t tag);
    void (*stop_tag)(void* user_data, uintptr_t tag);
    void (*pause_tag)(void* user_data, uintptr_t tag, uint8_t pause);
    uint8_t (*check_playing_tag)(void* user_data, uintptr_t tag);
    void (*stop_all)(void* user_data);
} EfkSoundPlayerCallbacks;

/* Memory & Logging */
EFFEKSEER_C_API void efk_free_string(char* str);
EFFEKSEER_C_API int32_t efk_get_model_instance_count(void);
EFFEKSEER_C_API void efk_set_logger(EfkLogCallback callback, void* user_data);
EFFEKSEER_C_API void efk_clear_logger(void);
EFFEKSEER_C_API void efk_log(int32_t log_type, const char* message);

/* Setting */
EFFEKSEER_C_API EfkSettingHandle efk_setting_create(void);
EFFEKSEER_C_API void efk_setting_release(EfkSettingHandle setting);
EFFEKSEER_C_API int32_t efk_setting_get_coordinate_system(EfkSettingHandle setting);
EFFEKSEER_C_API void efk_setting_set_coordinate_system(EfkSettingHandle setting, int32_t coordinate_system);
EFFEKSEER_C_API void efk_setting_set_is_file_cache_enabled(EfkSettingHandle setting, bool enabled);
EFFEKSEER_C_API void efk_setting_set_effect_loader(EfkSettingHandle setting, EfkEffectLoaderHandle loader);
EFFEKSEER_C_API void efk_setting_set_texture_loader(EfkSettingHandle setting, EfkTextureLoaderHandle loader);
EFFEKSEER_C_API void efk_setting_set_model_loader(EfkSettingHandle setting, EfkModelLoaderHandle loader);
EFFEKSEER_C_API void efk_setting_set_material_loader(EfkSettingHandle setting, EfkMaterialLoaderHandle loader);
EFFEKSEER_C_API void efk_setting_set_sound_loader(EfkSettingHandle setting, EfkSoundLoaderHandle loader);
EFFEKSEER_C_API void efk_setting_set_curve_loader(EfkSettingHandle setting, EfkCurveLoaderHandle loader);
EFFEKSEER_C_API void efk_setting_set_vector_field_loader(EfkSettingHandle setting, EfkVectorFieldLoaderHandle loader);

/* Manager */
EFFEKSEER_C_API EfkManagerHandle efk_manager_create(int32_t instance_max, bool auto_flip);
EFFEKSEER_C_API void efk_manager_release(EfkManagerHandle manager);
EFFEKSEER_C_API void efk_manager_launch_worker_threads(EfkManagerHandle manager, uint32_t thread_count);

EFFEKSEER_C_API int32_t efk_manager_get_coordinate_system(EfkManagerHandle manager);
EFFEKSEER_C_API void efk_manager_set_coordinate_system(EfkManagerHandle manager, int32_t coordinate_system);
EFFEKSEER_C_API int32_t efk_manager_get_coordinate_system_mode(EfkManagerHandle manager);
EFFEKSEER_C_API void efk_manager_set_coordinate_system_mode(EfkManagerHandle manager, int32_t mode);
EFFEKSEER_C_API EfkMatrix44 efk_manager_get_coordinate_system_transform(EfkManagerHandle manager);
EFFEKSEER_C_API bool efk_manager_set_coordinate_system_transform(EfkManagerHandle manager, const EfkMatrix44* to_external);

EFFEKSEER_C_API EfkSettingHandle efk_manager_get_setting(EfkManagerHandle manager);
EFFEKSEER_C_API void efk_manager_set_setting(EfkManagerHandle manager, EfkSettingHandle setting);

EFFEKSEER_C_API void efk_manager_set_effect_loader(EfkManagerHandle manager, EfkEffectLoaderHandle loader);
EFFEKSEER_C_API void efk_manager_set_texture_loader(EfkManagerHandle manager, EfkTextureLoaderHandle loader);
EFFEKSEER_C_API void efk_manager_set_model_loader(EfkManagerHandle manager, EfkModelLoaderHandle loader);
EFFEKSEER_C_API void efk_manager_set_material_loader(EfkManagerHandle manager, EfkMaterialLoaderHandle loader);
EFFEKSEER_C_API void efk_manager_set_curve_loader(EfkManagerHandle manager, EfkCurveLoaderHandle loader);
EFFEKSEER_C_API void efk_manager_set_sound_loader(EfkManagerHandle manager, EfkSoundLoaderHandle loader);
EFFEKSEER_C_API void efk_manager_set_sound_player(EfkManagerHandle manager, EfkSoundPlayerHandle player);

EFFEKSEER_C_API void efk_manager_set_collision_callback(EfkManagerHandle manager, EfkCollisionCallback callback, void* user_data);
EFFEKSEER_C_API void efk_manager_set_removing_callback(EfkManagerHandle manager, int32_t handle, EfkEffectRemovingCallback callback, void* user_data);

EFFEKSEER_C_API int32_t efk_manager_play(EfkManagerHandle manager, EfkEffectHandle effect, EfkVector3f position, int32_t start_frame);
EFFEKSEER_C_API int32_t efk_manager_play_ex(EfkManagerHandle manager, const EfkPlayParameter* parameter);

EFFEKSEER_C_API void efk_manager_stop_effect(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API void efk_manager_stop_all_effects(EfkManagerHandle manager);
EFFEKSEER_C_API void efk_manager_stop_root(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API void efk_manager_stop_root_effect(EfkManagerHandle manager, EfkEffectHandle effect);

EFFEKSEER_C_API bool efk_manager_exists(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API EfkEffectHandle efk_manager_get_effect(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API int32_t efk_manager_get_instance_count(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API int32_t efk_manager_get_total_instance_count(EfkManagerHandle manager);
EFFEKSEER_C_API int32_t efk_manager_get_rest_instances_count(EfkManagerHandle manager);
EFFEKSEER_C_API int32_t efk_manager_get_current_lod(EfkManagerHandle manager, int32_t handle);

EFFEKSEER_C_API EfkLayerParameter efk_manager_get_layer_parameter(EfkManagerHandle manager, int32_t layer);
EFFEKSEER_C_API void efk_manager_set_layer_parameter(EfkManagerHandle manager, int32_t layer, const EfkLayerParameter* param);

EFFEKSEER_C_API EfkMatrix43 efk_manager_get_matrix(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API void efk_manager_set_matrix(EfkManagerHandle manager, int32_t handle, const EfkMatrix43* mat);
EFFEKSEER_C_API EfkMatrix43 efk_manager_get_base_matrix(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API void efk_manager_set_base_matrix(EfkManagerHandle manager, int32_t handle, const EfkMatrix43* mat);

EFFEKSEER_C_API EfkVector3f efk_manager_get_location(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API void efk_manager_set_location(EfkManagerHandle manager, int32_t handle, EfkVector3f location);
EFFEKSEER_C_API void efk_manager_add_location(EfkManagerHandle manager, int32_t handle, EfkVector3f location);

EFFEKSEER_C_API void efk_manager_set_rotation(EfkManagerHandle manager, int32_t handle, float x, float y, float z);
EFFEKSEER_C_API void efk_manager_set_rotation_axis(EfkManagerHandle manager, int32_t handle, EfkVector3f axis, float angle);
EFFEKSEER_C_API void efk_manager_set_scale(EfkManagerHandle manager, int32_t handle, float x, float y, float z);

EFFEKSEER_C_API EfkEffectFlipParameter efk_manager_get_effect_flip(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API void efk_manager_set_effect_flip(EfkManagerHandle manager, int32_t handle, EfkEffectFlipParameter flip);

EFFEKSEER_C_API void efk_manager_set_all_color(EfkManagerHandle manager, int32_t handle, EfkColor color);
EFFEKSEER_C_API void efk_manager_set_target_location(EfkManagerHandle manager, int32_t handle, EfkVector3f location);

EFFEKSEER_C_API float efk_manager_get_dynamic_input(EfkManagerHandle manager, int32_t handle, int32_t index);
EFFEKSEER_C_API void efk_manager_set_dynamic_input(EfkManagerHandle manager, int32_t handle, int32_t index, float value);
EFFEKSEER_C_API void efk_manager_send_trigger(EfkManagerHandle manager, int32_t handle, int32_t index);

EFFEKSEER_C_API bool efk_manager_get_shown(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API void efk_manager_set_shown(EfkManagerHandle manager, int32_t handle, bool shown);
EFFEKSEER_C_API bool efk_manager_get_paused(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API void efk_manager_set_paused(EfkManagerHandle manager, int32_t handle, bool paused);
EFFEKSEER_C_API void efk_manager_set_paused_to_all_effects(EfkManagerHandle manager, bool paused);
EFFEKSEER_C_API bool efk_manager_get_spawn_disabled(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API void efk_manager_set_spawn_disabled(EfkManagerHandle manager, int32_t handle, bool spawn_disabled);

EFFEKSEER_C_API int32_t efk_manager_get_layer(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API void efk_manager_set_layer(EfkManagerHandle manager, int32_t handle, int32_t layer);
EFFEKSEER_C_API int64_t efk_manager_get_group_mask(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API void efk_manager_set_group_mask(EfkManagerHandle manager, int32_t handle, int64_t group_mask);
EFFEKSEER_C_API float efk_manager_get_speed(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API void efk_manager_set_speed(EfkManagerHandle manager, int32_t handle, float speed);
EFFEKSEER_C_API void efk_manager_set_time_scale_by_group(EfkManagerHandle manager, int64_t group_mask, float time_scale);
EFFEKSEER_C_API void efk_manager_set_time_scale_by_handle(EfkManagerHandle manager, int32_t handle, float time_scale);
EFFEKSEER_C_API void efk_manager_set_auto_drawing(EfkManagerHandle manager, int32_t handle, bool auto_draw);
EFFEKSEER_C_API void* efk_manager_get_user_data(EfkManagerHandle manager, int32_t handle);
EFFEKSEER_C_API void efk_manager_set_user_data(EfkManagerHandle manager, int32_t handle, void* user_data);
EFFEKSEER_C_API void efk_manager_set_random_seed(EfkManagerHandle manager, int32_t handle, int32_t seed);

EFFEKSEER_C_API void efk_manager_flip(EfkManagerHandle manager);
EFFEKSEER_C_API void efk_manager_update(EfkManagerHandle manager, float delta_frame);
EFFEKSEER_C_API void efk_manager_update_ex(EfkManagerHandle manager, const EfkUpdateParameter* parameter);
EFFEKSEER_C_API void efk_manager_begin_update(EfkManagerHandle manager);
EFFEKSEER_C_API void efk_manager_end_update(EfkManagerHandle manager);
EFFEKSEER_C_API void efk_manager_update_handle(EfkManagerHandle manager, int32_t handle, float delta_frame);
EFFEKSEER_C_API void efk_manager_update_handle_to_move_to_frame(EfkManagerHandle manager, int32_t handle, float frame);

EFFEKSEER_C_API void efk_manager_draw(EfkManagerHandle manager, const EfkDrawParameter* draw_parameter);
EFFEKSEER_C_API void efk_manager_draw_back(EfkManagerHandle manager, const EfkDrawParameter* draw_parameter);
EFFEKSEER_C_API void efk_manager_draw_front(EfkManagerHandle manager, const EfkDrawParameter* draw_parameter);
EFFEKSEER_C_API void efk_manager_draw_handle(EfkManagerHandle manager, int32_t handle, const EfkDrawParameter* draw_parameter);
EFFEKSEER_C_API void efk_manager_draw_handle_back(EfkManagerHandle manager, int32_t handle, const EfkDrawParameter* draw_parameter);
EFFEKSEER_C_API void efk_manager_draw_handle_front(EfkManagerHandle manager, int32_t handle, const EfkDrawParameter* draw_parameter);
EFFEKSEER_C_API bool efk_manager_get_is_culled(EfkManagerHandle manager, int32_t handle, const EfkDrawParameter* draw_parameter);

EFFEKSEER_C_API int32_t efk_manager_get_camera_culling_mask_to_show_all_effects(EfkManagerHandle manager);
EFFEKSEER_C_API int32_t efk_manager_get_update_time(EfkManagerHandle manager);
EFFEKSEER_C_API int32_t efk_manager_get_draw_time(EfkManagerHandle manager);
EFFEKSEER_C_API EfkDrawTime efk_manager_get_draw_time_breakdown(EfkManagerHandle manager);
EFFEKSEER_C_API void efk_manager_lock_rendering(EfkManagerHandle manager);
EFFEKSEER_C_API void efk_manager_unlock_rendering(EfkManagerHandle manager);

/* Effect */
EFFEKSEER_C_API EfkEffectHandle efk_effect_create_from_memory(EfkManagerHandle manager, const void* data, int32_t size, float magnification, const char* material_path);
EFFEKSEER_C_API EfkEffectHandle efk_effect_create_from_path(EfkManagerHandle manager, const char* path, float magnification, const char* material_path);
EFFEKSEER_C_API EfkEffectHandle efk_effect_create_from_memory_with_setting(EfkSettingHandle setting, const void* data, int32_t size, float magnification, const char* material_path);
EFFEKSEER_C_API EfkEffectHandle efk_effect_create_from_path_with_setting(EfkSettingHandle setting, const char* path, float magnification, const char* material_path);
EFFEKSEER_C_API void efk_effect_release(EfkEffectHandle effect);

EFFEKSEER_C_API char* efk_effect_get_name(EfkEffectHandle effect);
EFFEKSEER_C_API void efk_effect_set_name(EfkEffectHandle effect, const char* name);
EFFEKSEER_C_API float efk_effect_get_magnification(EfkEffectHandle effect);
EFFEKSEER_C_API int32_t efk_effect_get_version(EfkEffectHandle effect);

EFFEKSEER_C_API int32_t efk_effect_get_color_image_count(EfkEffectHandle effect);
EFFEKSEER_C_API char* efk_effect_get_color_image_path(EfkEffectHandle effect, int32_t index);
EFFEKSEER_C_API EfkTextureHandle efk_effect_get_color_image(EfkEffectHandle effect, int32_t index);

EFFEKSEER_C_API int32_t efk_effect_get_normal_image_count(EfkEffectHandle effect);
EFFEKSEER_C_API char* efk_effect_get_normal_image_path(EfkEffectHandle effect, int32_t index);
EFFEKSEER_C_API EfkTextureHandle efk_effect_get_normal_image(EfkEffectHandle effect, int32_t index);

EFFEKSEER_C_API int32_t efk_effect_get_distortion_image_count(EfkEffectHandle effect);
EFFEKSEER_C_API char* efk_effect_get_distortion_image_path(EfkEffectHandle effect, int32_t index);
EFFEKSEER_C_API EfkTextureHandle efk_effect_get_distortion_image(EfkEffectHandle effect, int32_t index);

EFFEKSEER_C_API int32_t efk_effect_get_wave_count(EfkEffectHandle effect);
EFFEKSEER_C_API char* efk_effect_get_wave_path(EfkEffectHandle effect, int32_t index);
EFFEKSEER_C_API EfkSoundDataHandle efk_effect_get_wave(EfkEffectHandle effect, int32_t index);

EFFEKSEER_C_API int32_t efk_effect_get_model_count(EfkEffectHandle effect);
EFFEKSEER_C_API char* efk_effect_get_model_path(EfkEffectHandle effect, int32_t index);
EFFEKSEER_C_API EfkModelHandle efk_effect_get_model(EfkEffectHandle effect, int32_t index);

EFFEKSEER_C_API int32_t efk_effect_get_material_count(EfkEffectHandle effect);
EFFEKSEER_C_API char* efk_effect_get_material_path(EfkEffectHandle effect, int32_t index);
EFFEKSEER_C_API EfkMaterialHandle efk_effect_get_material(EfkEffectHandle effect, int32_t index);

EFFEKSEER_C_API int32_t efk_effect_get_curve_count(EfkEffectHandle effect);
EFFEKSEER_C_API char* efk_effect_get_curve_path(EfkEffectHandle effect, int32_t index);
EFFEKSEER_C_API EfkCurveHandle efk_effect_get_curve(EfkEffectHandle effect, int32_t index);

EFFEKSEER_C_API int32_t efk_effect_get_procedural_model_count(EfkEffectHandle effect);
EFFEKSEER_C_API EfkModelHandle efk_effect_get_procedural_model(EfkEffectHandle effect, int32_t index);

EFFEKSEER_C_API void efk_effect_set_texture(EfkEffectHandle effect, int32_t index, int32_t texture_type, EfkTextureHandle texture);
EFFEKSEER_C_API void efk_effect_set_sound(EfkEffectHandle effect, int32_t index, EfkSoundDataHandle sound);
EFFEKSEER_C_API void efk_effect_set_model(EfkEffectHandle effect, int32_t index, EfkModelHandle model);
EFFEKSEER_C_API void efk_effect_set_material(EfkEffectHandle effect, int32_t index, EfkMaterialHandle material);
EFFEKSEER_C_API void efk_effect_set_curve(EfkEffectHandle effect, int32_t index, EfkCurveHandle curve);
EFFEKSEER_C_API void efk_effect_set_procedural_model(EfkEffectHandle effect, int32_t index, EfkModelHandle model);

EFFEKSEER_C_API bool efk_effect_reload_from_memory(EfkEffectHandle effect, const EfkManagerHandle* managers, int32_t managers_count, const void* data, int32_t size, const char* material_path, int32_t reloading_thread_type);
EFFEKSEER_C_API bool efk_effect_reload_from_path(EfkEffectHandle effect, const EfkManagerHandle* managers, int32_t managers_count, const char* path, const char* material_path, int32_t reloading_thread_type);
EFFEKSEER_C_API void efk_effect_reload_resources(EfkEffectHandle effect, const void* data, int32_t size, const char* material_path);
EFFEKSEER_C_API void efk_effect_unload_resources(EfkEffectHandle effect);

EFFEKSEER_C_API EfkEffectTerm efk_effect_calculate_term(EfkEffectHandle effect);
EFFEKSEER_C_API EfkVector4f efk_effect_get_default_dynamic_inputs(EfkEffectHandle effect);
EFFEKSEER_C_API EfkEffectNodeHandle efk_effect_get_root(EfkEffectHandle effect);

/* EffectNode (borrowed handle) */
EFFEKSEER_C_API int32_t efk_effect_node_get_type(EfkEffectNodeHandle node);
EFFEKSEER_C_API int32_t efk_effect_node_get_generation(EfkEffectNodeHandle node);
EFFEKSEER_C_API int32_t efk_effect_node_get_children_count(EfkEffectNodeHandle node);
EFFEKSEER_C_API EfkEffectNodeHandle efk_effect_node_get_child(EfkEffectNodeHandle node, int32_t index);

/* Renderer */
EFFEKSEER_C_API EfkRendererHandle efk_renderer_create(int32_t square_max_count, const EfkRendererCallbacks* callbacks);
EFFEKSEER_C_API void efk_renderer_detach_and_release(EfkRendererHandle renderer);
EFFEKSEER_C_API void efk_renderer_attach_to_manager(EfkRendererHandle renderer, EfkManagerHandle manager);

EFFEKSEER_C_API EfkTextureLoaderHandle efk_renderer_create_texture_loader(EfkRendererHandle renderer, EfkFileInterfaceHandle file_interface, int32_t color_space_type);
EFFEKSEER_C_API EfkModelLoaderHandle efk_renderer_create_model_loader(EfkRendererHandle renderer, EfkFileInterfaceHandle file_interface);

EFFEKSEER_C_API bool efk_renderer_begin_rendering(EfkRendererHandle renderer);
EFFEKSEER_C_API bool efk_renderer_end_rendering(EfkRendererHandle renderer);
EFFEKSEER_C_API void efk_renderer_reset_render_state(EfkRendererHandle renderer);

EFFEKSEER_C_API EfkVector3f efk_renderer_get_light_direction(EfkRendererHandle renderer);
EFFEKSEER_C_API void efk_renderer_set_light_direction(EfkRendererHandle renderer, EfkVector3f direction);
EFFEKSEER_C_API EfkColor efk_renderer_get_light_color(EfkRendererHandle renderer);
EFFEKSEER_C_API void efk_renderer_set_light_color(EfkRendererHandle renderer, EfkColor color);
EFFEKSEER_C_API EfkColor efk_renderer_get_light_ambient_color(EfkRendererHandle renderer);
EFFEKSEER_C_API void efk_renderer_set_light_ambient_color(EfkRendererHandle renderer, EfkColor color);

EFFEKSEER_C_API int32_t efk_renderer_get_square_max_count(EfkRendererHandle renderer);
EFFEKSEER_C_API EfkMatrix44 efk_renderer_get_projection_matrix(EfkRendererHandle renderer);
EFFEKSEER_C_API void efk_renderer_set_projection_matrix(EfkRendererHandle renderer, const EfkMatrix44* mat);
EFFEKSEER_C_API EfkMatrix44 efk_renderer_get_camera_matrix(EfkRendererHandle renderer);
EFFEKSEER_C_API void efk_renderer_set_camera_matrix(EfkRendererHandle renderer, const EfkMatrix44* mat);
EFFEKSEER_C_API EfkMatrix44 efk_renderer_get_camera_projection_matrix(EfkRendererHandle renderer);
EFFEKSEER_C_API EfkVector3f efk_renderer_get_camera_front_direction(EfkRendererHandle renderer);
EFFEKSEER_C_API EfkVector3f efk_renderer_get_camera_position(EfkRendererHandle renderer);
EFFEKSEER_C_API void efk_renderer_set_camera_parameter(EfkRendererHandle renderer, EfkVector3f front, EfkVector3f position);

EFFEKSEER_C_API int32_t efk_renderer_get_draw_call_count(EfkRendererHandle renderer);
EFFEKSEER_C_API int32_t efk_renderer_get_draw_vertex_count(EfkRendererHandle renderer);
EFFEKSEER_C_API void efk_renderer_reset_draw_call_count(EfkRendererHandle renderer);
EFFEKSEER_C_API void efk_renderer_reset_draw_vertex_count(EfkRendererHandle renderer);

EFFEKSEER_C_API int32_t efk_renderer_get_render_mode(EfkRendererHandle renderer);
EFFEKSEER_C_API void efk_renderer_set_render_mode(EfkRendererHandle renderer, int32_t render_mode);
EFFEKSEER_C_API int32_t efk_renderer_get_texture_uv_style(EfkRendererHandle renderer);
EFFEKSEER_C_API void efk_renderer_set_texture_uv_style(EfkRendererHandle renderer, int32_t style);
EFFEKSEER_C_API int32_t efk_renderer_get_background_texture_uv_style(EfkRendererHandle renderer);
EFFEKSEER_C_API void efk_renderer_set_background_texture_uv_style(EfkRendererHandle renderer, int32_t style);
EFFEKSEER_C_API float efk_renderer_get_time(EfkRendererHandle renderer);
EFFEKSEER_C_API void efk_renderer_set_time(EfkRendererHandle renderer, float time);

EFFEKSEER_C_API void efk_renderer_set_background(EfkRendererHandle renderer, uintptr_t texture_user_handle, int32_t width, int32_t height, int32_t format);
EFFEKSEER_C_API void efk_renderer_set_depth(EfkRendererHandle renderer, uintptr_t texture_user_handle, int32_t width, int32_t height, int32_t format, const EfkDepthReconstructionParameter* reconstruction_param);
EFFEKSEER_C_API void efk_renderer_set_maintain_gamma_color_in_linear_color_space(EfkRendererHandle renderer, bool value);
EFFEKSEER_C_API void efk_renderer_set_soft_particle_enabled(EfkRendererHandle renderer, bool enabled);
EFFEKSEER_C_API void efk_renderer_set_premultiplied_alpha_enabled(EfkRendererHandle renderer, bool enabled);

/* Resources */
EFFEKSEER_C_API EfkTextureHandle efk_texture_create(uintptr_t user_handle, int32_t width, int32_t height, int32_t format);
EFFEKSEER_C_API uintptr_t efk_texture_get_user_handle(EfkTextureHandle texture);
EFFEKSEER_C_API int32_t efk_texture_get_width(EfkTextureHandle texture);
EFFEKSEER_C_API int32_t efk_texture_get_height(EfkTextureHandle texture);
EFFEKSEER_C_API void efk_texture_release(EfkTextureHandle texture);

EFFEKSEER_C_API EfkModelHandle efk_model_create_from_memory(const void* data, int32_t size);
EFFEKSEER_C_API EfkModelHandle efk_model_create_from_vertices(const EfkModelVertex* vertices, int32_t vertex_count, const EfkModelFace* faces, int32_t face_count);
EFFEKSEER_C_API int32_t efk_model_get_frame_count(EfkModelHandle model);
EFFEKSEER_C_API int32_t efk_model_get_vertex_count(EfkModelHandle model, int32_t frame_index);
EFFEKSEER_C_API int32_t efk_model_get_face_count(EfkModelHandle model, int32_t frame_index);
EFFEKSEER_C_API bool efk_model_get_is_valid(EfkModelHandle model);
EFFEKSEER_C_API bool efk_model_store_buffer_to_gpu(EfkModelHandle model, EfkRendererHandle renderer, bool flip_vertex_color);
EFFEKSEER_C_API void efk_model_release(EfkModelHandle model);

EFFEKSEER_C_API EfkMaterialHandle efk_material_create(const EfkMaterialCreateInfo* info);
EFFEKSEER_C_API uintptr_t efk_material_get_user_handle(EfkMaterialHandle material);
EFFEKSEER_C_API void efk_material_release(EfkMaterialHandle material);

EFFEKSEER_C_API EfkMaterialFileHandle efk_material_file_create(void);
EFFEKSEER_C_API void efk_material_file_destroy(EfkMaterialFileHandle material_file);
EFFEKSEER_C_API bool efk_material_file_load(EfkMaterialFileHandle material_file, const uint8_t* data, int32_t size);
EFFEKSEER_C_API uint64_t efk_material_file_get_guid(EfkMaterialFileHandle material_file);
EFFEKSEER_C_API int32_t efk_material_file_get_shading_model(EfkMaterialFileHandle material_file);
EFFEKSEER_C_API bool efk_material_file_get_is_simple_vertex(EfkMaterialFileHandle material_file);
EFFEKSEER_C_API bool efk_material_file_get_has_refraction(EfkMaterialFileHandle material_file);
EFFEKSEER_C_API const char* efk_material_file_get_generic_code(EfkMaterialFileHandle material_file);
EFFEKSEER_C_API int32_t efk_material_file_get_texture_count(EfkMaterialFileHandle material_file);
EFFEKSEER_C_API const char* efk_material_file_get_texture_name(EfkMaterialFileHandle material_file, int32_t index);
EFFEKSEER_C_API int32_t efk_material_file_get_texture_wrap(EfkMaterialFileHandle material_file, int32_t index);
EFFEKSEER_C_API int32_t efk_material_file_get_texture_color_type(EfkMaterialFileHandle material_file, int32_t index);
EFFEKSEER_C_API int32_t efk_material_file_get_texture_index(EfkMaterialFileHandle material_file, int32_t index);
EFFEKSEER_C_API int32_t efk_material_file_get_uniform_count(EfkMaterialFileHandle material_file);
EFFEKSEER_C_API const char* efk_material_file_get_uniform_name(EfkMaterialFileHandle material_file, int32_t index);
EFFEKSEER_C_API int32_t efk_material_file_get_uniform_index(EfkMaterialFileHandle material_file, int32_t index);
EFFEKSEER_C_API int32_t efk_material_file_get_custom_data1_count(EfkMaterialFileHandle material_file);
EFFEKSEER_C_API int32_t efk_material_file_get_custom_data2_count(EfkMaterialFileHandle material_file);

EFFEKSEER_C_API EfkCurveHandle efk_curve_create_from_memory(const void* data, int32_t size);
EFFEKSEER_C_API bool efk_curve_get_is_valid(EfkCurveHandle curve);
EFFEKSEER_C_API float efk_curve_get_length(EfkCurveHandle curve);
EFFEKSEER_C_API EfkVector3f efk_curve_calculate_point(EfkCurveHandle curve, float t, float magnification);
EFFEKSEER_C_API void efk_curve_release(EfkCurveHandle curve);

EFFEKSEER_C_API EfkVectorFieldHandle efk_vector_field_create(int32_t size_x, int32_t size_y, int32_t size_z, int32_t stride);
EFFEKSEER_C_API void efk_vector_field_get_size(EfkVectorFieldHandle vector_field, int32_t* out_x, int32_t* out_y, int32_t* out_z);
EFFEKSEER_C_API EfkVector3f efk_vector_field_get_data(EfkVectorFieldHandle vector_field, EfkVector3f position, int32_t sampling_mode);
EFFEKSEER_C_API void efk_vector_field_release(EfkVectorFieldHandle vector_field);

EFFEKSEER_C_API EfkSoundDataHandle efk_sound_data_create(uintptr_t user_handle);
EFFEKSEER_C_API uintptr_t efk_sound_data_get_user_handle(EfkSoundDataHandle sound_data);
EFFEKSEER_C_API void efk_sound_data_release(EfkSoundDataHandle sound_data);

/* Default loader factories */
EFFEKSEER_C_API EfkEffectLoaderHandle efk_create_default_effect_loader(EfkFileInterfaceHandle file_interface);
EFFEKSEER_C_API EfkCurveLoaderHandle efk_create_default_curve_loader(EfkFileInterfaceHandle file_interface);
EFFEKSEER_C_API EfkVectorFieldLoaderHandle efk_create_default_vector_field_loader(EfkFileInterfaceHandle file_interface);

/* Bridge lifecycle */
EFFEKSEER_C_API EfkFileInterfaceHandle efk_file_interface_create(const EfkFileInterfaceCallbacks* callbacks);
EFFEKSEER_C_API void efk_file_interface_release(EfkFileInterfaceHandle handle);

EFFEKSEER_C_API EfkEffectLoaderHandle efk_effect_loader_create(const EfkEffectLoaderCallbacks* callbacks);
EFFEKSEER_C_API void efk_effect_loader_release(EfkEffectLoaderHandle handle);

EFFEKSEER_C_API EfkTextureLoaderHandle efk_texture_loader_create(const EfkTextureLoaderCallbacks* callbacks);
EFFEKSEER_C_API void efk_texture_loader_release(EfkTextureLoaderHandle handle);

EFFEKSEER_C_API EfkModelLoaderHandle efk_model_loader_create(const EfkModelLoaderCallbacks* callbacks);
EFFEKSEER_C_API void efk_model_loader_release(EfkModelLoaderHandle handle);

EFFEKSEER_C_API EfkMaterialLoaderHandle efk_material_loader_create(const EfkMaterialLoaderCallbacks* callbacks);
EFFEKSEER_C_API void efk_material_loader_release(EfkMaterialLoaderHandle handle);

EFFEKSEER_C_API EfkCurveLoaderHandle efk_curve_loader_create(const EfkCurveLoaderCallbacks* callbacks);
EFFEKSEER_C_API void efk_curve_loader_release(EfkCurveLoaderHandle handle);

EFFEKSEER_C_API EfkVectorFieldLoaderHandle efk_vector_field_loader_create(const EfkVectorFieldLoaderCallbacks* callbacks);
EFFEKSEER_C_API void efk_vector_field_loader_release(EfkVectorFieldLoaderHandle handle);

EFFEKSEER_C_API EfkSoundLoaderHandle efk_sound_loader_create(const EfkSoundLoaderCallbacks* callbacks);
EFFEKSEER_C_API void efk_sound_loader_release(EfkSoundLoaderHandle handle);

EFFEKSEER_C_API EfkSoundPlayerHandle efk_sound_player_create(const EfkSoundPlayerCallbacks* callbacks);
EFFEKSEER_C_API void efk_sound_player_release(EfkSoundPlayerHandle handle);

#ifdef __cplusplus
}
#endif
