#include "rmlui_c.h"

#include <Core.h>
#include <Debugger.h>

#include <cstddef>
#include <cstring>
#include <memory>
#include <string>

static_assert(sizeof(RmlVector2f) == sizeof(Rml::Vector2f), "RmlVector2f size mismatch");
static_assert(offsetof(RmlVector2f, x) == offsetof(Rml::Vector2f, x), "RmlVector2f.x offset mismatch");
static_assert(offsetof(RmlVector2f, y) == offsetof(Rml::Vector2f, y), "RmlVector2f.y offset mismatch");

static_assert(sizeof(RmlVector2i) == sizeof(Rml::Vector2i), "RmlVector2i size mismatch");
static_assert(offsetof(RmlVector2i, x) == offsetof(Rml::Vector2i, x), "RmlVector2i.x offset mismatch");
static_assert(offsetof(RmlVector2i, y) == offsetof(Rml::Vector2i, y), "RmlVector2i.y offset mismatch");

static_assert(sizeof(RmlColourb) == sizeof(Rml::ColourbPremultiplied), "RmlColourb size mismatch");
static_assert(sizeof(RmlVertex) == sizeof(Rml::Vertex), "RmlVertex size mismatch");
static_assert(offsetof(RmlVertex, position) == offsetof(Rml::Vertex, position), "RmlVertex.position offset mismatch");
static_assert(offsetof(RmlVertex, colour) == offsetof(Rml::Vertex, colour), "RmlVertex.colour offset mismatch");
static_assert(offsetof(RmlVertex, tex_coord) == offsetof(Rml::Vertex, tex_coord), "RmlVertex.tex_coord offset mismatch");

namespace {

inline char* AllocString(const Rml::String& str) {
    char* out = new char[str.size() + 1];
    std::memcpy(out, str.data(), str.size());
    out[str.size()] = '\0';
    return out;
}

inline RmlElementHandle* AllocElementList(const Rml::ElementList& list, int32_t* out_count) {
    if (out_count)
        *out_count = static_cast<int32_t>(list.size());
    if (list.empty())
        return nullptr;
    auto* arr = new RmlElementHandle[list.size()];
    for (size_t i = 0; i < list.size(); ++i)
        arr[i] = reinterpret_cast<RmlElementHandle>(list[i]);
    return arr;
}

inline void AssignStdStringCallback(void* ctx, const char* data, size_t length) {
    auto* target = static_cast<Rml::String*>(ctx);
    if (target) {
        if (data && length > 0)
            target->assign(data, length);
        else
            target->clear();
    }
}

inline Rml::Context* AsContext(RmlContextHandle h) { return reinterpret_cast<Rml::Context*>(h); }
inline Rml::ElementDocument* AsDocument(RmlDocumentHandle h) { return reinterpret_cast<Rml::ElementDocument*>(h); }
inline Rml::Element* AsElement(RmlElementHandle h) { return reinterpret_cast<Rml::Element*>(h); }
inline Rml::Event* AsEvent(RmlEventHandle h) { return reinterpret_cast<Rml::Event*>(h); }

inline RmlContextHandle ToHandle(Rml::Context* p) { return reinterpret_cast<RmlContextHandle>(p); }
inline RmlDocumentHandle ToHandle(Rml::ElementDocument* p) { return reinterpret_cast<RmlDocumentHandle>(p); }
inline RmlElementHandle ToHandle(Rml::Element* p) { return reinterpret_cast<RmlElementHandle>(p); }
inline RmlEventHandle ToHandle(Rml::Event* p) { return reinterpret_cast<RmlEventHandle>(p); }

inline RmlVector2f ToC(const Rml::Vector2f& v) { return RmlVector2f{v.x, v.y}; }
inline RmlVector2i ToC(const Rml::Vector2i& v) { return RmlVector2i{v.x, v.y}; }
inline Rml::Vector2f FromC(RmlVector2f v) { return Rml::Vector2f{v.x, v.y}; }
inline Rml::Vector2i FromC(RmlVector2i v) { return Rml::Vector2i{v.x, v.y}; }

struct OwnedElementWrapper {
    Rml::ElementPtr ptr;
    explicit OwnedElementWrapper(Rml::ElementPtr p) : ptr(std::move(p)) {}
};

class BridgeRenderInterface final : public Rml::RenderInterface {
public:
    explicit BridgeRenderInterface(const RmlRenderInterfaceCallbacks& cb) : cb_(cb) {}

    Rml::CompiledGeometryHandle CompileGeometry(Rml::Span<const Rml::Vertex> vertices, Rml::Span<const int> indices) override {
        if (!cb_.compile_geometry)
            return 0;
        return static_cast<Rml::CompiledGeometryHandle>(cb_.compile_geometry(
            cb_.user_data,
            reinterpret_cast<const RmlVertex*>(vertices.data()),
            vertices.size(),
            reinterpret_cast<const int32_t*>(indices.data()),
            indices.size()));
    }

    void RenderGeometry(Rml::CompiledGeometryHandle geometry, Rml::Vector2f translation, Rml::TextureHandle texture) override {
        if (cb_.render_geometry)
            cb_.render_geometry(cb_.user_data, static_cast<uintptr_t>(geometry), ToC(translation), static_cast<uintptr_t>(texture));
    }

    void ReleaseGeometry(Rml::CompiledGeometryHandle geometry) override {
        if (cb_.release_geometry)
            cb_.release_geometry(cb_.user_data, static_cast<uintptr_t>(geometry));
    }

    Rml::TextureHandle LoadTexture(Rml::Vector2i& texture_dimensions, const Rml::String& source) override {
        if (!cb_.load_texture)
            return 0;
        RmlVector2i dims{0, 0};
        uintptr_t handle = cb_.load_texture(cb_.user_data, &dims, source.c_str());
        texture_dimensions = FromC(dims);
        return static_cast<Rml::TextureHandle>(handle);
    }

    Rml::TextureHandle GenerateTexture(Rml::Span<const Rml::byte> source, Rml::Vector2i source_dimensions) override {
        if (!cb_.generate_texture)
            return 0;
        return static_cast<Rml::TextureHandle>(cb_.generate_texture(
            cb_.user_data,
            reinterpret_cast<const uint8_t*>(source.data()),
            source.size(),
            ToC(source_dimensions)));
    }

    void ReleaseTexture(Rml::TextureHandle texture) override {
        if (cb_.release_texture)
            cb_.release_texture(cb_.user_data, static_cast<uintptr_t>(texture));
    }

    void EnableScissorRegion(bool enable) override {
        if (cb_.enable_scissor_region)
            cb_.enable_scissor_region(cb_.user_data, enable);
    }

    void SetScissorRegion(Rml::Rectanglei region) override {
        if (cb_.set_scissor_region) {
            RmlRectanglei r{region.Left(), region.Top(), region.Right(), region.Bottom()};
            cb_.set_scissor_region(cb_.user_data, r);
        }
    }

private:
    RmlRenderInterfaceCallbacks cb_;
};

class BridgeSystemInterface final : public Rml::SystemInterface {
public:
    explicit BridgeSystemInterface(const RmlSystemInterfaceCallbacks& cb) : cb_(cb) {}

    double GetElapsedTime() override {
        if (cb_.get_elapsed_time)
            return cb_.get_elapsed_time(cb_.user_data);
        return Rml::SystemInterface::GetElapsedTime();
    }

