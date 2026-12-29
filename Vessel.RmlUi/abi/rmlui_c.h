#pragma once

#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

#if defined(_WIN32)
    #if defined(RMLUI_C_EXPORTS)
        #define RMLUI_C_API __declspec(dllexport)
    #else
        #define RMLUI_C_API __declspec(dllimport)
    #endif
#else
    #define RMLUI_C_API __attribute__((visibility("default")))
#endif

#ifdef __cplusplus
extern "C" {
#endif

/* Opaque handles */
typedef struct RmlContext* RmlContextHandle;
typedef struct RmlDocument* RmlDocumentHandle;
typedef struct RmlElement* RmlElementHandle;
typedef struct RmlOwnedElement* RmlOwnedElementHandle;
typedef struct RmlEvent* RmlEventHandle;
typedef struct RmlRenderInterface* RmlRenderInterfaceHandle;
typedef struct RmlSystemInterface* RmlSystemInterfaceHandle;
typedef struct RmlFileInterface* RmlFileInterfaceHandle;
typedef struct RmlEventListener* RmlEventListenerHandle;

/* POD value types */
typedef struct RmlVector2f {
    float x;
    float y;
} RmlVector2f;

typedef struct RmlVector2i {
    int32_t x;
    int32_t y;
} RmlVector2i;

typedef struct RmlColourb {
    uint8_t r;
    uint8_t g;
    uint8_t b;
    uint8_t a;
} RmlColourb;

typedef struct RmlVertex {
    RmlVector2f position;
    RmlColourb colour;
    RmlVector2f tex_coord;
} RmlVertex;

typedef struct RmlRectanglei {
    int32_t left;
    int32_t top;
    int32_t right;
    int32_t bottom;
} RmlRectanglei;

typedef struct RmlScrollIntoViewOptions {
    int32_t vertical;
    int32_t horizontal;
    int32_t behavior;
    int32_t parentage;
} RmlScrollIntoViewOptions;

/* Callback used to return UTF-8 strings from managed code into C++ */
typedef void (*RmlStringCallback)(void* ctx, const char* data, size_t length);

/* RenderInterface callbacks */
typedef struct RmlRenderInterfaceCallbacks {
    void* user_data;
    uintptr_t (*compile_geometry)(void* user_data, const RmlVertex* vertices, size_t num_vertices, const int32_t* indices, size_t num_indices);
    void (*render_geometry)(void* user_data, uintptr_t geometry, RmlVector2f translation, uintptr_t texture);
    void (*release_geometry)(void* user_data, uintptr_t geometry);
    uintptr_t (*load_texture)(void* user_data, RmlVector2i* texture_dimensions, const char* source);
    uintptr_t (*generate_texture)(void* user_data, const uint8_t* source, size_t source_size, RmlVector2i source_dimensions);
    void (*release_texture)(void* user_data, uintptr_t texture);
    void (*enable_scissor_region)(void* user_data, bool enable);
    void (*set_scissor_region)(void* user_data, RmlRectanglei region);
} RmlRenderInterfaceCallbacks;

/* SystemInterface callbacks (nullable entries fall back to Rml::SystemInterface defaults) */
typedef struct RmlSystemInterfaceCallbacks {
    void* user_data;
    double (*get_elapsed_time)(void* user_data);
    int32_t (*translate_string)(void* user_data, const char* input, RmlStringCallback set_translated, void* ctx);
    void (*join_path)(void* user_data, const char* document_path, const char* path, RmlStringCallback set_translated_path, void* ctx);
    bool (*log_message)(void* user_data, int32_t type, const char* message);
    void (*set_mouse_cursor)(void* user_data, const char* cursor_name);
    void (*set_clipboard_text)(void* user_data, const char* text);
    void (*get_clipboard_text)(void* user_data, RmlStringCallback set_text, void* ctx);
    void (*activate_keyboard)(void* user_data, RmlVector2f caret_position, float line_height);
    void (*deactivate_keyboard)(void* user_data);
} RmlSystemInterfaceCallbacks;

/* FileInterface callbacks (length and load_file are nullable and fall back to Rml::FileInterface defaults) */
typedef struct RmlFileInterfaceCallbacks {
    void* user_data;
    uintptr_t (*open)(void* user_data, const char* path);
    void (*close)(void* user_data, uintptr_t file);
    size_t (*read)(void* user_data, void* buffer, size_t size, uintptr_t file);
    bool (*seek)(void* user_data, uintptr_t file, int64_t offset, int32_t origin);
    size_t (*tell)(void* user_data, uintptr_t file);
    size_t (*length)(void* user_data, uintptr_t file);
    bool (*load_file)(void* user_data, const char* path, RmlStringCallback set_data, void* ctx);
} RmlFileInterfaceCallbacks;

/* EventListener callbacks (on_attach and on_detach are nullable) */
typedef struct RmlEventListenerCallbacks {
    void* user_data;
    void (*process_event)(void* user_data, RmlEventHandle event);
    void (*on_attach)(void* user_data, RmlElementHandle element);
    void (*on_detach)(void* user_data, RmlElementHandle element);
} RmlEventListenerCallbacks;

/* Memory helpers */
RMLUI_C_API void rml_free_string(char* str);
RMLUI_C_API void rml_free_element_list(RmlElementHandle* list);

/* Core */
RMLUI_C_API bool rml_initialise(void);
RMLUI_C_API void rml_shutdown(void);
RMLUI_C_API char* rml_get_version(void);

RMLUI_C_API void rml_set_system_interface(RmlSystemInterfaceHandle system_interface);
RMLUI_C_API void rml_set_render_interface(RmlRenderInterfaceHandle render_interface);
RMLUI_C_API void rml_set_file_interface(RmlFileInterfaceHandle file_interface);

RMLUI_C_API RmlContextHandle rml_create_context(const char* name, RmlVector2i dimensions, RmlRenderInterfaceHandle render_interface);
RMLUI_C_API bool rml_remove_context(const char* name);
RMLUI_C_API RmlContextHandle rml_get_context_by_name(const char* name);
RMLUI_C_API RmlContextHandle rml_get_context_by_index(int32_t index);
RMLUI_C_API int32_t rml_get_num_contexts(void);

RMLUI_C_API bool rml_load_font_face(const char* file_path, bool fallback_face, uint16_t weight, int32_t face_index);
RMLUI_C_API bool rml_load_font_face_with_style(const char* file_path, const char* family, uint8_t style, uint16_t weight, bool fallback_face, int32_t face_index);
RMLUI_C_API bool rml_load_font_face_from_memory(const uint8_t* data, size_t data_size, const char* family, uint8_t style, uint16_t weight, bool fallback_face, int32_t face_index);

RMLUI_C_API void rml_release_textures(RmlRenderInterfaceHandle render_interface);
RMLUI_C_API bool rml_release_texture(const char* source, RmlRenderInterfaceHandle render_interface);
RMLUI_C_API void rml_release_compiled_geometry(RmlRenderInterfaceHandle render_interface);
RMLUI_C_API void rml_release_font_resources(void);
RMLUI_C_API void rml_release_render_managers(void);

/* Bridge interface lifecycle */
RMLUI_C_API RmlRenderInterfaceHandle rml_render_interface_create(const RmlRenderInterfaceCallbacks* callbacks);
RMLUI_C_API void rml_render_interface_destroy(RmlRenderInterfaceHandle handle);

RMLUI_C_API RmlSystemInterfaceHandle rml_system_interface_create(const RmlSystemInterfaceCallbacks* callbacks);
RMLUI_C_API void rml_system_interface_destroy(RmlSystemInterfaceHandle handle);

RMLUI_C_API RmlFileInterfaceHandle rml_file_interface_create(const RmlFileInterfaceCallbacks* callbacks);
RMLUI_C_API void rml_file_interface_destroy(RmlFileInterfaceHandle handle);

RMLUI_C_API RmlEventListenerHandle rml_event_listener_create(const RmlEventListenerCallbacks* callbacks);
RMLUI_C_API void rml_event_listener_destroy(RmlEventListenerHandle handle);

/* Context */
RMLUI_C_API const char* rml_context_get_name(RmlContextHandle context);
RMLUI_C_API void rml_context_set_dimensions(RmlContextHandle context, RmlVector2i dimensions);
RMLUI_C_API RmlVector2i rml_context_get_dimensions(RmlContextHandle context);
RMLUI_C_API void rml_context_set_dp_ratio(RmlContextHandle context, float dp_ratio);
RMLUI_C_API float rml_context_get_dp_ratio(RmlContextHandle context);
RMLUI_C_API bool rml_context_update(RmlContextHandle context);
RMLUI_C_API bool rml_context_render(RmlContextHandle context);

RMLUI_C_API RmlDocumentHandle rml_context_create_document(RmlContextHandle context, const char* instancer_name);
RMLUI_C_API RmlDocumentHandle rml_context_load_document(RmlContextHandle context, const char* document_path);
RMLUI_C_API RmlDocumentHandle rml_context_load_document_from_memory(RmlContextHandle context, const char* document_rml, const char* source_url);
RMLUI_C_API void rml_context_unload_document(RmlContextHandle context, RmlDocumentHandle document);
RMLUI_C_API void rml_context_unload_all_documents(RmlContextHandle context);

RMLUI_C_API void rml_context_enable_mouse_cursor(RmlContextHandle context, bool enable);
RMLUI_C_API void rml_context_activate_theme(RmlContextHandle context, const char* theme_name, bool activate);
RMLUI_C_API bool rml_context_is_theme_active(RmlContextHandle context, const char* theme_name);

RMLUI_C_API RmlDocumentHandle rml_context_get_document_by_id(RmlContextHandle context, const char* id);
RMLUI_C_API RmlDocumentHandle rml_context_get_document_by_index(RmlContextHandle context, int32_t index);
RMLUI_C_API int32_t rml_context_get_num_documents(RmlContextHandle context);

RMLUI_C_API RmlElementHandle rml_context_get_hover_element(RmlContextHandle context);
RMLUI_C_API RmlElementHandle rml_context_get_focus_element(RmlContextHandle context);
RMLUI_C_API RmlElementHandle rml_context_get_root_element(RmlContextHandle context);
RMLUI_C_API RmlElementHandle rml_context_get_element_at_point(RmlContextHandle context, RmlVector2f point, RmlElementHandle ignore_element, RmlElementHandle element);

RMLUI_C_API void rml_context_pull_document_to_front(RmlContextHandle context, RmlDocumentHandle document);
RMLUI_C_API void rml_context_push_document_to_back(RmlContextHandle context, RmlDocumentHandle document);
RMLUI_C_API void rml_context_unfocus_document(RmlContextHandle context, RmlDocumentHandle document);

RMLUI_C_API void rml_context_add_event_listener(RmlContextHandle context, const char* event_name, RmlEventListenerHandle listener, bool in_capture_phase);
RMLUI_C_API void rml_context_remove_event_listener(RmlContextHandle context, const char* event_name, RmlEventListenerHandle listener, bool in_capture_phase);

RMLUI_C_API bool rml_context_process_key_down(RmlContextHandle context, uint8_t key_identifier, int32_t key_modifier_state);
RMLUI_C_API bool rml_context_process_key_up(RmlContextHandle context, uint8_t key_identifier, int32_t key_modifier_state);
RMLUI_C_API bool rml_context_process_text_input_char(RmlContextHandle context, uint32_t codepoint);
RMLUI_C_API bool rml_context_process_text_input_string(RmlContextHandle context, const char* text);
RMLUI_C_API bool rml_context_process_mouse_move(RmlContextHandle context, int32_t x, int32_t y, int32_t key_modifier_state);
RMLUI_C_API bool rml_context_process_mouse_button_down(RmlContextHandle context, int32_t button_index, int32_t key_modifier_state);
RMLUI_C_API bool rml_context_process_mouse_button_up(RmlContextHandle context, int32_t button_index, int32_t key_modifier_state);
RMLUI_C_API bool rml_context_process_mouse_wheel(RmlContextHandle context, RmlVector2f wheel_delta, int32_t key_modifier_state);
RMLUI_C_API bool rml_context_process_mouse_leave(RmlContextHandle context);

RMLUI_C_API bool rml_context_is_mouse_interacting(RmlContextHandle context);
RMLUI_C_API void rml_context_set_default_scroll_behavior(RmlContextHandle context, int32_t scroll_behavior, float speed_factor);
RMLUI_C_API void rml_context_request_next_update(RmlContextHandle context, double delay);
RMLUI_C_API double rml_context_get_next_update_delay(RmlContextHandle context);

/* Owned element helpers */
RMLUI_C_API RmlElementHandle rml_owned_element_get(RmlOwnedElementHandle owned);
RMLUI_C_API void rml_owned_element_destroy(RmlOwnedElementHandle owned);

/* ElementDocument */
RMLUI_C_API RmlElementHandle rml_document_as_element(RmlDocumentHandle document);
RMLUI_C_API RmlContextHandle rml_document_get_context(RmlDocumentHandle document);
RMLUI_C_API void rml_document_set_title(RmlDocumentHandle document, const char* title);
RMLUI_C_API const char* rml_document_get_title(RmlDocumentHandle document);
RMLUI_C_API const char* rml_document_get_source_url(RmlDocumentHandle document);
RMLUI_C_API void rml_document_reload_style_sheet(RmlDocumentHandle document);
RMLUI_C_API void rml_document_pull_to_front(RmlDocumentHandle document);
RMLUI_C_API void rml_document_push_to_back(RmlDocumentHandle document);
RMLUI_C_API void rml_document_show(RmlDocumentHandle document, int32_t modal_flag, int32_t focus_flag, int32_t scroll_flag);
RMLUI_C_API void rml_document_hide(RmlDocumentHandle document);
RMLUI_C_API void rml_document_close(RmlDocumentHandle document);
RMLUI_C_API bool rml_document_is_modal(RmlDocumentHandle document);
RMLUI_C_API void rml_document_update_document(RmlDocumentHandle document);
RMLUI_C_API RmlOwnedElementHandle rml_document_create_element(RmlDocumentHandle document, const char* name);
RMLUI_C_API RmlOwnedElementHandle rml_document_create_text_node(RmlDocumentHandle document, const char* text);

/* Element */
RMLUI_C_API const char* rml_element_get_tag_name(RmlElementHandle element);
RMLUI_C_API const char* rml_element_get_id(RmlElementHandle element);
RMLUI_C_API void rml_element_set_id(RmlElementHandle element, const char* id);
RMLUI_C_API char* rml_element_get_address(RmlElementHandle element, bool include_pseudo_classes, bool include_parents);

RMLUI_C_API void rml_element_set_class(RmlElementHandle element, const char* class_name, bool activate);
RMLUI_C_API bool rml_element_is_class_set(RmlElementHandle element, const char* class_name);
RMLUI_C_API void rml_element_set_class_names(RmlElementHandle element, const char* class_names);
RMLUI_C_API char* rml_element_get_class_names(RmlElementHandle element);

RMLUI_C_API void rml_element_set_pseudo_class(RmlElementHandle element, const char* pseudo_class, bool activate);
RMLUI_C_API bool rml_element_is_pseudo_class_set(RmlElementHandle element, const char* pseudo_class);

RMLUI_C_API bool rml_element_set_property(RmlElementHandle element, const char* name, const char* value);
RMLUI_C_API void rml_element_remove_property(RmlElementHandle element, const char* name);
RMLUI_C_API char* rml_element_get_property_string(RmlElementHandle element, const char* name);

RMLUI_C_API void rml_element_set_attribute_string(RmlElementHandle element, const char* name, const char* value);
RMLUI_C_API void rml_element_set_attribute_int(RmlElementHandle element, const char* name, int32_t value);
RMLUI_C_API void rml_element_set_attribute_float(RmlElementHandle element, const char* name, float value);
RMLUI_C_API void rml_element_set_attribute_bool(RmlElementHandle element, const char* name, bool value);
RMLUI_C_API char* rml_element_get_attribute_string(RmlElementHandle element, const char* name, const char* default_value);
RMLUI_C_API int32_t rml_element_get_attribute_int(RmlElementHandle element, const char* name, int32_t default_value);
RMLUI_C_API float rml_element_get_attribute_float(RmlElementHandle element, const char* name, float default_value);
RMLUI_C_API bool rml_element_get_attribute_bool(RmlElementHandle element, const char* name, bool default_value);
RMLUI_C_API bool rml_element_has_attribute(RmlElementHandle element, const char* name);
RMLUI_C_API void rml_element_remove_attribute(RmlElementHandle element, const char* name);
RMLUI_C_API int32_t rml_element_get_num_attributes(RmlElementHandle element);

RMLUI_C_API char* rml_element_get_inner_rml(RmlElementHandle element);
RMLUI_C_API void rml_element_set_inner_rml(RmlElementHandle element, const char* rml);

RMLUI_C_API bool rml_element_is_visible(RmlElementHandle element, bool include_ancestors);
RMLUI_C_API float rml_element_get_z_index(RmlElementHandle element);

RMLUI_C_API RmlVector2f rml_element_get_absolute_offset(RmlElementHandle element, int32_t box_area);
RMLUI_C_API RmlVector2f rml_element_get_relative_offset(RmlElementHandle element, int32_t box_area);
RMLUI_C_API float rml_element_get_absolute_left(RmlElementHandle element);
RMLUI_C_API float rml_element_get_absolute_top(RmlElementHandle element);
RMLUI_C_API float rml_element_get_client_left(RmlElementHandle element);
RMLUI_C_API float rml_element_get_client_top(RmlElementHandle element);
RMLUI_C_API float rml_element_get_client_width(RmlElementHandle element);
RMLUI_C_API float rml_element_get_client_height(RmlElementHandle element);
RMLUI_C_API float rml_element_get_offset_left(RmlElementHandle element);
RMLUI_C_API float rml_element_get_offset_top(RmlElementHandle element);
RMLUI_C_API float rml_element_get_offset_width(RmlElementHandle element);
RMLUI_C_API float rml_element_get_offset_height(RmlElementHandle element);

RMLUI_C_API float rml_element_get_scroll_left(RmlElementHandle element);
RMLUI_C_API void rml_element_set_scroll_left(RmlElementHandle element, float scroll_left);
RMLUI_C_API float rml_element_get_scroll_top(RmlElementHandle element);
RMLUI_C_API void rml_element_set_scroll_top(RmlElementHandle element, float scroll_top);
RMLUI_C_API float rml_element_get_scroll_width(RmlElementHandle element);
RMLUI_C_API float rml_element_get_scroll_height(RmlElementHandle element);
RMLUI_C_API void rml_element_scroll_into_view(RmlElementHandle element, bool align_with_top);
RMLUI_C_API void rml_element_scroll_into_view_options(RmlElementHandle element, RmlScrollIntoViewOptions options);
RMLUI_C_API void rml_element_scroll_to(RmlElementHandle element, RmlVector2f offset, int32_t behavior);

RMLUI_C_API bool rml_element_is_point_within_element(RmlElementHandle element, RmlVector2f point);
RMLUI_C_API bool rml_element_focus(RmlElementHandle element, bool focus_visible);
RMLUI_C_API void rml_element_blur(RmlElementHandle element);
RMLUI_C_API void rml_element_click(RmlElementHandle element);

RMLUI_C_API void rml_element_add_event_listener(RmlElementHandle element, const char* event_name, RmlEventListenerHandle listener, bool in_capture_phase);
RMLUI_C_API void rml_element_remove_event_listener(RmlElementHandle element, const char* event_name, RmlEventListenerHandle listener, bool in_capture_phase);
RMLUI_C_API void rml_element_add_event_listener_by_id(RmlElementHandle element, uint16_t event_id, RmlEventListenerHandle listener, bool in_capture_phase);
RMLUI_C_API void rml_element_remove_event_listener_by_id(RmlElementHandle element, uint16_t event_id, RmlEventListenerHandle listener, bool in_capture_phase);

RMLUI_C_API RmlDocumentHandle rml_element_get_owner_document(RmlElementHandle element);
RMLUI_C_API RmlContextHandle rml_element_get_context(RmlElementHandle element);
RMLUI_C_API RmlElementHandle rml_element_get_parent_node(RmlElementHandle element);
RMLUI_C_API RmlElementHandle rml_element_closest(RmlElementHandle element, const char* selectors);
RMLUI_C_API RmlElementHandle rml_element_get_next_sibling(RmlElementHandle element);
RMLUI_C_API RmlElementHandle rml_element_get_previous_sibling(RmlElementHandle element);
RMLUI_C_API RmlElementHandle rml_element_get_first_child(RmlElementHandle element);
RMLUI_C_API RmlElementHandle rml_element_get_last_child(RmlElementHandle element);
RMLUI_C_API RmlElementHandle rml_element_get_child(RmlElementHandle element, int32_t index);
RMLUI_C_API int32_t rml_element_get_num_children(RmlElementHandle element, bool include_non_dom_elements);
RMLUI_C_API bool rml_element_has_child_nodes(RmlElementHandle element);
RMLUI_C_API bool rml_element_contains(RmlElementHandle element, RmlElementHandle other);
RMLUI_C_API bool rml_element_matches(RmlElementHandle element, const char* selector);

RMLUI_C_API RmlElementHandle rml_element_get_element_by_id(RmlElementHandle element, const char* id);
RMLUI_C_API RmlElementHandle rml_element_query_selector(RmlElementHandle element, const char* selector);
RMLUI_C_API RmlElementHandle* rml_element_get_elements_by_tag_name(RmlElementHandle element, const char* tag, int32_t* out_count);
RMLUI_C_API RmlElementHandle* rml_element_get_elements_by_class_name(RmlElementHandle element, const char* class_name, int32_t* out_count);
RMLUI_C_API RmlElementHandle* rml_element_query_selector_all(RmlElementHandle element, const char* selector, int32_t* out_count);

RMLUI_C_API RmlElementHandle rml_element_append_child(RmlElementHandle element, RmlOwnedElementHandle child, bool dom_element);
RMLUI_C_API RmlElementHandle rml_element_insert_before(RmlElementHandle element, RmlOwnedElementHandle child, RmlElementHandle adjacent_element);
RMLUI_C_API RmlOwnedElementHandle rml_element_remove_child(RmlElementHandle element, RmlElementHandle child);

/* Event */
RMLUI_C_API int32_t rml_event_get_phase(RmlEventHandle event);
RMLUI_C_API RmlElementHandle rml_event_get_current_element(RmlEventHandle event);
RMLUI_C_API RmlElementHandle rml_event_get_target_element(RmlEventHandle event);
RMLUI_C_API const char* rml_event_get_type(RmlEventHandle event);
RMLUI_C_API uint16_t rml_event_get_id(RmlEventHandle event);
RMLUI_C_API void rml_event_stop_propagation(RmlEventHandle event);
RMLUI_C_API void rml_event_stop_immediate_propagation(RmlEventHandle event);
RMLUI_C_API bool rml_event_is_interruptible(RmlEventHandle event);
RMLUI_C_API bool rml_event_is_propagating(RmlEventHandle event);
RMLUI_C_API bool rml_event_is_immediate_propagating(RmlEventHandle event);
RMLUI_C_API RmlVector2f rml_event_get_unprojected_mouse_screen_pos(RmlEventHandle event);
RMLUI_C_API char* rml_event_get_parameter_string(RmlEventHandle event, const char* key, const char* default_value);
RMLUI_C_API int32_t rml_event_get_parameter_int(RmlEventHandle event, const char* key, int32_t default_value);
RMLUI_C_API float rml_event_get_parameter_float(RmlEventHandle event, const char* key, float default_value);
RMLUI_C_API bool rml_event_get_parameter_bool(RmlEventHandle event, const char* key, bool default_value);

/* Debugger */
RMLUI_C_API bool rml_debugger_initialise(RmlContextHandle host_context);
RMLUI_C_API void rml_debugger_shutdown(void);
RMLUI_C_API bool rml_debugger_set_context(RmlContextHandle context);
RMLUI_C_API void rml_debugger_set_visible(bool visibility);
RMLUI_C_API bool rml_debugger_is_visible(void);

#ifdef __cplusplus
}
#endif