    int TranslateString(Rml::String& translated, const Rml::String& input) override {
        if (cb_.translate_string)
            return cb_.translate_string(cb_.user_data, input.c_str(), AssignStdStringCallback, &translated);
        return Rml::SystemInterface::TranslateString(translated, input);
    }

    void JoinPath(Rml::String& translated_path, const Rml::String& document_path, const Rml::String& path) override {
        if (cb_.join_path) {
            cb_.join_path(cb_.user_data, document_path.c_str(), path.c_str(), AssignStdStringCallback, &translated_path);
            return;
        }
        Rml::SystemInterface::JoinPath(translated_path, document_path, path);
    }

    bool LogMessage(Rml::Log::Type type, const Rml::String& message) override {
        if (cb_.log_message)
            return cb_.log_message(cb_.user_data, static_cast<int32_t>(type), message.c_str());
        return Rml::SystemInterface::LogMessage(type, message);
    }

    void SetMouseCursor(const Rml::String& cursor_name) override {
        if (cb_.set_mouse_cursor) {
            cb_.set_mouse_cursor(cb_.user_data, cursor_name.c_str());
            return;
        }
        Rml::SystemInterface::SetMouseCursor(cursor_name);
    }

    void SetClipboardText(const Rml::String& text) override {
        if (cb_.set_clipboard_text) {
            cb_.set_clipboard_text(cb_.user_data, text.c_str());
            return;
        }
        Rml::SystemInterface::SetClipboardText(text);
    }

    void GetClipboardText(Rml::String& text) override {
        if (cb_.get_clipboard_text) {
            cb_.get_clipboard_text(cb_.user_data, AssignStdStringCallback, &text);
            return;
        }
        Rml::SystemInterface::GetClipboardText(text);
    }

    void ActivateKeyboard(Rml::Vector2f caret_position, float line_height) override {
        if (cb_.activate_keyboard) {
            cb_.activate_keyboard(cb_.user_data, ToC(caret_position), line_height);
            return;
        }
        Rml::SystemInterface::ActivateKeyboard(caret_position, line_height);
    }

    void DeactivateKeyboard() override {
        if (cb_.deactivate_keyboard) {
            cb_.deactivate_keyboard(cb_.user_data);
            return;
        }
        Rml::SystemInterface::DeactivateKeyboard();
    }

private:
    RmlSystemInterfaceCallbacks cb_;
};

class BridgeFileInterface final : public Rml::FileInterface {
public:
    explicit BridgeFileInterface(const RmlFileInterfaceCallbacks& cb) : cb_(cb) {}

    Rml::FileHandle Open(const Rml::String& path) override {
        if (!cb_.open)
            return 0;
        return static_cast<Rml::FileHandle>(cb_.open(cb_.user_data, path.c_str()));
    }

    void Close(Rml::FileHandle file) override {
        if (cb_.close)
            cb_.close(cb_.user_data, static_cast<uintptr_t>(file));
    }

    size_t Read(void* buffer, size_t size, Rml::FileHandle file) override {
        if (!cb_.read)
            return 0;
        return cb_.read(cb_.user_data, buffer, size, static_cast<uintptr_t>(file));
    }

    bool Seek(Rml::FileHandle file, long offset, int origin) override {
        if (!cb_.seek)
            return false;
        return cb_.seek(cb_.user_data, static_cast<uintptr_t>(file), static_cast<int64_t>(offset), static_cast<int32_t>(origin));
    }

    size_t Tell(Rml::FileHandle file) override {
        if (!cb_.tell)
            return 0;
        return cb_.tell(cb_.user_data, static_cast<uintptr_t>(file));
    }

    size_t Length(Rml::FileHandle file) override {
        if (cb_.length)
            return cb_.length(cb_.user_data, static_cast<uintptr_t>(file));
        return Rml::FileInterface::Length(file);
    }

    bool LoadFile(const Rml::String& path, Rml::String& out_data) override {
        if (cb_.load_file)
            return cb_.load_file(cb_.user_data, path.c_str(), AssignStdStringCallback, &out_data);
        return Rml::FileInterface::LoadFile(path, out_data);
    }

private:
    RmlFileInterfaceCallbacks cb_;
};

class BridgeEventListener final : public Rml::EventListener {
public:
    explicit BridgeEventListener(const RmlEventListenerCallbacks& cb) : cb_(cb) {}

    void ProcessEvent(Rml::Event& event) override {
        if (cb_.process_event)
            cb_.process_event(cb_.user_data, ToHandle(&event));
    }

    void OnAttach(Rml::Element* element) override {
        if (cb_.on_attach)
            cb_.on_attach(cb_.user_data, ToHandle(element));
    }

    void OnDetach(Rml::Element* element) override {
        if (cb_.on_detach)
            cb_.on_detach(cb_.user_data, ToHandle(element));
    }

private:
    RmlEventListenerCallbacks cb_;
};

inline Rml::RenderInterface* AsRenderInterface(RmlRenderInterfaceHandle h) {
    return reinterpret_cast<BridgeRenderInterface*>(h);
}
inline Rml::SystemInterface* AsSystemInterface(RmlSystemInterfaceHandle h) {
    return reinterpret_cast<BridgeSystemInterface*>(h);
}
inline Rml::FileInterface* AsFileInterface(RmlFileInterfaceHandle h) {
    return reinterpret_cast<BridgeFileInterface*>(h);
}
inline Rml::EventListener* AsEventListener(RmlEventListenerHandle h) {
    return reinterpret_cast<BridgeEventListener*>(h);
}

} // namespace

extern "C" {

/* Memory helpers */
void rml_free_string(char* str) {
    delete[] str;
}

void rml_free_element_list(RmlElementHandle* list) {
    delete[] list;
}

/* Core */
bool rml_initialise(void) {
    try {
        return Rml::Initialise();
    } catch (...) {
        return false;
    }
}

void rml_shutdown(void) {
    try {
        Rml::Shutdown();
    } catch (...) {}
}

char* rml_get_version(void) {
    try {
        return AllocString(Rml::GetVersion());
    } catch (...) {
        return nullptr;
    }
}

void rml_set_system_interface(RmlSystemInterfaceHandle system_interface) {
    try {
        Rml::SetSystemInterface(AsSystemInterface(system_interface));
    } catch (...) {}
}

void rml_set_render_interface(RmlRenderInterfaceHandle render_interface) {
    try {
        Rml::SetRenderInterface(AsRenderInterface(render_interface));
    } catch (...) {}
}

void rml_set_file_interface(RmlFileInterfaceHandle file_interface) {
    try {
        Rml::SetFileInterface(AsFileInterface(file_interface));
    } catch (...) {}
}

RmlContextHandle rml_create_context(const char* name, RmlVector2i dimensions, RmlRenderInterfaceHandle render_interface) {
    if (!name)
        return nullptr;
    try {
        return ToHandle(Rml::CreateContext(name, FromC(dimensions), AsRenderInterface(render_interface)));
    } catch (...) {
        return nullptr;
    }
}

bool rml_remove_context(const char* name) {
    if (!name)
        return false;
    try {
        return Rml::RemoveContext(name);
    } catch (...) {
        return false;
    }
}

RmlContextHandle rml_get_context_by_name(const char* name) {
    if (!name)
        return nullptr;
    try {
        return ToHandle(Rml::GetContext(name));
    } catch (...) {
        return nullptr;
    }
}

RmlContextHandle rml_get_context_by_index(int32_t index) {
    try {
        return ToHandle(Rml::GetContext(static_cast<int>(index)));
    } catch (...) {
        return nullptr;
    }
}

int32_t rml_get_num_contexts(void) {
    try {
        return static_cast<int32_t>(Rml::GetNumContexts());
    } catch (...) {
        return 0;
    }
}

bool rml_load_font_face(const char* file_path, bool fallback_face, uint16_t weight, int32_t face_index) {
    if (!file_path)
        return false;
    try {
        return Rml::LoadFontFace(file_path, fallback_face, static_cast<Rml::Style::FontWeight>(weight), static_cast<int>(face_index));
    } catch (...) {
        return false;
    }
}

bool rml_load_font_face_with_style(const char* file_path, const char* family, uint8_t style, uint16_t weight, bool fallback_face, int32_t face_index) {
    if (!file_path || !family)
        return false;
    try {
        return Rml::LoadFontFace(
            file_path,
            family,
            static_cast<Rml::Style::FontStyle>(style),
            static_cast<Rml::Style::FontWeight>(weight),
            fallback_face,
            static_cast<int>(face_index));
    } catch (...) {
        return false;
    }
}

bool rml_load_font_face_from_memory(const uint8_t* data, size_t data_size, const char* family, uint8_t style, uint16_t weight, bool fallback_face, int32_t face_index) {
    if (!data || data_size == 0 || !family)
        return false;
    try {
        Rml::Span<const Rml::byte> span(reinterpret_cast<const Rml::byte*>(data), data_size);
        return Rml::LoadFontFace(
            span,
            family,
            static_cast<Rml::Style::FontStyle>(style),
            static_cast<Rml::Style::FontWeight>(weight),
            fallback_face,
            static_cast<int>(face_index));
    } catch (...) {
        return false;
    }
}

void rml_release_textures(RmlRenderInterfaceHandle render_interface) {
    try {
        Rml::ReleaseTextures(AsRenderInterface(render_interface));
    } catch (...) {}
}

bool rml_release_texture(const char* source, RmlRenderInterfaceHandle render_interface) {
    if (!source)
        return false;
    try {
        return Rml::ReleaseTexture(source, AsRenderInterface(render_interface));
    } catch (...) {
        return false;
    }
}

void rml_release_compiled_geometry(RmlRenderInterfaceHandle render_interface) {
    try {
        Rml::ReleaseCompiledGeometry(AsRenderInterface(render_interface));
    } catch (...) {}
}

void rml_release_font_resources(void) {
    try {
        Rml::ReleaseFontResources();
    } catch (...) {}
}

void rml_release_render_managers(void) {
    try {
        Rml::ReleaseRenderManagers();
    } catch (...) {}
}

/* Bridge interface lifecycle */
RmlRenderInterfaceHandle rml_render_interface_create(const RmlRenderInterfaceCallbacks* callbacks) {
    if (!callbacks)
        return nullptr;
    try {
        return reinterpret_cast<RmlRenderInterfaceHandle>(new BridgeRenderInterface(*callbacks));
    } catch (...) {
        return nullptr;
    }
}

void rml_render_interface_destroy(RmlRenderInterfaceHandle handle) {
    delete reinterpret_cast<BridgeRenderInterface*>(handle);
}

RmlSystemInterfaceHandle rml_system_interface_create(const RmlSystemInterfaceCallbacks* callbacks) {
    if (!callbacks)
        return nullptr;
    try {
        return reinterpret_cast<RmlSystemInterfaceHandle>(new BridgeSystemInterface(*callbacks));
    } catch (...) {
        return nullptr;
    }
}

void rml_system_interface_destroy(RmlSystemInterfaceHandle handle) {
    delete reinterpret_cast<BridgeSystemInterface*>(handle);
}

RmlFileInterfaceHandle rml_file_interface_create(const RmlFileInterfaceCallbacks* callbacks) {
    if (!callbacks)
        return nullptr;
    try {
        return reinterpret_cast<RmlFileInterfaceHandle>(new BridgeFileInterface(*callbacks));
    } catch (...) {
        return nullptr;
    }
}

void rml_file_interface_destroy(RmlFileInterfaceHandle handle) {
    delete reinterpret_cast<BridgeFileInterface*>(handle);
}

RmlEventListenerHandle rml_event_listener_create(const RmlEventListenerCallbacks* callbacks) {
    if (!callbacks)
        return nullptr;
    try {
        return reinterpret_cast<RmlEventListenerHandle>(new BridgeEventListener(*callbacks));
    } catch (...) {
        return nullptr;
    }
}

void rml_event_listener_destroy(RmlEventListenerHandle handle) {
    delete reinterpret_cast<BridgeEventListener*>(handle);
}

/* Context */
const char* rml_context_get_name(RmlContextHandle context) {
    if (!context)
        return nullptr;
    try {
        return AsContext(context)->GetName().c_str();
    } catch (...) {
        return nullptr;
    }
}

void rml_context_set_dimensions(RmlContextHandle context, RmlVector2i dimensions) {
    if (!context)
        return;
    try {
        AsContext(context)->SetDimensions(FromC(dimensions));
    } catch (...) {}
}

RmlVector2i rml_context_get_dimensions(RmlContextHandle context) {
    if (!context)
        return RmlVector2i{0, 0};
    try {
        return ToC(AsContext(context)->GetDimensions());
    } catch (...) {
        return RmlVector2i{0, 0};
    }
}

void rml_context_set_dp_ratio(RmlContextHandle context, float dp_ratio) {
    if (!context)
        return;
    try {
        AsContext(context)->SetDensityIndependentPixelRatio(dp_ratio);
    } catch (...) {}
}

float rml_context_get_dp_ratio(RmlContextHandle context) {
    if (!context)
        return 1.0f;
    try {
        return AsContext(context)->GetDensityIndependentPixelRatio();
    } catch (...) {
        return 1.0f;
    }
}

bool rml_context_update(RmlContextHandle context) {
    if (!context)
        return false;
    try {
        return AsContext(context)->Update();
    } catch (...) {
        return false;
    }
}

bool rml_context_render(RmlContextHandle context) {
    if (!context)
        return false;
    try {
        return AsContext(context)->Render();
    } catch (...) {
        return false;
    }
}

RmlDocumentHandle rml_context_create_document(RmlContextHandle context, const char* instancer_name) {
    if (!context)
        return nullptr;
    try {
        return ToHandle(AsContext(context)->CreateDocument(instancer_name ? instancer_name : "body"));
    } catch (...) {
        return nullptr;
    }
}

RmlDocumentHandle rml_context_load_document(RmlContextHandle context, const char* document_path) {
    if (!context || !document_path)
        return nullptr;
    try {
        return ToHandle(AsContext(context)->LoadDocument(document_path));
    } catch (...) {
        return nullptr;
    }
}

RmlDocumentHandle rml_context_load_document_from_memory(RmlContextHandle context, const char* document_rml, const char* source_url) {
    if (!context || !document_rml)
        return nullptr;
    try {
        return ToHandle(AsContext(context)->LoadDocumentFromMemory(document_rml, source_url ? source_url : "[document from memory]"));
    } catch (...) {
        return nullptr;
    }
}

void rml_context_unload_document(RmlContextHandle context, RmlDocumentHandle document) {
    if (!context || !document)
        return;
    try {
        AsContext(context)->UnloadDocument(AsDocument(document));
    } catch (...) {}
}

void rml_context_unload_all_documents(RmlContextHandle context) {
    if (!context)
        return;
    try {
        AsContext(context)->UnloadAllDocuments();
    } catch (...) {}
}

void rml_context_enable_mouse_cursor(RmlContextHandle context, bool enable) {
    if (!context)
        return;
    try {
        AsContext(context)->EnableMouseCursor(enable);
    } catch (...) {}
}

void rml_context_activate_theme(RmlContextHandle context, const char* theme_name, bool activate) {
    if (!context || !theme_name)
        return;
    try {
        AsContext(context)->ActivateTheme(theme_name, activate);
    } catch (...) {}
}

bool rml_context_is_theme_active(RmlContextHandle context, const char* theme_name) {
    if (!context || !theme_name)
        return false;
    try {
        return AsContext(context)->IsThemeActive(theme_name);
    } catch (...) {
        return false;
    }
}

RmlDocumentHandle rml_context_get_document_by_id(RmlContextHandle context, const char* id) {
    if (!context || !id)
        return nullptr;
    try {
        return ToHandle(AsContext(context)->GetDocument(id));
    } catch (...) {
        return nullptr;
    }
}

RmlDocumentHandle rml_context_get_document_by_index(RmlContextHandle context, int32_t index) {
    if (!context)
        return nullptr;
    try {
        return ToHandle(AsContext(context)->GetDocument(static_cast<int>(index)));
    } catch (...) {
        return nullptr;
    }
}

int32_t rml_context_get_num_documents(RmlContextHandle context) {
    if (!context)
        return 0;
    try {
        return static_cast<int32_t>(AsContext(context)->GetNumDocuments());
    } catch (...) {
        return 0;
    }
}

RmlElementHandle rml_context_get_hover_element(RmlContextHandle context) {
    if (!context)
        return nullptr;
    try {
        return ToHandle(AsContext(context)->GetHoverElement());
    } catch (...) {
        return nullptr;
    }
}

RmlElementHandle rml_context_get_focus_element(RmlContextHandle context) {
    if (!context)
        return nullptr;
    try {
        return ToHandle(AsContext(context)->GetFocusElement());
    } catch (...) {
        return nullptr;
    }
}

RmlElementHandle rml_context_get_root_element(RmlContextHandle context) {
    if (!context)
        return nullptr;
    try {
        return ToHandle(AsContext(context)->GetRootElement());
    } catch (...) {
        return nullptr;
    }
}

RmlElementHandle rml_context_get_element_at_point(RmlContextHandle context, RmlVector2f point, RmlElementHandle ignore_element, RmlElementHandle element) {
    if (!context)
        return nullptr;
    try {
        return ToHandle(AsContext(context)->GetElementAtPoint(FromC(point), AsElement(ignore_element), AsElement(element)));
    } catch (...) {
        return nullptr;
    }
}

void rml_context_pull_document_to_front(RmlContextHandle context, RmlDocumentHandle document) {
    if (!context || !document)
        return;
    try {
        AsContext(context)->PullDocumentToFront(AsDocument(document));
    } catch (...) {}
}

void rml_context_push_document_to_back(RmlContextHandle context, RmlDocumentHandle document) {
    if (!context || !document)
        return;
    try {
        AsContext(context)->PushDocumentToBack(AsDocument(document));
    } catch (...) {}
}

void rml_context_unfocus_document(RmlContextHandle context, RmlDocumentHandle document) {
    if (!context || !document)
        return;
    try {
        AsContext(context)->UnfocusDocument(AsDocument(document));
    } catch (...) {}
}

void rml_context_add_event_listener(RmlContextHandle context, const char* event_name, RmlEventListenerHandle listener, bool in_capture_phase) {
    if (!context || !event_name || !listener)
        return;
    try {
        AsContext(context)->AddEventListener(event_name, AsEventListener(listener), in_capture_phase);
    } catch (...) {}
}

void rml_context_remove_event_listener(RmlContextHandle context, const char* event_name, RmlEventListenerHandle listener, bool in_capture_phase) {
    if (!context || !event_name || !listener)
        return;
    try {
        AsContext(context)->RemoveEventListener(event_name, AsEventListener(listener), in_capture_phase);
    } catch (...) {}
}

bool rml_context_process_key_down(RmlContextHandle context, uint8_t key_identifier, int32_t key_modifier_state) {
    if (!context)
        return true;
    try {
        return AsContext(context)->ProcessKeyDown(static_cast<Rml::Input::KeyIdentifier>(key_identifier), static_cast<int>(key_modifier_state));
    } catch (...) {
        return true;
    }
}

bool rml_context_process_key_up(RmlContextHandle context, uint8_t key_identifier, int32_t key_modifier_state) {
    if (!context)
        return true;
    try {
        return AsContext(context)->ProcessKeyUp(static_cast<Rml::Input::KeyIdentifier>(key_identifier), static_cast<int>(key_modifier_state));
    } catch (...) {
        return true;
    }
}

bool rml_context_process_text_input_char(RmlContextHandle context, uint32_t codepoint) {
    if (!context)
        return true;
    try {
        return AsContext(context)->ProcessTextInput(static_cast<Rml::Character>(codepoint));
    } catch (...) {
        return true;
    }
}

bool rml_context_process_text_input_string(RmlContextHandle context, const char* text) {
    if (!context || !text)
        return true;
    try {
        return AsContext(context)->ProcessTextInput(Rml::String(text));
    } catch (...) {
        return true;
    }
}

bool rml_context_process_mouse_move(RmlContextHandle context, int32_t x, int32_t y, int32_t key_modifier_state) {
    if (!context)
        return true;
    try {
        return AsContext(context)->ProcessMouseMove(static_cast<int>(x), static_cast<int>(y), static_cast<int>(key_modifier_state));
    } catch (...) {
        return true;
    }
}

bool rml_context_process_mouse_button_down(RmlContextHandle context, int32_t button_index, int32_t key_modifier_state) {
    if (!context)
        return true;
    try {
        return AsContext(context)->ProcessMouseButtonDown(static_cast<int>(button_index), static_cast<int>(key_modifier_state));
    } catch (...) {
        return true;
    }
}

bool rml_context_process_mouse_button_up(RmlContextHandle context, int32_t button_index, int32_t key_modifier_state) {
    if (!context)
        return true;
    try {
        return AsContext(context)->ProcessMouseButtonUp(static_cast<int>(button_index), static_cast<int>(key_modifier_state));
    } catch (...) {
        return true;
    }
}

bool rml_context_process_mouse_wheel(RmlContextHandle context, RmlVector2f wheel_delta, int32_t key_modifier_state) {
    if (!context)
        return true;
    try {
        return AsContext(context)->ProcessMouseWheel(FromC(wheel_delta), static_cast<int>(key_modifier_state));
    } catch (...) {
        return true;
    }
}

bool rml_context_process_mouse_leave(RmlContextHandle context) {
    if (!context)
        return true;
    try {
        return AsContext(context)->ProcessMouseLeave();
    } catch (...) {
        return true;
    }
}

bool rml_context_is_mouse_interacting(RmlContextHandle context) {
    if (!context)
        return false;
    try {
        return AsContext(context)->IsMouseInteracting();
    } catch (...) {
        return false;
    }
}

void rml_context_set_default_scroll_behavior(RmlContextHandle context, int32_t scroll_behavior, float speed_factor) {
    if (!context)
        return;
    try {
        AsContext(context)->SetDefaultScrollBehavior(static_cast<Rml::ScrollBehavior>(scroll_behavior), speed_factor);
    } catch (...) {}
}

void rml_context_request_next_update(RmlContextHandle context, double delay) {
    if (!context)
        return;
    try {
        AsContext(context)->RequestNextUpdate(delay);
    } catch (...) {}
}

double rml_context_get_next_update_delay(RmlContextHandle context) {
    if (!context)
        return 0.0;
    try {
        return AsContext(context)->GetNextUpdateDelay();
    } catch (...) {
        return 0.0;
    }
}

/* Owned element helpers */
RmlElementHandle rml_owned_element_get(RmlOwnedElementHandle owned) {
    if (!owned)
        return nullptr;
    auto* wrapper = reinterpret_cast<OwnedElementWrapper*>(owned);
    return ToHandle(wrapper->ptr.get());
}

void rml_owned_element_destroy(RmlOwnedElementHandle owned) {
    delete reinterpret_cast<OwnedElementWrapper*>(owned);
}

/* ElementDocument */
RmlElementHandle rml_document_as_element(RmlDocumentHandle document) {
    return ToHandle(static_cast<Rml::Element*>(AsDocument(document)));
}

RmlContextHandle rml_document_get_context(RmlDocumentHandle document) {
    if (!document)
        return nullptr;
    try {
        return ToHandle(AsDocument(document)->GetContext());
    } catch (...) {
        return nullptr;
    }
}

void rml_document_set_title(RmlDocumentHandle document, const char* title) {
    if (!document)
        return;
    try {
        AsDocument(document)->SetTitle(title ? title : "");
    } catch (...) {}
}

const char* rml_document_get_title(RmlDocumentHandle document) {
    if (!document)
        return nullptr;
    try {
        return AsDocument(document)->GetTitle().c_str();
    } catch (...) {
        return nullptr;
    }
}

const char* rml_document_get_source_url(RmlDocumentHandle document) {
    if (!document)
        return nullptr;
    try {
        return AsDocument(document)->GetSourceURL().c_str();
    } catch (...) {
        return nullptr;
    }
}

void rml_document_reload_style_sheet(RmlDocumentHandle document) {
    if (!document)
        return;
    try {
        AsDocument(document)->ReloadStyleSheet();
    } catch (...) {}
}

void rml_document_pull_to_front(RmlDocumentHandle document) {
    if (!document)
        return;
    try {
        AsDocument(document)->PullToFront();
    } catch (...) {}
}

void rml_document_push_to_back(RmlDocumentHandle document) {
    if (!document)
        return;
    try {
        AsDocument(document)->PushToBack();
    } catch (...) {}
}

void rml_document_show(RmlDocumentHandle document, int32_t modal_flag, int32_t focus_flag, int32_t scroll_flag) {
    if (!document)
        return;
    try {
        AsDocument(document)->Show(
            static_cast<Rml::ModalFlag>(modal_flag),
            static_cast<Rml::FocusFlag>(focus_flag),
            static_cast<Rml::ScrollFlag>(scroll_flag));
    } catch (...) {}
}

void rml_document_hide(RmlDocumentHandle document) {
    if (!document)
        return;
    try {
        AsDocument(document)->Hide();
    } catch (...) {}
}

void rml_document_close(RmlDocumentHandle document) {
    if (!document)
        return;
    try {
        AsDocument(document)->Close();
    } catch (...) {}
}

bool rml_document_is_modal(RmlDocumentHandle document) {
    if (!document)
        return false;
    try {
        return AsDocument(document)->IsModal();
    } catch (...) {
        return false;
    }
}

void rml_document_update_document(RmlDocumentHandle document) {
    if (!document)
        return;
    try {
        AsDocument(document)->UpdateDocument();
    } catch (...) {}
}

RmlOwnedElementHandle rml_document_create_element(RmlDocumentHandle document, const char* name) {
    if (!document || !name)
        return nullptr;
    try {
        Rml::ElementPtr el = AsDocument(document)->CreateElement(name);
        if (!el)
            return nullptr;
        return reinterpret_cast<RmlOwnedElementHandle>(new OwnedElementWrapper(std::move(el)));
    } catch (...) {
        return nullptr;
    }
}

RmlOwnedElementHandle rml_document_create_text_node(RmlDocumentHandle document, const char* text) {
    if (!document)
        return nullptr;
    try {
        Rml::ElementPtr el = AsDocument(document)->CreateTextNode(text ? text : "");
        if (!el)
            return nullptr;
        return reinterpret_cast<RmlOwnedElementHandle>(new OwnedElementWrapper(std::move(el)));
    } catch (...) {
        return nullptr;
    }
}

/* Element */
const char* rml_element_get_tag_name(RmlElementHandle element) {
    if (!element)
        return nullptr;
    try {
        return AsElement(element)->GetTagName().c_str();
    } catch (...) {
        return nullptr;
    }
}

const char* rml_element_get_id(RmlElementHandle element) {
    if (!element)
        return nullptr;
    try {
        return AsElement(element)->GetId().c_str();
    } catch (...) {
        return nullptr;
    }
}

void rml_element_set_id(RmlElementHandle element, const char* id) {
    if (!element)
        return;
    try {
        AsElement(element)->SetId(id ? id : "");
    } catch (...) {}
}

char* rml_element_get_address(RmlElementHandle element, bool include_pseudo_classes, bool include_parents) {
    if (!element)
        return nullptr;
    try {
        return AllocString(AsElement(element)->GetAddress(include_pseudo_classes, include_parents));
    } catch (...) {
        return nullptr;
    }
}

void rml_element_set_class(RmlElementHandle element, const char* class_name, bool activate) {
    if (!element || !class_name)
        return;
    try {
        AsElement(element)->SetClass(class_name, activate);
    } catch (...) {}
}

bool rml_element_is_class_set(RmlElementHandle element, const char* class_name) {
    if (!element || !class_name)
        return false;
    try {
        return AsElement(element)->IsClassSet(class_name);
    } catch (...) {
        return false;
    }
}

void rml_element_set_class_names(RmlElementHandle element, const char* class_names) {
    if (!element)
        return;
    try {
        AsElement(element)->SetClassNames(class_names ? class_names : "");
    } catch (...) {}
}

char* rml_element_get_class_names(RmlElementHandle element) {
    if (!element)
        return nullptr;
    try {
        return AllocString(AsElement(element)->GetClassNames());
    } catch (...) {
        return nullptr;
    }
}

void rml_element_set_pseudo_class(RmlElementHandle element, const char* pseudo_class, bool activate) {
    if (!element || !pseudo_class)
        return;
    try {
        AsElement(element)->SetPseudoClass(pseudo_class, activate);
    } catch (...) {}
}

bool rml_element_is_pseudo_class_set(RmlElementHandle element, const char* pseudo_class) {
    if (!element || !pseudo_class)
        return false;
    try {
        return AsElement(element)->IsPseudoClassSet(pseudo_class);
    } catch (...) {
        return false;
    }
}

bool rml_element_set_property(RmlElementHandle element, const char* name, const char* value) {
    if (!element || !name || !value)
        return false;
    try {
        return AsElement(element)->SetProperty(name, value);
    } catch (...) {
        return false;
    }
}

void rml_element_remove_property(RmlElementHandle element, const char* name) {
    if (!element || !name)
        return;
    try {
        AsElement(element)->RemoveProperty(name);
    } catch (...) {}
}

char* rml_element_get_property_string(RmlElementHandle element, const char* name) {
    if (!element || !name)
        return nullptr;
    try {
        const Rml::Property* prop = AsElement(element)->GetProperty(name);
        if (!prop)
            return nullptr;
        return AllocString(prop->ToString());
    } catch (...) {
        return nullptr;
    }
}

void rml_element_set_attribute_string(RmlElementHandle element, const char* name, const char* value) {
    if (!element || !name)
        return;
    try {
        AsElement(element)->SetAttribute(name, Rml::String(value ? value : ""));
    } catch (...) {}
}

void rml_element_set_attribute_int(RmlElementHandle element, const char* name, int32_t value) {
    if (!element || !name)
        return;
    try {
        AsElement(element)->SetAttribute(name, static_cast<int>(value));
    } catch (...) {}
}

void rml_element_set_attribute_float(RmlElementHandle element, const char* name, float value) {
    if (!element || !name)
        return;
    try {
        AsElement(element)->SetAttribute(name, value);
    } catch (...) {}
}

void rml_element_set_attribute_bool(RmlElementHandle element, const char* name, bool value) {
    if (!element || !name)
        return;
    try {
        AsElement(element)->SetAttribute(name, value);
    } catch (...) {}
}

char* rml_element_get_attribute_string(RmlElementHandle element, const char* name, const char* default_value) {
    if (!element || !name)
        return AllocString(default_value ? default_value : "");
    try {
        return AllocString(AsElement(element)->GetAttribute<Rml::String>(name, Rml::String(default_value ? default_value : "")));
    } catch (...) {
        return nullptr;
    }
}

int32_t rml_element_get_attribute_int(RmlElementHandle element, const char* name, int32_t default_value) {
    if (!element || !name)
        return default_value;
    try {
        return static_cast<int32_t>(AsElement(element)->GetAttribute<int>(name, static_cast<int>(default_value)));
    } catch (...) {
        return default_value;
    }
}

float rml_element_get_attribute_float(RmlElementHandle element, const char* name, float default_value) {
    if (!element || !name)
        return default_value;
    try {
        return AsElement(element)->GetAttribute<float>(name, default_value);
    } catch (...) {
        return default_value;
    }
}

bool rml_element_get_attribute_bool(RmlElementHandle element, const char* name, bool default_value) {
    if (!element || !name)
        return default_value;
    try {
        return AsElement(element)->GetAttribute<bool>(name, default_value);
    } catch (...) {
        return default_value;
    }
}

bool rml_element_has_attribute(RmlElementHandle element, const char* name) {
    if (!element || !name)
        return false;
    try {
        return AsElement(element)->HasAttribute(name);
    } catch (...) {
        return false;
    }
}

void rml_element_remove_attribute(RmlElementHandle element, const char* name) {
    if (!element || !name)
        return;
    try {
        AsElement(element)->RemoveAttribute(name);
    } catch (...) {}
}

int32_t rml_element_get_num_attributes(RmlElementHandle element) {
    if (!element)
        return 0;
    try {
        return static_cast<int32_t>(AsElement(element)->GetNumAttributes());
    } catch (...) {
        return 0;
    }
}

char* rml_element_get_inner_rml(RmlElementHandle element) {
    if (!element)
        return nullptr;
    try {
        return AllocString(AsElement(element)->GetInnerRML());
    } catch (...) {
        return nullptr;
    }
}

void rml_element_set_inner_rml(RmlElementHandle element, const char* rml) {
    if (!element)
        return;
    try {
        AsElement(element)->SetInnerRML(rml ? rml : "");
    } catch (...) {}
}

bool rml_element_is_visible(RmlElementHandle element, bool include_ancestors) {
    if (!element)
        return false;
    try {
        return AsElement(element)->IsVisible(include_ancestors);
    } catch (...) {
        return false;
    }
}

float rml_element_get_z_index(RmlElementHandle element) {
    if (!element)
        return 0.0f;
    try {
        return AsElement(element)->GetZIndex();
    } catch (...) {
        return 0.0f;
    }
}

RmlVector2f rml_element_get_absolute_offset(RmlElementHandle element, int32_t box_area) {
    if (!element)
        return RmlVector2f{0.0f, 0.0f};
    try {
        return ToC(AsElement(element)->GetAbsoluteOffset(static_cast<Rml::BoxArea>(box_area)));
    } catch (...) {
        return RmlVector2f{0.0f, 0.0f};
    }
}

RmlVector2f rml_element_get_relative_offset(RmlElementHandle element, int32_t box_area) {
    if (!element)
        return RmlVector2f{0.0f, 0.0f};
    try {
        return ToC(AsElement(element)->GetRelativeOffset(static_cast<Rml::BoxArea>(box_area)));
    } catch (...) {
        return RmlVector2f{0.0f, 0.0f};
    }
}

float rml_element_get_absolute_left(RmlElementHandle element) {
    if (!element) return 0.0f;
    try { return AsElement(element)->GetAbsoluteLeft(); } catch (...) { return 0.0f; }
}

float rml_element_get_absolute_top(RmlElementHandle element) {
    if (!element) return 0.0f;
    try { return AsElement(element)->GetAbsoluteTop(); } catch (...) { return 0.0f; }
}

float rml_element_get_client_left(RmlElementHandle element) {
    if (!element) return 0.0f;
    try { return AsElement(element)->GetClientLeft(); } catch (...) { return 0.0f; }
}

float rml_element_get_client_top(RmlElementHandle element) {
    if (!element) return 0.0f;
    try { return AsElement(element)->GetClientTop(); } catch (...) { return 0.0f; }
}

float rml_element_get_client_width(RmlElementHandle element) {
    if (!element) return 0.0f;
    try { return AsElement(element)->GetClientWidth(); } catch (...) { return 0.0f; }
}

float rml_element_get_client_height(RmlElementHandle element) {
    if (!element) return 0.0f;
    try { return AsElement(element)->GetClientHeight(); } catch (...) { return 0.0f; }
}

float rml_element_get_offset_left(RmlElementHandle element) {
    if (!element) return 0.0f;
    try { return AsElement(element)->GetOffsetLeft(); } catch (...) { return 0.0f; }
}

float rml_element_get_offset_top(RmlElementHandle element) {
    if (!element) return 0.0f;
    try { return AsElement(element)->GetOffsetTop(); } catch (...) { return 0.0f; }
}

float rml_element_get_offset_width(RmlElementHandle element) {
    if (!element) return 0.0f;
    try { return AsElement(element)->GetOffsetWidth(); } catch (...) { return 0.0f; }
}

float rml_element_get_offset_height(RmlElementHandle element) {
    if (!element) return 0.0f;
    try { return AsElement(element)->GetOffsetHeight(); } catch (...) { return 0.0f; }
}

float rml_element_get_scroll_left(RmlElementHandle element) {
    if (!element) return 0.0f;
    try { return AsElement(element)->GetScrollLeft(); } catch (...) { return 0.0f; }
}

void rml_element_set_scroll_left(RmlElementHandle element, float scroll_left) {
    if (!element) return;
    try { AsElement(element)->SetScrollLeft(scroll_left); } catch (...) {}
}

float rml_element_get_scroll_top(RmlElementHandle element) {
    if (!element) return 0.0f;
    try { return AsElement(element)->GetScrollTop(); } catch (...) { return 0.0f; }
}

void rml_element_set_scroll_top(RmlElementHandle element, float scroll_top) {
    if (!element) return;
    try { AsElement(element)->SetScrollTop(scroll_top); } catch (...) {}
}

float rml_element_get_scroll_width(RmlElementHandle element) {
    if (!element) return 0.0f;
    try { return AsElement(element)->GetScrollWidth(); } catch (...) { return 0.0f; }
}

float rml_element_get_scroll_height(RmlElementHandle element) {
    if (!element) return 0.0f;
    try { return AsElement(element)->GetScrollHeight(); } catch (...) { return 0.0f; }
}

void rml_element_scroll_into_view(RmlElementHandle element, bool align_with_top) {
    if (!element) return;
    try { AsElement(element)->ScrollIntoView(align_with_top); } catch (...) {}
}

void rml_element_scroll_into_view_options(RmlElementHandle element, RmlScrollIntoViewOptions options) {
    if (!element) return;
    try {
        Rml::ScrollIntoViewOptions opts(
            static_cast<Rml::ScrollAlignment>(options.vertical),
            static_cast<Rml::ScrollAlignment>(options.horizontal),
            static_cast<Rml::ScrollBehavior>(options.behavior),
            static_cast<Rml::ScrollParentage>(options.parentage));
        AsElement(element)->ScrollIntoView(opts);
    } catch (...) {}
}

void rml_element_scroll_to(RmlElementHandle element, RmlVector2f offset, int32_t behavior) {
    if (!element) return;
    try { AsElement(element)->ScrollTo(FromC(offset), static_cast<Rml::ScrollBehavior>(behavior)); } catch (...) {}
}

bool rml_element_is_point_within_element(RmlElementHandle element, RmlVector2f point) {
    if (!element) return false;
    try { return AsElement(element)->IsPointWithinElement(FromC(point)); } catch (...) { return false; }
}

bool rml_element_focus(RmlElementHandle element, bool focus_visible) {
    if (!element) return false;
    try { return AsElement(element)->Focus(focus_visible); } catch (...) { return false; }
}

void rml_element_blur(RmlElementHandle element) {
    if (!element) return;
    try { AsElement(element)->Blur(); } catch (...) {}
}

void rml_element_click(RmlElementHandle element) {
    if (!element) return;
    try { AsElement(element)->Click(); } catch (...) {}
}

void rml_element_add_event_listener(RmlElementHandle element, const char* event_name, RmlEventListenerHandle listener, bool in_capture_phase) {
    if (!element || !event_name || !listener) return;
    try { AsElement(element)->AddEventListener(event_name, AsEventListener(listener), in_capture_phase); } catch (...) {}
}

void rml_element_remove_event_listener(RmlElementHandle element, const char* event_name, RmlEventListenerHandle listener, bool in_capture_phase) {
    if (!element || !event_name || !listener) return;
    try { AsElement(element)->RemoveEventListener(event_name, AsEventListener(listener), in_capture_phase); } catch (...) {}
}

void rml_element_add_event_listener_by_id(RmlElementHandle element, uint16_t event_id, RmlEventListenerHandle listener, bool in_capture_phase) {
    if (!element || !listener) return;
    try { AsElement(element)->AddEventListener(static_cast<Rml::EventId>(event_id), AsEventListener(listener), in_capture_phase); } catch (...) {}
}

void rml_element_remove_event_listener_by_id(RmlElementHandle element, uint16_t event_id, RmlEventListenerHandle listener, bool in_capture_phase) {
    if (!element || !listener) return;
    try { AsElement(element)->RemoveEventListener(static_cast<Rml::EventId>(event_id), AsEventListener(listener), in_capture_phase); } catch (...) {}
}

RmlDocumentHandle rml_element_get_owner_document(RmlElementHandle element) {
    if (!element) return nullptr;
    try { return ToHandle(AsElement(element)->GetOwnerDocument()); } catch (...) { return nullptr; }
}

RmlContextHandle rml_element_get_context(RmlElementHandle element) {
    if (!element) return nullptr;
    try { return ToHandle(AsElement(element)->GetContext()); } catch (...) { return nullptr; }
}

RmlElementHandle rml_element_get_parent_node(RmlElementHandle element) {
    if (!element) return nullptr;
    try { return ToHandle(AsElement(element)->GetParentNode()); } catch (...) { return nullptr; }
}

RmlElementHandle rml_element_closest(RmlElementHandle element, const char* selectors) {
    if (!element || !selectors) return nullptr;
    try { return ToHandle(AsElement(element)->Closest(selectors)); } catch (...) { return nullptr; }
}

RmlElementHandle rml_element_get_next_sibling(RmlElementHandle element) {
    if (!element) return nullptr;
    try { return ToHandle(AsElement(element)->GetNextSibling()); } catch (...) { return nullptr; }
}

RmlElementHandle rml_element_get_previous_sibling(RmlElementHandle element) {
    if (!element) return nullptr;
    try { return ToHandle(AsElement(element)->GetPreviousSibling()); } catch (...) { return nullptr; }
}

RmlElementHandle rml_element_get_first_child(RmlElementHandle element) {
    if (!element) return nullptr;
    try { return ToHandle(AsElement(element)->GetFirstChild()); } catch (...) { return nullptr; }
}

RmlElementHandle rml_element_get_last_child(RmlElementHandle element) {
    if (!element) return nullptr;
    try { return ToHandle(AsElement(element)->GetLastChild()); } catch (...) { return nullptr; }
}

RmlElementHandle rml_element_get_child(RmlElementHandle element, int32_t index) {
    if (!element) return nullptr;
    try { return ToHandle(AsElement(element)->GetChild(static_cast<int>(index))); } catch (...) { return nullptr; }
}

int32_t rml_element_get_num_children(RmlElementHandle element, bool include_non_dom_elements) {
    if (!element) return 0;
    try { return static_cast<int32_t>(AsElement(element)->GetNumChildren(include_non_dom_elements)); } catch (...) { return 0; }
}

bool rml_element_has_child_nodes(RmlElementHandle element) {
    if (!element) return false;
    try { return AsElement(element)->HasChildNodes(); } catch (...) { return false; }
}

bool rml_element_contains(RmlElementHandle element, RmlElementHandle other) {
    if (!element || !other) return false;
    try { return AsElement(element)->Contains(AsElement(other)); } catch (...) { return false; }
}

bool rml_element_matches(RmlElementHandle element, const char* selector) {
    if (!element || !selector) return false;
    try { return AsElement(element)->Matches(selector); } catch (...) { return false; }
}

RmlElementHandle rml_element_get_element_by_id(RmlElementHandle element, const char* id) {
    if (!element || !id) return nullptr;
    try { return ToHandle(AsElement(element)->GetElementById(id)); } catch (...) { return nullptr; }
}

RmlElementHandle rml_element_query_selector(RmlElementHandle element, const char* selector) {
    if (!element || !selector) return nullptr;
    try { return ToHandle(AsElement(element)->QuerySelector(selector)); } catch (...) { return nullptr; }
}

RmlElementHandle* rml_element_get_elements_by_tag_name(RmlElementHandle element, const char* tag, int32_t* out_count) {
    if (out_count) *out_count = 0;
    if (!element || !tag) return nullptr;
    try {
        Rml::ElementList elements;
        AsElement(element)->GetElementsByTagName(elements, tag);
        return AllocElementList(elements, out_count);
    } catch (...) {
        return nullptr;
    }
}

RmlElementHandle* rml_element_get_elements_by_class_name(RmlElementHandle element, const char* class_name, int32_t* out_count) {
    if (out_count) *out_count = 0;
    if (!element || !class_name) return nullptr;
    try {
        Rml::ElementList elements;
        AsElement(element)->GetElementsByClassName(elements, class_name);
        return AllocElementList(elements, out_count);
    } catch (...) {
        return nullptr;
    }
}

RmlElementHandle* rml_element_query_selector_all(RmlElementHandle element, const char* selector, int32_t* out_count) {
    if (out_count) *out_count = 0;
    if (!element || !selector) return nullptr;
    try {
        Rml::ElementList elements;
        AsElement(element)->QuerySelectorAll(elements, selector);
        return AllocElementList(elements, out_count);
    } catch (...) {
        return nullptr;
    }
}

RmlElementHandle rml_element_append_child(RmlElementHandle element, RmlOwnedElementHandle child, bool dom_element) {
    if (!element || !child)
        return nullptr;
    auto* wrapper = reinterpret_cast<OwnedElementWrapper*>(child);
    try {
        Rml::Element* result = AsElement(element)->AppendChild(std::move(wrapper->ptr), dom_element);
        delete wrapper;
        return ToHandle(result);
    } catch (...) {
        delete wrapper;
        return nullptr;
    }
}

RmlElementHandle rml_element_insert_before(RmlElementHandle element, RmlOwnedElementHandle child, RmlElementHandle adjacent_element) {
    if (!element || !child)
        return nullptr;
    auto* wrapper = reinterpret_cast<OwnedElementWrapper*>(child);
    try {
        Rml::Element* result = AsElement(element)->InsertBefore(std::move(wrapper->ptr), AsElement(adjacent_element));
        delete wrapper;
        return ToHandle(result);
    } catch (...) {
        delete wrapper;
        return nullptr;
    }
}

RmlOwnedElementHandle rml_element_remove_child(RmlElementHandle element, RmlElementHandle child) {
    if (!element || !child)
        return nullptr;
    try {
        Rml::ElementPtr removed = AsElement(element)->RemoveChild(AsElement(child));
        if (!removed)
            return nullptr;
        return reinterpret_cast<RmlOwnedElementHandle>(new OwnedElementWrapper(std::move(removed)));
    } catch (...) {
        return nullptr;
    }
}

/* Event */
int32_t rml_event_get_phase(RmlEventHandle event) {
    if (!event) return 0;
    try { return static_cast<int32_t>(AsEvent(event)->GetPhase()); } catch (...) { return 0; }
}

RmlElementHandle rml_event_get_current_element(RmlEventHandle event) {
    if (!event) return nullptr;
    try { return ToHandle(AsEvent(event)->GetCurrentElement()); } catch (...) { return nullptr; }
}

RmlElementHandle rml_event_get_target_element(RmlEventHandle event) {
    if (!event) return nullptr;
    try { return ToHandle(AsEvent(event)->GetTargetElement()); } catch (...) { return nullptr; }
}

const char* rml_event_get_type(RmlEventHandle event) {
    if (!event) return nullptr;
    try { return AsEvent(event)->GetType().c_str(); } catch (...) { return nullptr; }
}

uint16_t rml_event_get_id(RmlEventHandle event) {
    if (!event) return 0;
    try { return static_cast<uint16_t>(AsEvent(event)->GetId()); } catch (...) { return 0; }
}

void rml_event_stop_propagation(RmlEventHandle event) {
    if (!event) return;
    try { AsEvent(event)->StopPropagation(); } catch (...) {}
}

void rml_event_stop_immediate_propagation(RmlEventHandle event) {
    if (!event) return;
    try { AsEvent(event)->StopImmediatePropagation(); } catch (...) {}
}

bool rml_event_is_interruptible(RmlEventHandle event) {
    if (!event) return false;
    try { return AsEvent(event)->IsInterruptible(); } catch (...) { return false; }
}

bool rml_event_is_propagating(RmlEventHandle event) {
    if (!event) return false;
    try { return AsEvent(event)->IsPropagating(); } catch (...) { return false; }
}

bool rml_event_is_immediate_propagating(RmlEventHandle event) {
    if (!event) return false;
    try { return AsEvent(event)->IsImmediatePropagating(); } catch (...) { return false; }
}

RmlVector2f rml_event_get_unprojected_mouse_screen_pos(RmlEventHandle event) {
    if (!event) return RmlVector2f{0.0f, 0.0f};
    try { return ToC(AsEvent(event)->GetUnprojectedMouseScreenPos()); } catch (...) { return RmlVector2f{0.0f, 0.0f}; }
}

char* rml_event_get_parameter_string(RmlEventHandle event, const char* key, const char* default_value) {
    if (!event || !key)
        return AllocString(default_value ? default_value : "");
    try {
        return AllocString(AsEvent(event)->GetParameter<Rml::String>(key, Rml::String(default_value ? default_value : "")));
    } catch (...) {
        return nullptr;
    }
}

int32_t rml_event_get_parameter_int(RmlEventHandle event, const char* key, int32_t default_value) {
    if (!event || !key) return default_value;
    try { return static_cast<int32_t>(AsEvent(event)->GetParameter<int>(key, static_cast<int>(default_value))); } catch (...) { return default_value; }
}

float rml_event_get_parameter_float(RmlEventHandle event, const char* key, float default_value) {
    if (!event || !key) return default_value;
    try { return AsEvent(event)->GetParameter<float>(key, default_value); } catch (...) { return default_value; }
}

bool rml_event_get_parameter_bool(RmlEventHandle event, const char* key, bool default_value) {
    if (!event || !key) return default_value;
    try { return AsEvent(event)->GetParameter<bool>(key, default_value); } catch (...) { return default_value; }
}

/* Debugger */
bool rml_debugger_initialise(RmlContextHandle host_context) {
    if (!host_context)
        return false;
    try {
        return Rml::Debugger::Initialise(AsContext(host_context));
    } catch (...) {
        return false;
    }
}

void rml_debugger_shutdown(void) {
    try {
        Rml::Debugger::Shutdown();
    } catch (...) {}
}

bool rml_debugger_set_context(RmlContextHandle context) {
    try {
        return Rml::Debugger::SetContext(AsContext(context));
    } catch (...) {
        return false;
    }
}

void rml_debugger_set_visible(bool visibility) {
    try {
        Rml::Debugger::SetVisible(visibility);
    } catch (...) {}
}

bool rml_debugger_is_visible(void) {
    try {
        return Rml::Debugger::IsVisible();
    } catch (...) {
        return false;
    }
}

} // extern "C"
