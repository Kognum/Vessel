#include "effekseer_c.h"

#include <Effekseer.h>
#include <Effekseer/Material/Effekseer.MaterialFile.h>
#include <EffekseerRendererCommon/EffekseerRenderer.CommonUtils.h>
#include <EffekseerRendererCommon/EffekseerRenderer.ModelRendererBase.h>
#include <EffekseerRendererCommon/EffekseerRenderer.RenderStateBase.h>
#include <EffekseerRendererCommon/EffekseerRenderer.Renderer.h>
#include <EffekseerRendererCommon/EffekseerRenderer.Renderer_Impl.h>
#include <EffekseerRendererCommon/EffekseerRenderer.RibbonRendererBase.h>
#include <EffekseerRendererCommon/EffekseerRenderer.RingRendererBase.h>
#include <EffekseerRendererCommon/EffekseerRenderer.ShaderBase.h>
#include <EffekseerRendererCommon/EffekseerRenderer.SpriteRendererBase.h>
#include <EffekseerRendererCommon/EffekseerRenderer.StandardRenderer.h>
#include <EffekseerRendererCommon/EffekseerRenderer.TrackRendererBase.h>
#include <EffekseerRendererCommon/ModelLoader.h>
#include <EffekseerRendererCommon/TextureLoader.h>
#include <EffekseerRendererCommon/VertexBuffer.h>

#include <algorithm>
#include <atomic>
#include <cstddef>
#include <cstring>
#include <memory>
#include <string>
#include <vector>

static_assert(sizeof(EfkVector2f) == sizeof(Effekseer::Vector2D), "EfkVector2f size mismatch");
static_assert(sizeof(EfkVector3f) == sizeof(Effekseer::Vector3D), "EfkVector3f size mismatch");
static_assert(sizeof(EfkColor) == sizeof(Effekseer::Color), "EfkColor size mismatch");
static_assert(sizeof(EfkRectF) == sizeof(Effekseer::RectF), "EfkRectF size mismatch");
static_assert(sizeof(EfkMatrix43) == sizeof(Effekseer::Matrix43), "EfkMatrix43 size mismatch");
static_assert(sizeof(EfkMatrix44) == sizeof(Effekseer::Matrix44), "EfkMatrix44 size mismatch");

static_assert(sizeof(EfkSimpleVertex) == sizeof(EffekseerRenderer::SimpleVertex), "EfkSimpleVertex size mismatch");
static_assert(offsetof(EfkSimpleVertex, uv) == offsetof(EffekseerRenderer::SimpleVertex, UV), "EfkSimpleVertex.uv offset mismatch");
static_assert(sizeof(EfkLightingVertex) == sizeof(EffekseerRenderer::LightingVertex), "EfkLightingVertex size mismatch");
static_assert(offsetof(EfkLightingVertex, uv2) == offsetof(EffekseerRenderer::LightingVertex, UV2), "EfkLightingVertex.uv2 offset mismatch");
static_assert(sizeof(EfkAdvancedSimpleVertex) == sizeof(EffekseerRenderer::AdvancedSimpleVertex), "EfkAdvancedSimpleVertex size mismatch");
static_assert(sizeof(EfkAdvancedLightingVertex) == sizeof(EffekseerRenderer::AdvancedLightingVertex), "EfkAdvancedLightingVertex size mismatch");
static_assert(sizeof(EfkDynamicVertex) == sizeof(EffekseerRenderer::DynamicVertex), "EfkDynamicVertex size mismatch");
static_assert(sizeof(EfkModelVertex) == sizeof(Effekseer::Model::Vertex), "EfkModelVertex size mismatch");
static_assert(sizeof(EfkModelFace) == sizeof(Effekseer::Model::Face), "EfkModelFace size mismatch");

namespace {

constexpr int32_t kModelInstanceCount = 40;
std::atomic<uint64_t> g_next_buffer_id{1};

/* UTF-8 <-> UTF-16 helpers (full Unicode including surrogate pairs) */
inline std::u16string Utf8ToUtf16(const char* src) {
    std::u16string out;
    if (!src || !*src)
        return out;

    const auto* p = reinterpret_cast<const uint8_t*>(src);
    while (*p) {
        uint32_t cp = 0;
        uint8_t b0 = *p++;
        if (b0 < 0x80) {
            cp = b0;
        } else if ((b0 & 0xE0) == 0xC0) {
            if (!*p) break;
            cp = ((b0 & 0x1F) << 6) | (*p++ & 0x3F);
        } else if ((b0 & 0xF0) == 0xE0) {
            if (!p[0] || !p[1]) break;
            cp = ((b0 & 0x0F) << 12) | ((p[0] & 0x3F) << 6) | (p[1] & 0x3F);
            p += 2;
        } else if ((b0 & 0xF8) == 0xF0) {
            if (!p[0] || !p[1] || !p[2]) break;
            cp = ((b0 & 0x07) << 18) | ((p[0] & 0x3F) << 12) | ((p[1] & 0x3F) << 6) | (p[2] & 0x3F);
            p += 3;
        } else {
            cp = 0xFFFD;
        }

        if (cp <= 0xFFFF) {
            out.push_back(static_cast<char16_t>(cp));
        } else {
            cp -= 0x10000;
            out.push_back(static_cast<char16_t>(0xD800 | (cp >> 10)));
            out.push_back(static_cast<char16_t>(0xDC00 | (cp & 0x3FF)));
        }
    }
    return out;
}

inline std::string Utf16ToUtf8(const char16_t* src) {
    std::string out;
    if (!src || !*src)
        return out;

    const char16_t* p = src;
    while (*p) {
        uint32_t cp = *p++;
        if (cp >= 0xD800 && cp <= 0xDBFF && *p >= 0xDC00 && *p <= 0xDFFF) {
            uint32_t low = *p++;
            cp = 0x10000 + (((cp - 0xD800) << 10) | (low - 0xDC00));
        }

        if (cp < 0x80) {
            out.push_back(static_cast<char>(cp));
        } else if (cp < 0x800) {
            out.push_back(static_cast<char>(0xC0 | (cp >> 6)));
            out.push_back(static_cast<char>(0x80 | (cp & 0x3F)));
        } else if (cp < 0x10000) {
            out.push_back(static_cast<char>(0xE0 | (cp >> 12)));
            out.push_back(static_cast<char>(0x80 | ((cp >> 6) & 0x3F)));
            out.push_back(static_cast<char>(0x80 | (cp & 0x3F)));
        } else {
            out.push_back(static_cast<char>(0xF0 | (cp >> 18)));
            out.push_back(static_cast<char>(0x80 | ((cp >> 12) & 0x3F)));
            out.push_back(static_cast<char>(0x80 | ((cp >> 6) & 0x3F)));
            out.push_back(static_cast<char>(0x80 | (cp & 0x3F)));
        }
    }
    return out;
}

inline char* AllocString(const std::string& str) {
    char* out = new char[str.size() + 1];
    std::memcpy(out, str.data(), str.size());
    out[str.size()] = '\0';
    return out;
}

inline char* AllocUtf8FromUtf16(const char16_t* str) {
    if (!str)
        return nullptr;
    return AllocString(Utf16ToUtf8(str));
}

/* POD conversion helpers */
inline EfkVector3f ToC(const Effekseer::Vector3D& v) { return {v.X, v.Y, v.Z}; }
inline Effekseer::Vector3D FromC(EfkVector3f v) { return {v.x, v.y, v.z}; }
inline EfkColor ToC(const Effekseer::Color& c) { return {c.R, c.G, c.B, c.A}; }
inline Effekseer::Color FromC(EfkColor c) { return {c.r, c.g, c.b, c.a}; }

inline EfkMatrix43 ToC(const Effekseer::Matrix43& m) {
    EfkMatrix43 r{};
    std::memcpy(r.values, m.Value, sizeof(r.values));
    return r;
}

inline Effekseer::Matrix43 FromC(const EfkMatrix43& m) {
    Effekseer::Matrix43 r{};
    std::memcpy(r.Value, m.values, sizeof(r.Value));
    return r;
}

inline EfkMatrix44 ToC(const Effekseer::Matrix44& m) {
    EfkMatrix44 r{};
    std::memcpy(r.values, m.Values, sizeof(r.values));
    return r;
}

inline Effekseer::Matrix44 FromC(const EfkMatrix44& m) {
    Effekseer::Matrix44 r{};
    std::memcpy(r.Values, m.values, sizeof(r.Values));
    return r;
}

inline Effekseer::Manager::DrawParameter FromCDrawParam(const EfkDrawParameter* p) {
    Effekseer::Manager::DrawParameter d;
    if (p) {
        d.ViewProjectionMatrix = FromC(p->view_projection_matrix);
        d.RenderingCoordinateMatrix = FromC(p->rendering_coordinate_matrix);
        d.ZNear = p->z_near;
        d.ZFar = p->z_far;
        d.CameraPosition = FromC(p->camera_position);
        d.CameraFrontDirection = FromC(p->camera_front_direction);
        d.CameraCullingMask = p->camera_culling_mask;
        d.IsSortingEffectsEnabled = p->is_sorting_effects_enabled != 0;
    }
    return d;
}

/* Handle casting helpers */
inline Effekseer::Manager* AsManager(EfkManagerHandle h) { return reinterpret_cast<Effekseer::Manager*>(h); }
inline Effekseer::Setting* AsSetting(EfkSettingHandle h) { return reinterpret_cast<Effekseer::Setting*>(h); }
inline Effekseer::Effect* AsEffect(EfkEffectHandle h) { return reinterpret_cast<Effekseer::Effect*>(h); }
inline Effekseer::EffectNode* AsEffectNode(EfkEffectNodeHandle h) { return reinterpret_cast<Effekseer::EffectNode*>(h); }
inline Effekseer::FileInterface* AsFileInterface(EfkFileInterfaceHandle h) { return reinterpret_cast<Effekseer::FileInterface*>(h); }
inline Effekseer::EffectLoader* AsEffectLoader(EfkEffectLoaderHandle h) { return reinterpret_cast<Effekseer::EffectLoader*>(h); }
inline Effekseer::TextureLoader* AsTextureLoader(EfkTextureLoaderHandle h) { return reinterpret_cast<Effekseer::TextureLoader*>(h); }
inline Effekseer::ModelLoader* AsModelLoader(EfkModelLoaderHandle h) { return reinterpret_cast<Effekseer::ModelLoader*>(h); }
inline Effekseer::MaterialLoader* AsMaterialLoader(EfkMaterialLoaderHandle h) { return reinterpret_cast<Effekseer::MaterialLoader*>(h); }
inline Effekseer::CurveLoader* AsCurveLoader(EfkCurveLoaderHandle h) { return reinterpret_cast<Effekseer::CurveLoader*>(h); }
inline Effekseer::VectorFieldLoader* AsVectorFieldLoader(EfkVectorFieldLoaderHandle h) { return reinterpret_cast<Effekseer::VectorFieldLoader*>(h); }
inline Effekseer::SoundLoader* AsSoundLoader(EfkSoundLoaderHandle h) { return reinterpret_cast<Effekseer::SoundLoader*>(h); }
inline Effekseer::SoundPlayer* AsSoundPlayer(EfkSoundPlayerHandle h) { return reinterpret_cast<Effekseer::SoundPlayer*>(h); }
inline Effekseer::Texture* AsTexture(EfkTextureHandle h) { return reinterpret_cast<Effekseer::Texture*>(h); }
inline Effekseer::Model* AsModel(EfkModelHandle h) { return reinterpret_cast<Effekseer::Model*>(h); }
inline Effekseer::Material* AsMaterial(EfkMaterialHandle h) { return reinterpret_cast<Effekseer::Material*>(h); }
inline Effekseer::MaterialFile* AsMaterialFile(EfkMaterialFileHandle h) { return reinterpret_cast<Effekseer::MaterialFile*>(h); }
inline Effekseer::Curve* AsCurve(EfkCurveHandle h) { return reinterpret_cast<Effekseer::Curve*>(h); }
inline Effekseer::VectorField* AsVectorField(EfkVectorFieldHandle h) { return reinterpret_cast<Effekseer::VectorField*>(h); }
inline Effekseer::SoundData* AsSoundData(EfkSoundDataHandle h) { return reinterpret_cast<Effekseer::SoundData*>(h); }

template <typename T>
inline Effekseer::RefPtr<T> Retain(T* ptr) {
    if (!ptr)
        return {};
    ptr->AddRef();
    return Effekseer::RefPtr<T>(ptr);
}

template <typename T, typename H>
inline H ReturnRef(Effekseer::RefPtr<T> ref) {
    T* ptr = ref.Get();
    if (!ptr)
        return nullptr;
    ptr->AddRef();
    return reinterpret_cast<H>(ptr);
}

/* Bytes callback helper for EffectLoader */
struct BytesBuffer {
    std::vector<uint8_t> data;
};

void AssignBytesCallback(void* ctx, const uint8_t* data, size_t length) {
    auto* target = static_cast<BytesBuffer*>(ctx);
    if (!target)
        return;
    if (data && length > 0)
        target->data.assign(data, data + length);
    else
        target->data.clear();
}

/* Shared renderer callback lifetime guard */
struct RendererCallbackState {
    std::atomic<bool> detached{false};
    EfkRendererCallbacks cb{};

    explicit RendererCallbackState(const EfkRendererCallbacks& callbacks) : cb(callbacks) {}
};

class BridgeTexture final : public Effekseer::Backend::Texture {
public:
    uintptr_t user_handle = 0;
    std::shared_ptr<RendererCallbackState> state;
    bool owned_by_callback = false;

    BridgeTexture(
        uintptr_t handle,
        const Effekseer::Backend::TextureParameter& param,
        std::shared_ptr<RendererCallbackState> cb_state,
        bool owned)
        : user_handle(handle), state(std::move(cb_state)), owned_by_callback(owned) {
        param_ = param;
    }

    ~BridgeTexture() override {
        if (owned_by_callback && state && !state->detached.load(std::memory_order_acquire) && state->cb.on_release_texture && user_handle != 0) {
            state->cb.on_release_texture(state->cb.user_data, user_handle);
        }
    }
};

class BridgeVertexBuffer final : public Effekseer::Backend::VertexBuffer {
public:
    uintptr_t id = 0;
    std::vector<uint8_t> data;
    std::shared_ptr<RendererCallbackState> state;

    BridgeVertexBuffer(int32_t size, const void* initialData, std::shared_ptr<RendererCallbackState> cb_state)
        : id(static_cast<uintptr_t>(g_next_buffer_id.fetch_add(1, std::memory_order_relaxed))),
          data(size > 0 ? static_cast<size_t>(size) : 0),
          state(std::move(cb_state)) {
        if (initialData && size > 0)
            std::memcpy(data.data(), initialData, static_cast<size_t>(size));
    }

    ~BridgeVertexBuffer() override {
        if (state && !state->detached.load(std::memory_order_acquire) && state->cb.on_release_buffer) {
            state->cb.on_release_buffer(state->cb.user_data, id, 0);
        }
    }

    void UpdateData(const void* src, int32_t size, int32_t offset) override {
        if (!src || size <= 0 || offset < 0)
            return;
        const size_t end = static_cast<size_t>(offset) + static_cast<size_t>(size);
        if (end > data.size())
            data.resize(end);
        std::memcpy(data.data() + offset, src, static_cast<size_t>(size));
    }
};

class BridgeIndexBuffer final : public Effekseer::Backend::IndexBuffer {
public:
    uintptr_t id = 0;
    std::vector<uint8_t> data;
    std::shared_ptr<RendererCallbackState> state;

    BridgeIndexBuffer(
        int32_t elementCount,
        const void* initialData,
        Effekseer::Backend::IndexBufferStrideType stride,
        std::shared_ptr<RendererCallbackState> cb_state)
        : id(static_cast<uintptr_t>(g_next_buffer_id.fetch_add(1, std::memory_order_relaxed))),
          state(std::move(cb_state)) {
        strideType_ = stride;
        elementCount_ = elementCount;
        const int32_t strideBytes = stride == Effekseer::Backend::IndexBufferStrideType::Stride2 ? 2 : 4;
        const size_t byteSize = elementCount > 0 ? static_cast<size_t>(elementCount) * static_cast<size_t>(strideBytes) : 0;
        data.resize(byteSize);
        if (initialData && byteSize > 0)
            std::memcpy(data.data(), initialData, byteSize);
    }

    ~BridgeIndexBuffer() override {
        if (state && !state->detached.load(std::memory_order_acquire) && state->cb.on_release_buffer) {
            state->cb.on_release_buffer(state->cb.user_data, id, 1);
        }
    }

    void UpdateData(const void* src, int32_t size, int32_t offset) override {
        if (!src || size <= 0 || offset < 0)
            return;
        const size_t end = static_cast<size_t>(offset) + static_cast<size_t>(size);
        if (end > data.size())
            data.resize(end);
        std::memcpy(data.data() + offset, src, static_cast<size_t>(size));
    }
};

class BridgeGraphicsDevice final : public Effekseer::Backend::GraphicsDevice {
public:
    std::shared_ptr<RendererCallbackState> state;

    explicit BridgeGraphicsDevice(std::shared_ptr<RendererCallbackState> cb_state)
        : state(std::move(cb_state)) {}

    Effekseer::Backend::VertexBufferRef CreateVertexBuffer(int32_t size, const void* initialData, bool /*isDynamic*/) override {
        return Effekseer::RefPtr<Effekseer::Backend::VertexBuffer>(new BridgeVertexBuffer(size, initialData, state));
    }

    Effekseer::Backend::IndexBufferRef CreateIndexBuffer(int32_t elementCount, const void* initialData, Effekseer::Backend::IndexBufferStrideType stride) override {
        return Effekseer::RefPtr<Effekseer::Backend::IndexBuffer>(new BridgeIndexBuffer(elementCount, initialData, stride, state));
    }

    bool UpdateVertexBuffer(Effekseer::Backend::VertexBufferRef& buffer, int32_t size, int32_t offset, const void* data) override {
        if (!buffer)
            return false;
        buffer->UpdateData(data, size, offset);
        return true;
    }

    bool UpdateIndexBuffer(Effekseer::Backend::IndexBufferRef& buffer, int32_t size, int32_t offset, const void* data) override {
        if (!buffer)
            return false;
        buffer->UpdateData(data, size, offset);
        return true;
    }

    Effekseer::Backend::TextureRef CreateTexture(
        const Effekseer::Backend::TextureParameter& param,
        const Effekseer::CustomVector<uint8_t>& initialData) override {
        uintptr_t handle = 0;
        if (state && !state->detached.load(std::memory_order_acquire) && state->cb.on_create_texture) {
            EfkTextureParameter cparam{};
            cparam.usage = static_cast<uint32_t>(param.Usage);
            cparam.format = static_cast<int32_t>(param.Format);
            cparam.dimension = param.Dimension;
            cparam.size[0] = param.Size[0];
            cparam.size[1] = param.Size[1];
            cparam.size[2] = param.Size[2];
            cparam.mip_level_count = param.MipLevelCount;
            cparam.sample_count = param.SampleCount;
            handle = state->cb.on_create_texture(
                state->cb.user_data,
                &cparam,
                initialData.empty() ? nullptr : initialData.data(),
                initialData.size());
        }
        return Effekseer::RefPtr<Effekseer::Backend::Texture>(new BridgeTexture(handle, param, state, true));
    }

    std::string GetDeviceName() const override {
        return "Vessel.Effekseer";
    }
};

class BridgeShader final : public EffekseerRenderer::ShaderBase {
public:
    EffekseerRenderer::RendererShaderType shader_type = EffekseerRenderer::RendererShaderType::Unlit;
    bool is_model = false;
    bool is_refraction = false;
    uintptr_t material_user_handle = 0;
    int32_t custom_data1_count = 0;
    int32_t custom_data2_count = 0;
    int32_t default_vs_size = 0;
    int32_t default_ps_size = 0;
    int32_t vs_used = 0;
    int32_t ps_used = 0;
    std::vector<uint8_t> vs_cb;
    std::vector<uint8_t> ps_cb;

    BridgeShader(
        EffekseerRenderer::RendererShaderType type,
        bool model,
        bool refraction,
        int32_t vs_size,
        int32_t ps_size,
        uintptr_t mat_handle = 0,
        int32_t cd1 = 0,
        int32_t cd2 = 0)
        : shader_type(type),
          is_model(model),
          is_refraction(refraction),
          material_user_handle(mat_handle),
          custom_data1_count(cd1),
          custom_data2_count(cd2),
          default_vs_size(vs_size),
          default_ps_size(ps_size),
          vs_used(vs_size),
          ps_used(ps_size),
          vs_cb(vs_size > 0 ? static_cast<size_t>(vs_size) : 16, 0),
          ps_cb(ps_size > 0 ? static_cast<size_t>(ps_size) : 16, 0) {}

    void SetVertexConstantBufferSize(int32_t size) override {
        if (size > static_cast<int32_t>(vs_cb.size()))
            vs_cb.resize(static_cast<size_t>(size), 0);
        default_vs_size = size;
        vs_used = size;
    }

    void SetPixelConstantBufferSize(int32_t size) override {
        if (size > static_cast<int32_t>(ps_cb.size()))
            ps_cb.resize(static_cast<size_t>(size), 0);
        default_ps_size = size;
        ps_used = size;
    }

    void* GetVertexConstantBuffer() override { return vs_cb.data(); }
    void* GetPixelConstantBuffer() override { return ps_cb.data(); }
    void SetConstantBuffer() override {}

    void ResetUsed() {
        vs_used = default_vs_size;
        ps_used = default_ps_size;
    }

    void WriteVS(const void* data, int32_t size, int32_t offset) {
        if (!data || size <= 0 || offset < 0)
            return;
        const int32_t end = offset + size;
        if (end > static_cast<int32_t>(vs_cb.size()))
            vs_cb.resize(static_cast<size_t>(end), 0);
        std::memcpy(vs_cb.data() + offset, data, static_cast<size_t>(size));
        if (end > vs_used)
            vs_used = end;
    }

    void WritePS(const void* data, int32_t size, int32_t offset) {
        if (!data || size <= 0 || offset < 0)
            return;
        const int32_t end = offset + size;
        if (end > static_cast<int32_t>(ps_cb.size()))
            ps_cb.resize(static_cast<size_t>(end), 0);
        std::memcpy(ps_cb.data() + offset, data, static_cast<size_t>(size));
        if (end > ps_used)
            ps_used = end;
    }
};

class BridgeMaterial final : public Effekseer::Material {
public:
    uintptr_t user_handle = 0;
    std::unique_ptr<BridgeShader> sprite_shader;
    std::unique_ptr<BridgeShader> model_shader;
    std::unique_ptr<BridgeShader> refraction_sprite_shader;
    std::unique_ptr<BridgeShader> refraction_model_shader;

    explicit BridgeMaterial(const EfkMaterialCreateInfo& info) : user_handle(info.user_handle) {
        ShadingModel = static_cast<Effekseer::ShadingModelType>(info.shading_model);
        IsSimpleVertex = info.is_simple_vertex != 0;
        IsRefractionRequired = info.is_refraction_required != 0;
        CustomData1 = info.custom_data1;
        CustomData2 = info.custom_data2;
        TextureCount = info.texture_count;
        UniformCount = info.uniform_count;
        for (size_t i = 0; i < Effekseer::UserTextureSlotMax; ++i)
            TextureWrapTypes[i] = static_cast<Effekseer::TextureWrapType>(info.texture_wrap_types[i]);

        const int32_t maxGradientBytes = static_cast<int32_t>(sizeof(float) * 4 * 13 * Effekseer::UserGradientSlotMax);
        const int32_t uniformBytes = static_cast<int32_t>(sizeof(float) * 4) * std::max(0, UniformCount);
        const int32_t spriteVsSize = static_cast<int32_t>(sizeof(Effekseer::Matrix44) * 2 + sizeof(float) * 4 * 3) + uniformBytes + maxGradientBytes;
        const int32_t modelVsSize = static_cast<int32_t>(
            sizeof(Effekseer::Matrix44) +
            (sizeof(Effekseer::Matrix44) + sizeof(float) * 4 * 3) * kModelInstanceCount +
            sizeof(float) * 4 * 3 +
            (CustomData1 > 0 ? sizeof(float) * 4 * kModelInstanceCount : 0) +
            (CustomData2 > 0 ? sizeof(float) * 4 * kModelInstanceCount : 0)) + uniformBytes + maxGradientBytes;
        const int32_t psSize = static_cast<int32_t>(sizeof(float) * 4 * 8 + sizeof(float) * 16) + uniformBytes + maxGradientBytes;

        sprite_shader = std::make_unique<BridgeShader>(
            EffekseerRenderer::RendererShaderType::Material, false, false, spriteVsSize, psSize, user_handle, CustomData1, CustomData2);
        model_shader = std::make_unique<BridgeShader>(
            EffekseerRenderer::RendererShaderType::Material, true, false, modelVsSize, psSize, user_handle, CustomData1, CustomData2);
        UserPtr = sprite_shader.get();
        ModelUserPtr = model_shader.get();

        if (IsRefractionRequired) {
            refraction_sprite_shader = std::make_unique<BridgeShader>(
                EffekseerRenderer::RendererShaderType::Material, false, true, spriteVsSize, psSize, user_handle, CustomData1, CustomData2);
            refraction_model_shader = std::make_unique<BridgeShader>(
                EffekseerRenderer::RendererShaderType::Material, true, true, modelVsSize, psSize, user_handle, CustomData1, CustomData2);
            RefractionUserPtr = refraction_sprite_shader.get();
            RefractionModelUserPtr = refraction_model_shader.get();
        }
    }
};

class BridgeRenderState final : public EffekseerRenderer::RenderStateBase {
public:
    void Update(bool /*forced*/) override {
        active_ = next_;
    }
};

class BridgeDistortingCallback final : public EffekseerRenderer::DistortingCallback {
public:
    std::shared_ptr<RendererCallbackState> state;

    explicit BridgeDistortingCallback(std::shared_ptr<RendererCallbackState> cb_state)
        : state(std::move(cb_state)) {}

    bool OnDistorting(EffekseerRenderer::Renderer* /*renderer*/) override {
        if (state && !state->detached.load(std::memory_order_acquire) && state->cb.on_distorting)
            return state->cb.on_distorting(state->cb.user_data) != 0;
        return false;
    }
};

class BridgeRenderer;

class BridgeModelRenderer final : public EffekseerRenderer::ModelRendererBase {
private:
    BridgeRenderer* renderer_ = nullptr;
    std::unique_ptr<BridgeShader> shader_ad_lit_;
    std::unique_ptr<BridgeShader> shader_ad_unlit_;
    std::unique_ptr<BridgeShader> shader_ad_distortion_;
    std::unique_ptr<BridgeShader> shader_lit_;
    std::unique_ptr<BridgeShader> shader_unlit_;
    std::unique_ptr<BridgeShader> shader_distortion_;

public:
    explicit BridgeModelRenderer(BridgeRenderer* renderer) : renderer_(renderer) {
        VertexType = EffekseerRenderer::ModelRendererVertexType::Instancing;
        const int32_t stdVs = static_cast<int32_t>(sizeof(EffekseerRenderer::ModelRendererVertexConstantBuffer<kModelInstanceCount>));
        const int32_t advVs = static_cast<int32_t>(sizeof(EffekseerRenderer::ModelRendererAdvancedVertexConstantBuffer<kModelInstanceCount>));
        const int32_t stdPs = static_cast<int32_t>(sizeof(EffekseerRenderer::PixelConstantBuffer));
        const int32_t distPs = static_cast<int32_t>(sizeof(EffekseerRenderer::PixelConstantBufferDistortion));

        shader_unlit_ = std::make_unique<BridgeShader>(EffekseerRenderer::RendererShaderType::Unlit, true, false, stdVs, stdPs);
        shader_lit_ = std::make_unique<BridgeShader>(EffekseerRenderer::RendererShaderType::Lit, true, false, stdVs, stdPs);
        shader_distortion_ = std::make_unique<BridgeShader>(EffekseerRenderer::RendererShaderType::BackDistortion, true, false, stdVs, distPs);
        shader_ad_unlit_ = std::make_unique<BridgeShader>(EffekseerRenderer::RendererShaderType::AdvancedUnlit, true, false, advVs, stdPs);
        shader_ad_lit_ = std::make_unique<BridgeShader>(EffekseerRenderer::RendererShaderType::AdvancedLit, true, false, advVs, stdPs);
        shader_ad_distortion_ = std::make_unique<BridgeShader>(EffekseerRenderer::RendererShaderType::AdvancedBackDistortion, true, false, advVs, distPs);
    }

    void BeginRendering(const EffekseerRenderer::efkModelNodeParam& parameter, int32_t count, void* userData) override {
        BeginRendering_(renderer_, parameter, count, userData);
    }

    void Rendering(const EffekseerRenderer::efkModelNodeParam& parameter, const EffekseerRenderer::efkModelInstanceParam& instanceParameter, void* userData) override {
        Rendering_(renderer_, parameter, instanceParameter, userData);
    }

    void EndRendering(const EffekseerRenderer::efkModelNodeParam& parameter, void* userData) override;
};

class BridgeRenderer final : public EffekseerRenderer::Renderer {
private:
    mutable std::atomic<int32_t> reference_{1};
    std::shared_ptr<RendererCallbackState> state_;
    Effekseer::RefPtr<BridgeGraphicsDevice> graphicsDevice_;
    std::unique_ptr<BridgeRenderState> renderState_;
    std::unique_ptr<EffekseerRenderer::StandardRenderer<BridgeRenderer, BridgeShader>> standardRenderer_;
    std::unique_ptr<BridgeDistortingCallback> distortingCallback_;
    Effekseer::Backend::IndexBufferRef indexBuffer_;
    Effekseer::Backend::IndexBufferRef indexBufferForWireframe_;
    int32_t squareMaxCount_ = 0;

    BridgeShader* currentShader_ = nullptr;
    Effekseer::Backend::VertexBufferRef currentVertexBuffer_;
    int32_t currentVertexStride_ = 0;
    Effekseer::Backend::IndexBufferRef currentIndexBuffer_;
    std::array<uintptr_t, Effekseer::TextureSlotMax> currentTextures_{};
    int32_t currentTextureCount_ = 0;

    EfkDrawState BuildDrawState() const {
        EfkDrawState ds{};
        const auto& active = renderState_->GetActiveState();
        ds.alpha_blend = static_cast<int32_t>(active.AlphaBlend);
        ds.culling_type = static_cast<int32_t>(active.CullingType);
        ds.render_mode = static_cast<int32_t>(GetRenderMode());
        ds.depth_test = active.DepthTest ? 1 : 0;
        ds.depth_write = active.DepthWrite ? 1 : 0;

        if (currentShader_) {
            ds.shader_type = static_cast<int32_t>(currentShader_->shader_type);
            ds.is_refraction_pass = currentShader_->is_refraction ? 1 : 0;
            ds.material_user_handle = currentShader_->material_user_handle;
            ds.custom_data1_count = currentShader_->custom_data1_count;
            ds.custom_data2_count = currentShader_->custom_data2_count;
        }

        ds.texture_count = std::min(currentTextureCount_, Effekseer::TextureSlotMax);
        for (int32_t i = 0; i < ds.texture_count; ++i) {
            ds.textures[i] = currentTextures_[i];
            ds.texture_filters[i] = static_cast<int32_t>(active.TextureFilterTypes[i]);
            ds.texture_wraps[i] = static_cast<int32_t>(active.TextureWrapTypes[i]);
        }
        return ds;
    }

public:
    BridgeRenderer(int32_t squareMaxCount, const EfkRendererCallbacks& callbacks)
        : state_(std::make_shared<RendererCallbackState>(callbacks)),
          squareMaxCount_(std::max(1, squareMaxCount)) {
        graphicsDevice_ = Effekseer::RefPtr<BridgeGraphicsDevice>(new BridgeGraphicsDevice(state_));
        renderState_ = std::make_unique<BridgeRenderState>();
        standardRenderer_ = std::make_unique<EffekseerRenderer::StandardRenderer<BridgeRenderer, BridgeShader>>(this);

        const int32_t stdVs = static_cast<int32_t>(sizeof(EffekseerRenderer::StandardRendererVertexBuffer));
        const int32_t stdPs = static_cast<int32_t>(sizeof(EffekseerRenderer::PixelConstantBuffer));
        const int32_t distPs = static_cast<int32_t>(sizeof(EffekseerRenderer::PixelConstantBufferDistortion));

        auto* impl = GetImpl();
        impl->ShaderUnlit = std::make_unique<BridgeShader>(EffekseerRenderer::RendererShaderType::Unlit, false, false, stdVs, stdPs);
        impl->ShaderLit = std::make_unique<BridgeShader>(EffekseerRenderer::RendererShaderType::Lit, false, false, stdVs, stdPs);
        impl->ShaderDistortion = std::make_unique<BridgeShader>(EffekseerRenderer::RendererShaderType::BackDistortion, false, false, stdVs, distPs);
        impl->ShaderAdUnlit = std::make_unique<BridgeShader>(EffekseerRenderer::RendererShaderType::AdvancedUnlit, false, false, stdVs, stdPs);
        impl->ShaderAdLit = std::make_unique<BridgeShader>(EffekseerRenderer::RendererShaderType::AdvancedLit, false, false, stdVs, stdPs);
        impl->ShaderAdDistortion = std::make_unique<BridgeShader>(EffekseerRenderer::RendererShaderType::AdvancedBackDistortion, false, false, stdVs, distPs);

        const int32_t vbSize = EffekseerRenderer::GetMaximumVertexSizeInAllTypes() * squareMaxCount_ * 4;
        impl->InternalVertexBuffer = std::make_shared<EffekseerRenderer::VertexBufferMultiSize>(graphicsDevice_, vbSize);

        if (squareMaxCount_ * 4 > 65535) {
            EffekseerRenderer::GenerateIndexDataStride<uint32_t>(graphicsDevice_, squareMaxCount_, indexBuffer_, indexBufferForWireframe_);
        } else {
            EffekseerRenderer::GenerateIndexDataStride<uint16_t>(graphicsDevice_, squareMaxCount_, indexBuffer_, indexBufferForWireframe_);
        }

        impl->CreateProxyTextures(this);

        if (state_->cb.on_distorting) {
            distortingCallback_ = std::make_unique<BridgeDistortingCallback>(state_);
        }
    }

    ~BridgeRenderer() override {
        GetImpl()->DeleteProxyTextures(this);
    }

    int AddRef() override {
        return std::atomic_fetch_add_explicit(&reference_, 1, std::memory_order_relaxed) + 1;
    }

    int GetRef() override {
        return reference_.load(std::memory_order_relaxed);
    }

    int Release() override {
        int r = std::atomic_fetch_sub_explicit(&reference_, 1, std::memory_order_acq_rel) - 1;
        if (r == 0)
            delete this;
        return r;
    }

    void Detach() {
        state_->detached.store(true, std::memory_order_release);
    }

    void OnLostDevice() override {}
    void OnResetDevice() override {}
    void SetRestorationOfStatesFlag(bool /*flag*/) override {}

    bool BeginRendering() override {
        GetImpl()->CalculateCameraProjectionMatrix();
        ResetRenderState();
        if (!state_->detached.load(std::memory_order_acquire) && state_->cb.on_begin_rendering) {
            return state_->cb.on_begin_rendering(state_->cb.user_data) != 0;
        }
        return true;
    }

    bool EndRendering() override {
        standardRenderer_->ResetAndRenderingIfRequired();
        if (!state_->detached.load(std::memory_order_acquire) && state_->cb.on_end_rendering) {
            return state_->cb.on_end_rendering(state_->cb.user_data) != 0;
        }
        return true;
    }

    int32_t GetSquareMaxCount() const override { return squareMaxCount_; }

    Effekseer::SpriteRendererRef CreateSpriteRenderer() override {
        return Effekseer::SpriteRendererRef(new EffekseerRenderer::SpriteRendererBase<BridgeRenderer, false>(this));
    }

    Effekseer::RibbonRendererRef CreateRibbonRenderer() override {
        return Effekseer::RibbonRendererRef(new EffekseerRenderer::RibbonRendererBase<BridgeRenderer, false>(this));
    }

    Effekseer::RingRendererRef CreateRingRenderer() override {
        return Effekseer::RingRendererRef(new EffekseerRenderer::RingRendererBase<BridgeRenderer, false>(this));
    }

    Effekseer::ModelRendererRef CreateModelRenderer() override {
        return Effekseer::ModelRendererRef(new BridgeModelRenderer(this));
    }

    Effekseer::TrackRendererRef CreateTrackRenderer() override {
        return Effekseer::TrackRendererRef(new EffekseerRenderer::TrackRendererBase<BridgeRenderer, false>(this));
    }

    Effekseer::TextureLoaderRef CreateTextureLoader(Effekseer::FileInterfaceRef fileInterface = nullptr) override {
        return EffekseerRenderer::CreateTextureLoader(graphicsDevice_, fileInterface, Effekseer::ColorSpaceType::Gamma);
    }

    Effekseer::ModelLoaderRef CreateModelLoader(Effekseer::FileInterfaceRef fileInterface = nullptr) override {
        return EffekseerRenderer::CreateModelLoader(graphicsDevice_, fileInterface);
    }

    Effekseer::MaterialLoaderRef CreateMaterialLoader(Effekseer::FileInterfaceRef /*fileInterface*/ = nullptr) override {
        return nullptr;
    }

    void ResetRenderState() override {
        renderState_->GetActiveState().Reset();
        renderState_->Update(true);
        if (!state_->detached.load(std::memory_order_acquire) && state_->cb.on_reset_render_state) {
            state_->cb.on_reset_render_state(state_->cb.user_data);
        }
    }

    EffekseerRenderer::DistortingCallback* GetDistortingCallback() override {
        return distortingCallback_.get();
    }

    void SetDistortingCallback(EffekseerRenderer::DistortingCallback* /*callback*/) override {}

    Effekseer::Backend::GraphicsDeviceRef GetGraphicsDevice() const override {
        return graphicsDevice_;
    }

    std::shared_ptr<RendererCallbackState> GetCallbackState() const {
        return state_;
    }

    /* Methods required by StandardRenderer / *RendererBase templates */
    EffekseerRenderer::RenderStateBase* GetRenderState() { return renderState_.get(); }
    EffekseerRenderer::StandardRenderer<BridgeRenderer, BridgeShader>* GetStandardRenderer() { return standardRenderer_.get(); }
    Effekseer::Backend::IndexBufferRef GetIndexBuffer() {
        return GetRenderMode() == Effekseer::RenderMode::Wireframe ? indexBufferForWireframe_ : indexBuffer_;
    }

    void BeginShader(BridgeShader* shader) {
        currentShader_ = shader;
        if (currentShader_)
            currentShader_->ResetUsed();
    }

    void EndShader(BridgeShader* /*shader*/) {
        currentShader_ = nullptr;
    }

    void SetTextures(BridgeShader* /*shader*/, Effekseer::Backend::TextureRef* textures, int32_t count) {
        currentTextures_.fill(0);
        currentTextureCount_ = std::min(count, Effekseer::TextureSlotMax);
        for (int32_t i = 0; i < currentTextureCount_; ++i) {
            if (textures && textures[i]) {
                auto* bt = static_cast<BridgeTexture*>(textures[i].Get());
                currentTextures_[i] = bt->user_handle;
            }
        }
    }

    void SetVertexBufferToShader(const void* data, int32_t size, int32_t dstOffset) {
        if (currentShader_)
            currentShader_->WriteVS(data, size, dstOffset);
    }

    void SetPixelBufferToShader(const void* data, int32_t size, int32_t dstOffset) {
        if (currentShader_)
            currentShader_->WritePS(data, size, dstOffset);
    }

    void SetVertexBuffer(Effekseer::Backend::VertexBufferRef vertexBuffer, int32_t stride) {
        currentVertexBuffer_ = vertexBuffer;
        currentVertexStride_ = stride;
    }

    void SetIndexBuffer(Effekseer::Backend::IndexBufferRef indexBuffer) {
        currentIndexBuffer_ = indexBuffer;
    }

    void SetLayout(BridgeShader* /*shader*/) {}

    void DrawSprites(int32_t spriteCount, int32_t vertexOffset) {
        if (spriteCount <= 0 || !currentVertexBuffer_ || currentVertexStride_ <= 0)
            return;
        auto* vb = static_cast<BridgeVertexBuffer*>(currentVertexBuffer_.Get());
        const size_t byteOffset = static_cast<size_t>(vertexOffset) * static_cast<size_t>(currentVertexStride_);
        const int32_t vertexCount = spriteCount * 4;
        const size_t byteSize = static_cast<size_t>(vertexCount) * static_cast<size_t>(currentVertexStride_);
        if (byteOffset + byteSize > vb->data.size())
            return;

        auto* impl = GetImpl();
        impl->drawcallCount += 1;
        impl->drawvertexCount += vertexCount;

        if (!state_->detached.load(std::memory_order_acquire) && state_->cb.on_draw_sprites) {
            EfkDrawState ds = BuildDrawState();
            const uint8_t* vsData = currentShader_ ? currentShader_->vs_cb.data() : nullptr;
            const int32_t vsSize = currentShader_ ? currentShader_->vs_used : 0;
            const uint8_t* psData = currentShader_ ? currentShader_->ps_cb.data() : nullptr;
            const int32_t psSize = currentShader_ ? currentShader_->ps_used : 0;
            state_->cb.on_draw_sprites(
                state_->cb.user_data,
                &ds,
                vb->data.data() + byteOffset,
                vertexCount,
                currentVertexStride_,
                vsData,
                vsSize,
                psData,
                psSize);
        }
    }

    void DrawPolygon(int32_t vertexCount, int32_t indexCount) {
        DrawPolygonInstanced(vertexCount, indexCount, 1);
    }

    void DrawPolygonInstanced(int32_t vertexCount, int32_t indexCount, int32_t instanceCount) {
        if (vertexCount <= 0 || indexCount <= 0 || instanceCount <= 0 || !currentVertexBuffer_ || !currentIndexBuffer_)
            return;
        auto* vb = static_cast<BridgeVertexBuffer*>(currentVertexBuffer_.Get());
        auto* ib = static_cast<BridgeIndexBuffer*>(currentIndexBuffer_.Get());
        const int32_t indexStride = ib->GetStrideType() == Effekseer::Backend::IndexBufferStrideType::Stride2 ? 2 : 4;

        auto* impl = GetImpl();
        impl->drawcallCount += 1;
        impl->drawvertexCount += vertexCount * instanceCount;

        if (!state_->detached.load(std::memory_order_acquire) && state_->cb.on_draw_model) {
            EfkDrawState ds = BuildDrawState();
            const uint8_t* vsData = currentShader_ ? currentShader_->vs_cb.data() : nullptr;
            const int32_t vsSize = currentShader_ ? currentShader_->vs_used : 0;
            const uint8_t* psData = currentShader_ ? currentShader_->ps_cb.data() : nullptr;
            const int32_t psSize = currentShader_ ? currentShader_->ps_used : 0;
            state_->cb.on_draw_model(
                state_->cb.user_data,
                &ds,
                vb->id,
                vb->data.empty() ? nullptr : vb->data.data(),
                static_cast<int32_t>(vb->data.size()),
                vertexCount,
                currentVertexStride_,
                ib->id,
                ib->data.empty() ? nullptr : ib->data.data(),
                static_cast<int32_t>(ib->data.size()),
                indexCount,
                indexStride,
                instanceCount,
                vsData,
                vsSize,
                psData,
                psSize);
        }
    }
};

void BridgeModelRenderer::EndRendering(const EffekseerRenderer::efkModelNodeParam& parameter, void* userData) {
    if (!parameter.IsExternalMode && parameter.ModelIndex < 0)
        return;

    Effekseer::ModelRef model = nullptr;
    if (parameter.IsExternalMode) {
        model = parameter.ExternalModel;
    } else if (parameter.IsProceduralMode) {
        model = parameter.EffectPointer->GetProceduralModel(parameter.ModelIndex);
    } else {
        model = parameter.EffectPointer->GetModel(parameter.ModelIndex);
    }

    if (model == nullptr)
        return;

    auto* device = renderer_->GetGraphicsDevice().Get();
    model->StoreBufferToGPU(device);
    if (!model->GetIsBufferStoredOnGPU())
        return;

    if (renderer_->GetRenderMode() == Effekseer::RenderMode::Wireframe) {
        model->GenerateWireIndexBuffer(device);
        if (!model->GetIsWireIndexBufferGenerated())
            return;
    }

    EndRendering_<BridgeRenderer, BridgeShader, Effekseer::Model, true, kModelInstanceCount>(
        renderer_,
        shader_ad_lit_.get(),
        shader_ad_unlit_.get(),
        shader_ad_distortion_.get(),
        shader_lit_.get(),
        shader_unlit_.get(),
        shader_distortion_.get(),
        parameter,
        userData);
}

inline BridgeRenderer* AsRenderer(EfkRendererHandle h) { return reinterpret_cast<BridgeRenderer*>(h); }

/* FileInterface bridge */
struct FileCallbackState {
    std::atomic<bool> detached{false};
    EfkFileInterfaceCallbacks cb{};
    explicit FileCallbackState(const EfkFileInterfaceCallbacks& callbacks) : cb(callbacks) {}
};

class BridgeFileReader final : public Effekseer::FileReader {
public:
    std::shared_ptr<FileCallbackState> state;
    uintptr_t handle = 0;

    BridgeFileReader(std::shared_ptr<FileCallbackState> s, uintptr_t h) : state(std::move(s)), handle(h) {}

    ~BridgeFileReader() override {
        if (state && !state->detached.load(std::memory_order_acquire) && state->cb.close_read && handle != 0)
            state->cb.close_read(state->cb.user_data, handle);
    }

    size_t Read(void* buffer, size_t size) override {
        if (state && !state->detached.load(std::memory_order_acquire) && state->cb.read)
            return state->cb.read(state->cb.user_data, handle, buffer, size);
        return 0;
    }

    void Seek(int position) override {
        if (state && !state->detached.load(std::memory_order_acquire) && state->cb.seek_read)
            state->cb.seek_read(state->cb.user_data, handle, static_cast<int32_t>(position));
    }

    int GetPosition() const override {
        if (state && !state->detached.load(std::memory_order_acquire) && state->cb.get_position_read)
            return state->cb.get_position_read(state->cb.user_data, handle);
        return 0;
    }

    size_t GetLength() const override {
        if (state && !state->detached.load(std::memory_order_acquire) && state->cb.get_length_read)
            return state->cb.get_length_read(state->cb.user_data, handle);
        return 0;
    }
};

class BridgeFileInterface final : public Effekseer::FileInterface {
public:
    std::shared_ptr<FileCallbackState> state;
    explicit BridgeFileInterface(const EfkFileInterfaceCallbacks& cb)
        : state(std::make_shared<FileCallbackState>(cb)) {}

    void Detach() { state->detached.store(true, std::memory_order_release); }

    Effekseer::FileReaderRef OpenRead(const char16_t* path) override {
        if (!state->detached.load(std::memory_order_acquire) && state->cb.open_read) {
            std::string utf8 = Utf16ToUtf8(path);
            uintptr_t h = state->cb.open_read(state->cb.user_data, utf8.c_str());
            if (h != 0)
                return Effekseer::FileReaderRef(new BridgeFileReader(state, h));
        }
        return nullptr;
    }

    Effekseer::FileReaderRef TryOpenRead(const char16_t* path) override {
        if (!state->detached.load(std::memory_order_acquire) && state->cb.try_open_read) {
            std::string utf8 = Utf16ToUtf8(path);
            uintptr_t h = state->cb.try_open_read(state->cb.user_data, utf8.c_str());
            if (h != 0)
                return Effekseer::FileReaderRef(new BridgeFileReader(state, h));
            return nullptr;
        }
        return OpenRead(path);
    }

    Effekseer::FileWriterRef OpenWrite(const char16_t* /*path*/) override {
        return nullptr;
    }
};

/* Loader bridges */
class BridgeEffectLoader final : public Effekseer::EffectLoader {
    std::atomic<bool> detached_{false};
    EfkEffectLoaderCallbacks cb_;
public:
    explicit BridgeEffectLoader(const EfkEffectLoaderCallbacks& cb) : cb_(cb) {}
    void Detach() { detached_.store(true, std::memory_order_release); }

    bool Load(const char16_t* path, void*& data, int32_t& size) override {
        data = nullptr;
        size = 0;
        if (detached_.load(std::memory_order_acquire) || !cb_.load)
            return false;
        std::string utf8 = Utf16ToUtf8(path);
        BytesBuffer buf;
        if (!cb_.load(cb_.user_data, utf8.c_str(), AssignBytesCallback, &buf))
            return false;
        size = static_cast<int32_t>(buf.data.size());
        if (size > 0) {
            auto* mem = new uint8_t[buf.data.size()];
            std::memcpy(mem, buf.data.data(), buf.data.size());
            data = mem;
        }
        return true;
    }

    void Unload(void* data, int32_t /*size*/) override {
        delete[] static_cast<uint8_t*>(data);
    }
};

class BridgeTextureLoader final : public Effekseer::TextureLoader {
    std::atomic<bool> detached_{false};
    EfkTextureLoaderCallbacks cb_;
public:
    explicit BridgeTextureLoader(const EfkTextureLoaderCallbacks& cb) : cb_(cb) {}
    void Detach() { detached_.store(true, std::memory_order_release); }

    Effekseer::TextureRef Load(const char16_t* path, Effekseer::TextureType textureType) override {
        if (detached_.load(std::memory_order_acquire) || !cb_.load_path)
            return nullptr;
        std::string utf8 = Utf16ToUtf8(path);
        EfkTextureHandle h = cb_.load_path(cb_.user_data, utf8.c_str(), static_cast<int32_t>(textureType));
        return Effekseer::TextureRef(AsTexture(h));
    }

    Effekseer::TextureRef Load(const void* data, int32_t size, Effekseer::TextureType textureType, bool isMipMapEnabled) override {
        if (detached_.load(std::memory_order_acquire) || !cb_.load_memory)
            return nullptr;
        EfkTextureHandle h = cb_.load_memory(cb_.user_data, data, size, static_cast<int32_t>(textureType), isMipMapEnabled ? 1 : 0);
        return Effekseer::TextureRef(AsTexture(h));
    }

    void Unload(Effekseer::TextureRef data) override {
        if (!detached_.load(std::memory_order_acquire) && cb_.unload && data) {
            cb_.unload(cb_.user_data, reinterpret_cast<EfkTextureHandle>(data.Get()));
        }
    }
};

class BridgeModelLoader final : public Effekseer::ModelLoader {
    std::atomic<bool> detached_{false};
    EfkModelLoaderCallbacks cb_;
public:
    explicit BridgeModelLoader(const EfkModelLoaderCallbacks& cb) : cb_(cb) {}
    void Detach() { detached_.store(true, std::memory_order_release); }

    Effekseer::ModelRef Load(const char16_t* path) override {
        if (detached_.load(std::memory_order_acquire) || !cb_.load_path)
            return nullptr;
        std::string utf8 = Utf16ToUtf8(path);
        return Effekseer::ModelRef(AsModel(cb_.load_path(cb_.user_data, utf8.c_str())));
    }

    Effekseer::ModelRef Load(const void* data, int32_t size) override {
        if (detached_.load(std::memory_order_acquire) || !cb_.load_memory)
            return nullptr;
        return Effekseer::ModelRef(AsModel(cb_.load_memory(cb_.user_data, data, size)));
    }

    void Unload(Effekseer::ModelRef data) override {
        if (!detached_.load(std::memory_order_acquire) && cb_.unload && data)
            cb_.unload(cb_.user_data, reinterpret_cast<EfkModelHandle>(data.Get()));
    }
};

class BridgeMaterialLoader final : public Effekseer::MaterialLoader {
    std::atomic<bool> detached_{false};
    EfkMaterialLoaderCallbacks cb_;
public:
    explicit BridgeMaterialLoader(const EfkMaterialLoaderCallbacks& cb) : cb_(cb) {}
    void Detach() { detached_.store(true, std::memory_order_release); }

    Effekseer::MaterialRef Load(const char16_t* path) override {
        if (detached_.load(std::memory_order_acquire) || !cb_.load_path)
            return nullptr;
        std::string utf8 = Utf16ToUtf8(path);
        return Effekseer::MaterialRef(AsMaterial(cb_.load_path(cb_.user_data, utf8.c_str())));
    }

    Effekseer::MaterialRef Load(const void* data, int32_t size, Effekseer::MaterialFileType fileType) override {
        if (detached_.load(std::memory_order_acquire) || !cb_.load_memory)
            return nullptr;
        return Effekseer::MaterialRef(AsMaterial(cb_.load_memory(cb_.user_data, data, size, static_cast<int32_t>(fileType))));
    }

    void Unload(Effekseer::MaterialRef data) override {
        if (!detached_.load(std::memory_order_acquire) && cb_.unload && data)
            cb_.unload(cb_.user_data, reinterpret_cast<EfkMaterialHandle>(data.Get()));
    }
};

class BridgeCurveLoader final : public Effekseer::CurveLoader {
    std::atomic<bool> detached_{false};
    EfkCurveLoaderCallbacks cb_;
public:
    explicit BridgeCurveLoader(const EfkCurveLoaderCallbacks& cb) : cb_(cb) {}
    void Detach() { detached_.store(true, std::memory_order_release); }

    Effekseer::CurveRef Load(const char16_t* path) override {
        if (detached_.load(std::memory_order_acquire) || !cb_.load_path)
            return nullptr;
        std::string utf8 = Utf16ToUtf8(path);
        return Effekseer::CurveRef(AsCurve(cb_.load_path(cb_.user_data, utf8.c_str())));
    }

    Effekseer::CurveRef Load(const void* data, int32_t size) override {
        if (detached_.load(std::memory_order_acquire) || !cb_.load_memory)
            return nullptr;
        return Effekseer::CurveRef(AsCurve(cb_.load_memory(cb_.user_data, data, size)));
    }

    void Unload(Effekseer::CurveRef data) override {
        if (!detached_.load(std::memory_order_acquire) && cb_.unload && data)
            cb_.unload(cb_.user_data, reinterpret_cast<EfkCurveHandle>(data.Get()));
    }
};

class BridgeVectorFieldLoader final : public Effekseer::VectorFieldLoader {
    std::atomic<bool> detached_{false};
    EfkVectorFieldLoaderCallbacks cb_;
public:
    explicit BridgeVectorFieldLoader(const EfkVectorFieldLoaderCallbacks& cb) : cb_(cb) {}
    void Detach() { detached_.store(true, std::memory_order_release); }

    Effekseer::VectorFieldRef Load(const char16_t* path) override {
        if (detached_.load(std::memory_order_acquire) || !cb_.load_path)
            return nullptr;
        std::string utf8 = Utf16ToUtf8(path);
        return Effekseer::VectorFieldRef(AsVectorField(cb_.load_path(cb_.user_data, utf8.c_str())));
    }

    Effekseer::VectorFieldRef Load(const void* data, int32_t size) override {
        if (detached_.load(std::memory_order_acquire) || !cb_.load_memory)
            return nullptr;
        return Effekseer::VectorFieldRef(AsVectorField(cb_.load_memory(cb_.user_data, data, size)));
    }

    void Unload(Effekseer::VectorFieldRef data) override {
        if (!detached_.load(std::memory_order_acquire) && cb_.unload && data)
            cb_.unload(cb_.user_data, reinterpret_cast<EfkVectorFieldHandle>(data.Get()));
    }
};

class BridgeSoundData final : public Effekseer::SoundData {
public:
    uintptr_t user_handle = 0;
    explicit BridgeSoundData(uintptr_t h) : user_handle(h) {}
};

class BridgeSoundLoader final : public Effekseer::SoundLoader {
    std::atomic<bool> detached_{false};
    EfkSoundLoaderCallbacks cb_;
public:
    explicit BridgeSoundLoader(const EfkSoundLoaderCallbacks& cb) : cb_(cb) {}
    void Detach() { detached_.store(true, std::memory_order_release); }

    Effekseer::SoundDataRef Load(const char16_t* path) override {
        if (detached_.load(std::memory_order_acquire) || !cb_.load_path)
            return nullptr;
        std::string utf8 = Utf16ToUtf8(path);
        return Effekseer::SoundDataRef(AsSoundData(cb_.load_path(cb_.user_data, utf8.c_str())));
    }

    Effekseer::SoundDataRef Load(const void* data, int32_t size) override {
        if (detached_.load(std::memory_order_acquire) || !cb_.load_memory)
            return nullptr;
        return Effekseer::SoundDataRef(AsSoundData(cb_.load_memory(cb_.user_data, data, size)));
    }

    void Unload(Effekseer::SoundDataRef data) override {
        if (!detached_.load(std::memory_order_acquire) && cb_.unload && data)
            cb_.unload(cb_.user_data, reinterpret_cast<EfkSoundDataHandle>(data.Get()));
    }
};

class BridgeSoundPlayer final : public Effekseer::SoundPlayer {
    std::atomic<bool> detached_{false};
    EfkSoundPlayerCallbacks cb_;
public:
    explicit BridgeSoundPlayer(const EfkSoundPlayerCallbacks& cb) : cb_(cb) {}
    void Detach() { detached_.store(true, std::memory_order_release); }

    Effekseer::SoundHandle Play(Effekseer::SoundTag tag, const InstanceParameter& parameter) override {
        if (detached_.load(std::memory_order_acquire) || !cb_.play)
            return nullptr;
        EfkSoundInstanceParameter cp{};
        cp.data = reinterpret_cast<EfkSoundDataHandle>(parameter.Data.Get());
        cp.volume = parameter.Volume;
        cp.pan = parameter.Pan;
        cp.pitch = parameter.Pitch;
        cp.mode_3d = parameter.Mode3D ? 1 : 0;
        cp.position = ToC(parameter.Position);
        cp.distance = parameter.Distance;
        cp.user_data = parameter.UserData;
        return reinterpret_cast<Effekseer::SoundHandle>(cb_.play(cb_.user_data, reinterpret_cast<uintptr_t>(tag), &cp));
    }

    void Stop(Effekseer::SoundHandle handle, Effekseer::SoundTag tag) override {
        if (!detached_.load(std::memory_order_acquire) && cb_.stop)
            cb_.stop(cb_.user_data, reinterpret_cast<uintptr_t>(handle), reinterpret_cast<uintptr_t>(tag));
    }

    void Pause(Effekseer::SoundHandle handle, Effekseer::SoundTag tag, bool pause) override {
        if (!detached_.load(std::memory_order_acquire) && cb_.pause)
            cb_.pause(cb_.user_data, reinterpret_cast<uintptr_t>(handle), reinterpret_cast<uintptr_t>(tag), pause ? 1 : 0);
    }

    bool CheckPlaying(Effekseer::SoundHandle handle, Effekseer::SoundTag tag) override {
        if (!detached_.load(std::memory_order_acquire) && cb_.check_playing)
            return cb_.check_playing(cb_.user_data, reinterpret_cast<uintptr_t>(handle), reinterpret_cast<uintptr_t>(tag)) != 0;
        return false;
    }

    void StopTag(Effekseer::SoundTag tag) override {
        if (!detached_.load(std::memory_order_acquire) && cb_.stop_tag)
            cb_.stop_tag(cb_.user_data, reinterpret_cast<uintptr_t>(tag));
    }

    void PauseTag(Effekseer::SoundTag tag, bool pause) override {
        if (!detached_.load(std::memory_order_acquire) && cb_.pause_tag)
            cb_.pause_tag(cb_.user_data, reinterpret_cast<uintptr_t>(tag), pause ? 1 : 0);
    }

    bool CheckPlayingTag(Effekseer::SoundTag tag) override {
        if (!detached_.load(std::memory_order_acquire) && cb_.check_playing_tag)
            return cb_.check_playing_tag(cb_.user_data, reinterpret_cast<uintptr_t>(tag)) != 0;
        return false;
    }

    void StopAll() override {
        if (!detached_.load(std::memory_order_acquire) && cb_.stop_all)
            cb_.stop_all(cb_.user_data);
    }
};

} // namespace

extern "C" {

/* Memory & Logging */
void efk_free_string(char* str) {
    delete[] str;
}

int32_t efk_get_model_instance_count(void) {
    return kModelInstanceCount;
}

void efk_set_logger(EfkLogCallback callback, void* user_data) {
    if (!callback) {
        Effekseer::SetLogger(nullptr);
        return;
    }
    Effekseer::SetLogger([callback, user_data](Effekseer::LogType type, const std::string& msg) {
        callback(user_data, static_cast<int32_t>(type), msg.c_str());
    });
}

void efk_clear_logger(void) {
    Effekseer::SetLogger(nullptr);
}

void efk_log(int32_t log_type, const char* message) {
    Effekseer::Log(static_cast<Effekseer::LogType>(log_type), message ? message : "");
}

/* Setting */
EfkSettingHandle efk_setting_create(void) {
    return ReturnRef<Effekseer::Setting, EfkSettingHandle>(Effekseer::Setting::Create());
}

void efk_setting_release(EfkSettingHandle setting) {
    if (auto* s = AsSetting(setting))
        s->Release();
}

int32_t efk_setting_get_coordinate_system(EfkSettingHandle setting) {
    return setting ? static_cast<int32_t>(AsSetting(setting)->GetCoordinateSystem()) : 0;
}

void efk_setting_set_coordinate_system(EfkSettingHandle setting, int32_t coordinate_system) {
    if (auto* s = AsSetting(setting))
        s->SetCoordinateSystem(static_cast<Effekseer::CoordinateSystem>(coordinate_system));
}

void efk_setting_set_is_file_cache_enabled(EfkSettingHandle setting, bool enabled) {
    if (auto* s = AsSetting(setting))
        s->SetIsFileCacheEnabled(enabled);
}

void efk_setting_set_effect_loader(EfkSettingHandle setting, EfkEffectLoaderHandle loader) {
    if (auto* s = AsSetting(setting))
        s->SetEffectLoader(Retain(AsEffectLoader(loader)));
}

void efk_setting_set_texture_loader(EfkSettingHandle setting, EfkTextureLoaderHandle loader) {
    if (auto* s = AsSetting(setting))
        s->SetTextureLoader(Retain(AsTextureLoader(loader)));
}

void efk_setting_set_model_loader(EfkSettingHandle setting, EfkModelLoaderHandle loader) {
    if (auto* s = AsSetting(setting))
        s->SetModelLoader(Retain(AsModelLoader(loader)));
}

void efk_setting_set_material_loader(EfkSettingHandle setting, EfkMaterialLoaderHandle loader) {
    if (auto* s = AsSetting(setting))
        s->SetMaterialLoader(Retain(AsMaterialLoader(loader)));
}

void efk_setting_set_sound_loader(EfkSettingHandle setting, EfkSoundLoaderHandle loader) {
    if (auto* s = AsSetting(setting))
        s->SetSoundLoader(Retain(AsSoundLoader(loader)));
}

void efk_setting_set_curve_loader(EfkSettingHandle setting, EfkCurveLoaderHandle loader) {
    if (auto* s = AsSetting(setting))
        s->SetCurveLoader(Retain(AsCurveLoader(loader)));
}

void efk_setting_set_vector_field_loader(EfkSettingHandle setting, EfkVectorFieldLoaderHandle loader) {
    if (auto* s = AsSetting(setting))
        s->SetVectorFieldLoader(Retain(AsVectorFieldLoader(loader)));
}

/* Manager */
EfkManagerHandle efk_manager_create(int32_t instance_max, bool auto_flip) {
    return ReturnRef<Effekseer::Manager, EfkManagerHandle>(Effekseer::Manager::Create(instance_max, auto_flip));
}

void efk_manager_release(EfkManagerHandle manager) {
    if (auto* m = AsManager(manager))
        m->Release();
}

void efk_manager_launch_worker_threads(EfkManagerHandle manager, uint32_t thread_count) {
    if (auto* m = AsManager(manager))
        m->LaunchWorkerThreads(thread_count);
}

int32_t efk_manager_get_coordinate_system(EfkManagerHandle manager) {
    return manager ? static_cast<int32_t>(AsManager(manager)->GetCoordinateSystem()) : 0;
}

void efk_manager_set_coordinate_system(EfkManagerHandle manager, int32_t coordinate_system) {
    if (auto* m = AsManager(manager))
        m->SetCoordinateSystem(static_cast<Effekseer::CoordinateSystem>(coordinate_system));
}

int32_t efk_manager_get_coordinate_system_mode(EfkManagerHandle manager) {
    return manager ? static_cast<int32_t>(AsManager(manager)->GetCoordinateSystemMode()) : 0;
}

void efk_manager_set_coordinate_system_mode(EfkManagerHandle manager, int32_t mode) {
    if (auto* m = AsManager(manager))
        m->SetCoordinateSystemMode(static_cast<Effekseer::CoordinateSystemMode>(mode));
}

EfkMatrix44 efk_manager_get_coordinate_system_transform(EfkManagerHandle manager) {
    if (!manager)
        return {};
    return ToC(AsManager(manager)->GetCoordinateSystemTransform().ToExternal);
}

bool efk_manager_set_coordinate_system_transform(EfkManagerHandle manager, const EfkMatrix44* to_external) {
    if (!manager || !to_external)
        return false;
    Effekseer::CoordinateSystemTransform t;
    t.ToExternal = FromC(*to_external);
    return AsManager(manager)->SetCoordinateSystemTransform(t);
}

EfkSettingHandle efk_manager_get_setting(EfkManagerHandle manager) {
    if (!manager)
        return nullptr;
    return ReturnRef<Effekseer::Setting, EfkSettingHandle>(AsManager(manager)->GetSetting());
}

void efk_manager_set_setting(EfkManagerHandle manager, EfkSettingHandle setting) {
    if (auto* m = AsManager(manager))
        m->SetSetting(Retain(AsSetting(setting)));
}

void efk_manager_set_effect_loader(EfkManagerHandle manager, EfkEffectLoaderHandle loader) {
    if (auto* m = AsManager(manager))
        m->SetEffectLoader(Retain(AsEffectLoader(loader)));
}

void efk_manager_set_texture_loader(EfkManagerHandle manager, EfkTextureLoaderHandle loader) {
    if (auto* m = AsManager(manager))
        m->SetTextureLoader(Retain(AsTextureLoader(loader)));
}

void efk_manager_set_model_loader(EfkManagerHandle manager, EfkModelLoaderHandle loader) {
    if (auto* m = AsManager(manager))
        m->SetModelLoader(Retain(AsModelLoader(loader)));
}

void efk_manager_set_material_loader(EfkManagerHandle manager, EfkMaterialLoaderHandle loader) {
    if (auto* m = AsManager(manager))
        m->SetMaterialLoader(Retain(AsMaterialLoader(loader)));
}

void efk_manager_set_curve_loader(EfkManagerHandle manager, EfkCurveLoaderHandle loader) {
    if (auto* m = AsManager(manager))
        m->SetCurveLoader(Retain(AsCurveLoader(loader)));
}

void efk_manager_set_sound_loader(EfkManagerHandle manager, EfkSoundLoaderHandle loader) {
    if (auto* m = AsManager(manager))
        m->SetSoundLoader(Retain(AsSoundLoader(loader)));
}

void efk_manager_set_sound_player(EfkManagerHandle manager, EfkSoundPlayerHandle player) {
    if (auto* m = AsManager(manager))
        m->SetSoundPlayer(Retain(AsSoundPlayer(player)));
}

void efk_manager_set_collision_callback(EfkManagerHandle manager, EfkCollisionCallback callback, void* user_data) {
    auto* m = AsManager(manager);
    if (!m)
        return;
    if (!callback) {
        m->SetCollisionCallback(nullptr);
        return;
    }
    m->SetCollisionCallback([callback, user_data](
        const Effekseer::Vector3D& start,
        const Effekseer::Vector3D& end,
        Effekseer::Vector3D& outPos,
        Effekseer::Vector3D& outNormal) -> bool {
        EfkVector3f p{};
        EfkVector3f n{};
        bool hit = callback(user_data, ToC(start), ToC(end), &p, &n) != 0;
        if (hit) {
            outPos = FromC(p);
            outNormal = FromC(n);
        }
        return hit;
    });
}

void efk_manager_set_removing_callback(EfkManagerHandle manager, int32_t handle, EfkEffectRemovingCallback callback, void* user_data) {
    auto* m = AsManager(manager);
    if (!m)
        return;
    if (!callback) {
        m->SetRemovingCallback(handle, nullptr);
        return;
    }
    m->SetRemovingCallback(handle, [callback, user_data](Effekseer::Manager*, Effekseer::Handle h, bool isRemovingManager) {
        callback(user_data, h, isRemovingManager ? 1 : 0);
    });
}

int32_t efk_manager_play(EfkManagerHandle manager, EfkEffectHandle effect, EfkVector3f position, int32_t start_frame) {
    if (!manager || !effect)
        return -1;
    return AsManager(manager)->Play(Retain(AsEffect(effect)), FromC(position), start_frame);
}

int32_t efk_manager_play_ex(EfkManagerHandle manager, const EfkPlayParameter* parameter) {
    if (!manager || !parameter || !parameter->effect)
        return -1;
    Effekseer::Manager::PlayParameter p;
    p.Effect = Retain(AsEffect(parameter->effect));
    p.Position = FromC(parameter->position);
    p.Rotation = FromC(parameter->rotation);
    p.Scale = FromC(parameter->scale);
    p.StartFrame = parameter->start_frame;
    p.Flip.FlipX = parameter->flip.flip_x != 0;
    p.Flip.FlipY = parameter->flip.flip_y != 0;
    p.Flip.FlipZ = parameter->flip.flip_z != 0;
    if (parameter->external_models && parameter->external_model_count > 0) {
        p.ExternalModels.reserve(static_cast<size_t>(parameter->external_model_count));
        for (int32_t i = 0; i < parameter->external_model_count; ++i) {
            const auto& em = parameter->external_models[i];
            p.ExternalModels.emplace_back(Retain(AsModel(em.model)), FromC(em.transform));
        }
    }
    return AsManager(manager)->Play(p);
}

void efk_manager_stop_effect(EfkManagerHandle manager, int32_t handle) {
    if (auto* m = AsManager(manager)) m->StopEffect(handle);
}

void efk_manager_stop_all_effects(EfkManagerHandle manager) {
    if (auto* m = AsManager(manager)) m->StopAllEffects();
}

void efk_manager_stop_root(EfkManagerHandle manager, int32_t handle) {
    if (auto* m = AsManager(manager)) m->StopRoot(handle);
}

void efk_manager_stop_root_effect(EfkManagerHandle manager, EfkEffectHandle effect) {
    if (auto* m = AsManager(manager)) m->StopRoot(Retain(AsEffect(effect)));
}

bool efk_manager_exists(EfkManagerHandle manager, int32_t handle) {
    return manager && AsManager(manager)->Exists(handle);
}

EfkEffectHandle efk_manager_get_effect(EfkManagerHandle manager, int32_t handle) {
    if (!manager) return nullptr;
    return ReturnRef<Effekseer::Effect, EfkEffectHandle>(AsManager(manager)->GetEffect(handle));
}

int32_t efk_manager_get_instance_count(EfkManagerHandle manager, int32_t handle) {
    return manager ? AsManager(manager)->GetInstanceCount(handle) : 0;
}

int32_t efk_manager_get_total_instance_count(EfkManagerHandle manager) {
    return manager ? AsManager(manager)->GetTotalInstanceCount() : 0;
}

int32_t efk_manager_get_rest_instances_count(EfkManagerHandle manager) {
    return manager ? AsManager(manager)->GetRestInstancesCount() : 0;
}

int32_t efk_manager_get_current_lod(EfkManagerHandle manager, int32_t handle) {
    return manager ? AsManager(manager)->GetCurrentLOD(handle) : 0;
}

EfkLayerParameter efk_manager_get_layer_parameter(EfkManagerHandle manager, int32_t layer) {
    EfkLayerParameter out{};
    if (auto* m = AsManager(manager)) {
        const auto& lp = m->GetLayerParameter(layer);
        out.viewer_position = ToC(lp.ViewerPosition);
        out.distance_bias = lp.DistanceBias;
    }
    return out;
}

void efk_manager_set_layer_parameter(EfkManagerHandle manager, int32_t layer, const EfkLayerParameter* param) {
    if (!manager || !param) return;
    Effekseer::Manager::LayerParameter lp;
    lp.ViewerPosition = FromC(param->viewer_position);
    lp.DistanceBias = param->distance_bias;
    AsManager(manager)->SetLayerParameter(layer, lp);
}

EfkMatrix43 efk_manager_get_matrix(EfkManagerHandle manager, int32_t handle) {
    return manager ? ToC(AsManager(manager)->GetMatrix(handle)) : EfkMatrix43{};
}

void efk_manager_set_matrix(EfkManagerHandle manager, int32_t handle, const EfkMatrix43* mat) {
    if (manager && mat) AsManager(manager)->SetMatrix(handle, FromC(*mat));
}

EfkMatrix43 efk_manager_get_base_matrix(EfkManagerHandle manager, int32_t handle) {
    return manager ? ToC(AsManager(manager)->GetBaseMatrix(handle)) : EfkMatrix43{};
}

void efk_manager_set_base_matrix(EfkManagerHandle manager, int32_t handle, const EfkMatrix43* mat) {
    if (manager && mat) AsManager(manager)->SetBaseMatrix(handle, FromC(*mat));
}

EfkVector3f efk_manager_get_location(EfkManagerHandle manager, int32_t handle) {
    return manager ? ToC(AsManager(manager)->GetLocation(handle)) : EfkVector3f{};
}

void efk_manager_set_location(EfkManagerHandle manager, int32_t handle, EfkVector3f location) {
    if (auto* m = AsManager(manager)) m->SetLocation(handle, FromC(location));
}

void efk_manager_add_location(EfkManagerHandle manager, int32_t handle, EfkVector3f location) {
    if (auto* m = AsManager(manager)) m->AddLocation(handle, FromC(location));
}

void efk_manager_set_rotation(EfkManagerHandle manager, int32_t handle, float x, float y, float z) {
    if (auto* m = AsManager(manager)) m->SetRotation(handle, x, y, z);
}

void efk_manager_set_rotation_axis(EfkManagerHandle manager, int32_t handle, EfkVector3f axis, float angle) {
    if (auto* m = AsManager(manager)) m->SetRotation(handle, FromC(axis), angle);
}

void efk_manager_set_scale(EfkManagerHandle manager, int32_t handle, float x, float y, float z) {
    if (auto* m = AsManager(manager)) m->SetScale(handle, x, y, z);
}

EfkEffectFlipParameter efk_manager_get_effect_flip(EfkManagerHandle manager, int32_t handle) {
    EfkEffectFlipParameter out{};
    if (auto* m = AsManager(manager)) {
        auto f = m->GetEffectFlip(handle);
        out.flip_x = f.FlipX ? 1 : 0;
        out.flip_y = f.FlipY ? 1 : 0;
        out.flip_z = f.FlipZ ? 1 : 0;
    }
    return out;
}

void efk_manager_set_effect_flip(EfkManagerHandle manager, int32_t handle, EfkEffectFlipParameter flip) {
    if (auto* m = AsManager(manager)) {
        Effekseer::EffectFlipParameter f;
        f.FlipX = flip.flip_x != 0;
        f.FlipY = flip.flip_y != 0;
        f.FlipZ = flip.flip_z != 0;
        m->SetEffectFlip(handle, f);
    }
}

void efk_manager_set_all_color(EfkManagerHandle manager, int32_t handle, EfkColor color) {
    if (auto* m = AsManager(manager)) m->SetAllColor(handle, FromC(color));
}

void efk_manager_set_target_location(EfkManagerHandle manager, int32_t handle, EfkVector3f location) {
    if (auto* m = AsManager(manager)) m->SetTargetLocation(handle, FromC(location));
}

float efk_manager_get_dynamic_input(EfkManagerHandle manager, int32_t handle, int32_t index) {
    return manager ? AsManager(manager)->GetDynamicInput(handle, index) : 0.0f;
}

void efk_manager_set_dynamic_input(EfkManagerHandle manager, int32_t handle, int32_t index, float value) {
    if (auto* m = AsManager(manager)) m->SetDynamicInput(handle, index, value);
}

void efk_manager_send_trigger(EfkManagerHandle manager, int32_t handle, int32_t index) {
    if (auto* m = AsManager(manager)) m->SendTrigger(handle, index);
}

bool efk_manager_get_shown(EfkManagerHandle manager, int32_t handle) {
    return manager && AsManager(manager)->GetShown(handle);
}

void efk_manager_set_shown(EfkManagerHandle manager, int32_t handle, bool shown) {
    if (auto* m = AsManager(manager)) m->SetShown(handle, shown);
}

bool efk_manager_get_paused(EfkManagerHandle manager, int32_t handle) {
    return manager && AsManager(manager)->GetPaused(handle);
}

void efk_manager_set_paused(EfkManagerHandle manager, int32_t handle, bool paused) {
    if (auto* m = AsManager(manager)) m->SetPaused(handle, paused);
}

void efk_manager_set_paused_to_all_effects(EfkManagerHandle manager, bool paused) {
    if (auto* m = AsManager(manager)) m->SetPausedToAllEffects(paused);
}

bool efk_manager_get_spawn_disabled(EfkManagerHandle manager, int32_t handle) {
    return manager && AsManager(manager)->GetSpawnDisabled(handle);
}

void efk_manager_set_spawn_disabled(EfkManagerHandle manager, int32_t handle, bool spawn_disabled) {
    if (auto* m = AsManager(manager)) m->SetSpawnDisabled(handle, spawn_disabled);
}

int32_t efk_manager_get_layer(EfkManagerHandle manager, int32_t handle) {
    return manager ? AsManager(manager)->GetLayer(handle) : 0;
}

void efk_manager_set_layer(EfkManagerHandle manager, int32_t handle, int32_t layer) {
    if (auto* m = AsManager(manager)) m->SetLayer(handle, layer);
}

int64_t efk_manager_get_group_mask(EfkManagerHandle manager, int32_t handle) {
    return manager ? AsManager(manager)->GetGroupMask(handle) : 0;
}

void efk_manager_set_group_mask(EfkManagerHandle manager, int32_t handle, int64_t group_mask) {
    if (auto* m = AsManager(manager)) m->SetGroupMask(handle, group_mask);
}

float efk_manager_get_speed(EfkManagerHandle manager, int32_t handle) {
    return manager ? AsManager(manager)->GetSpeed(handle) : 1.0f;
}

void efk_manager_set_speed(EfkManagerHandle manager, int32_t handle, float speed) {
    if (auto* m = AsManager(manager)) m->SetSpeed(handle, speed);
}

void efk_manager_set_time_scale_by_group(EfkManagerHandle manager, int64_t group_mask, float time_scale) {
    if (auto* m = AsManager(manager)) m->SetTimeScaleByGroup(group_mask, time_scale);
}

void efk_manager_set_time_scale_by_handle(EfkManagerHandle manager, int32_t handle, float time_scale) {
    if (auto* m = AsManager(manager)) m->SetTimeScaleByHandle(handle, time_scale);
}

void efk_manager_set_auto_drawing(EfkManagerHandle manager, int32_t handle, bool auto_draw) {
    if (auto* m = AsManager(manager)) m->SetAutoDrawing(handle, auto_draw);
}

void* efk_manager_get_user_data(EfkManagerHandle manager, int32_t handle) {
    return manager ? AsManager(manager)->GetUserData(handle) : nullptr;
}

void efk_manager_set_user_data(EfkManagerHandle manager, int32_t handle, void* user_data) {
    if (auto* m = AsManager(manager)) m->SetUserData(handle, user_data);
}

void efk_manager_set_random_seed(EfkManagerHandle manager, int32_t handle, int32_t seed) {
    if (auto* m = AsManager(manager)) m->SetRandomSeed(handle, seed);
}

void efk_manager_flip(EfkManagerHandle manager) {
    if (auto* m = AsManager(manager)) m->Flip();
}

void efk_manager_update(EfkManagerHandle manager, float delta_frame) {
    if (auto* m = AsManager(manager)) m->Update(delta_frame);
}

void efk_manager_update_ex(EfkManagerHandle manager, const EfkUpdateParameter* parameter) {
    if (!manager || !parameter) return;
    Effekseer::Manager::UpdateParameter p;
    p.DeltaFrame = parameter->delta_frame;
    p.UpdateInterval = parameter->update_interval;
    p.SyncUpdate = parameter->sync_update != 0;
    AsManager(manager)->Update(p);
}

void efk_manager_begin_update(EfkManagerHandle manager) {
    if (auto* m = AsManager(manager)) m->BeginUpdate();
}

void efk_manager_end_update(EfkManagerHandle manager) {
    if (auto* m = AsManager(manager)) m->EndUpdate();
}

void efk_manager_update_handle(EfkManagerHandle manager, int32_t handle, float delta_frame) {
    if (auto* m = AsManager(manager)) m->UpdateHandle(handle, delta_frame);
}

void efk_manager_update_handle_to_move_to_frame(EfkManagerHandle manager, int32_t handle, float frame) {
    if (auto* m = AsManager(manager)) m->UpdateHandleToMoveToFrame(handle, frame);
}

void efk_manager_draw(EfkManagerHandle manager, const EfkDrawParameter* draw_parameter) {
    if (auto* m = AsManager(manager)) m->Draw(FromCDrawParam(draw_parameter));
}

void efk_manager_draw_back(EfkManagerHandle manager, const EfkDrawParameter* draw_parameter) {
    if (auto* m = AsManager(manager)) m->DrawBack(FromCDrawParam(draw_parameter));
}

void efk_manager_draw_front(EfkManagerHandle manager, const EfkDrawParameter* draw_parameter) {
    if (auto* m = AsManager(manager)) m->DrawFront(FromCDrawParam(draw_parameter));
}

void efk_manager_draw_handle(EfkManagerHandle manager, int32_t handle, const EfkDrawParameter* draw_parameter) {
    if (auto* m = AsManager(manager)) m->DrawHandle(handle, FromCDrawParam(draw_parameter));
}

void efk_manager_draw_handle_back(EfkManagerHandle manager, int32_t handle, const EfkDrawParameter* draw_parameter) {
    if (auto* m = AsManager(manager)) m->DrawHandleBack(handle, FromCDrawParam(draw_parameter));
}

void efk_manager_draw_handle_front(EfkManagerHandle manager, int32_t handle, const EfkDrawParameter* draw_parameter) {
    if (auto* m = AsManager(manager)) m->DrawHandleFront(handle, FromCDrawParam(draw_parameter));
}

bool efk_manager_get_is_culled(EfkManagerHandle manager, int32_t handle, const EfkDrawParameter* draw_parameter) {
    return manager && AsManager(manager)->GetIsCulled(handle, FromCDrawParam(draw_parameter));
}

int32_t efk_manager_get_camera_culling_mask_to_show_all_effects(EfkManagerHandle manager) {
    return manager ? AsManager(manager)->GetCameraCullingMaskToShowAllEffects() : 0;
}

int32_t efk_manager_get_update_time(EfkManagerHandle manager) {
    return manager ? AsManager(manager)->GetUpdateTime() : 0;
}

int32_t efk_manager_get_draw_time(EfkManagerHandle manager) {
    return manager ? AsManager(manager)->GetDrawTime() : 0;
}

EfkDrawTime efk_manager_get_draw_time_breakdown(EfkManagerHandle manager) {
    EfkDrawTime out{};
    if (auto* m = AsManager(manager)) {
        auto dt = m->GetDrawTimeBreakdown();
        out.worker_thread_wait = dt.WorkerThreadWait;
        out.mutex_lock = dt.MutexLock;
        out.culling = dt.Culling;
        out.sorting = dt.Sorting;
        out.draw_sets = dt.DrawSets;
        out.gpu_particles = dt.GpuParticles;
        out.total = dt.Total;
    }
    return out;
}

void efk_manager_lock_rendering(EfkManagerHandle manager) {
    if (auto* m = AsManager(manager)) m->LockRendering();
}

void efk_manager_unlock_rendering(EfkManagerHandle manager) {
    if (auto* m = AsManager(manager)) m->UnlockRendering();
}

/* Effect */
EfkEffectHandle efk_effect_create_from_memory(EfkManagerHandle manager, const void* data, int32_t size, float magnification, const char* material_path) {
    if (!manager || !data || size <= 0) return nullptr;
    std::u16string matPath = material_path ? Utf8ToUtf16(material_path) : std::u16string();
    return ReturnRef<Effekseer::Effect, EfkEffectHandle>(
        Effekseer::Effect::Create(Retain(AsManager(manager)), data, size, magnification, material_path ? matPath.c_str() : nullptr));
}

EfkEffectHandle efk_effect_create_from_path(EfkManagerHandle manager, const char* path, float magnification, const char* material_path) {
    if (!manager || !path) return nullptr;
    std::u16string p = Utf8ToUtf16(path);
    std::u16string matPath = material_path ? Utf8ToUtf16(material_path) : std::u16string();
    return ReturnRef<Effekseer::Effect, EfkEffectHandle>(
        Effekseer::Effect::Create(Retain(AsManager(manager)), p.c_str(), magnification, material_path ? matPath.c_str() : nullptr));
}

EfkEffectHandle efk_effect_create_from_memory_with_setting(EfkSettingHandle setting, const void* data, int32_t size, float magnification, const char* material_path) {
    if (!setting || !data || size <= 0) return nullptr;
    std::u16string matPath = material_path ? Utf8ToUtf16(material_path) : std::u16string();
    return ReturnRef<Effekseer::Effect, EfkEffectHandle>(
        Effekseer::Effect::Create(Retain(AsSetting(setting)), data, size, magnification, material_path ? matPath.c_str() : nullptr));
}

EfkEffectHandle efk_effect_create_from_path_with_setting(EfkSettingHandle setting, const char* path, float magnification, const char* material_path) {
    if (!setting || !path) return nullptr;
    std::u16string p = Utf8ToUtf16(path);
    std::u16string matPath = material_path ? Utf8ToUtf16(material_path) : std::u16string();
    return ReturnRef<Effekseer::Effect, EfkEffectHandle>(
        Effekseer::Effect::Create(Retain(AsSetting(setting)), p.c_str(), magnification, material_path ? matPath.c_str() : nullptr));
}

void efk_effect_release(EfkEffectHandle effect) {
    if (auto* e = AsEffect(effect)) e->Release();
}

char* efk_effect_get_name(EfkEffectHandle effect) {
    return effect ? AllocUtf8FromUtf16(AsEffect(effect)->GetName()) : nullptr;
}

void efk_effect_set_name(EfkEffectHandle effect, const char* name) {
    if (!effect) return;
    std::u16string n = Utf8ToUtf16(name);
    AsEffect(effect)->SetName(n.c_str());
}

float efk_effect_get_magnification(EfkEffectHandle effect) {
    return effect ? AsEffect(effect)->GetMaginification() : 1.0f;
}

int32_t efk_effect_get_version(EfkEffectHandle effect) {
    return effect ? AsEffect(effect)->GetVersion() : 0;
}

int32_t efk_effect_get_color_image_count(EfkEffectHandle effect) { return effect ? AsEffect(effect)->GetColorImageCount() : 0; }
char* efk_effect_get_color_image_path(EfkEffectHandle effect, int32_t index) { return effect ? AllocUtf8FromUtf16(AsEffect(effect)->GetColorImagePath(index)) : nullptr; }
EfkTextureHandle efk_effect_get_color_image(EfkEffectHandle effect, int32_t index) { return effect ? ReturnRef<Effekseer::Texture, EfkTextureHandle>(AsEffect(effect)->GetColorImage(index)) : nullptr; }

int32_t efk_effect_get_normal_image_count(EfkEffectHandle effect) { return effect ? AsEffect(effect)->GetNormalImageCount() : 0; }
char* efk_effect_get_normal_image_path(EfkEffectHandle effect, int32_t index) { return effect ? AllocUtf8FromUtf16(AsEffect(effect)->GetNormalImagePath(index)) : nullptr; }
EfkTextureHandle efk_effect_get_normal_image(EfkEffectHandle effect, int32_t index) { return effect ? ReturnRef<Effekseer::Texture, EfkTextureHandle>(AsEffect(effect)->GetNormalImage(index)) : nullptr; }

int32_t efk_effect_get_distortion_image_count(EfkEffectHandle effect) { return effect ? AsEffect(effect)->GetDistortionImageCount() : 0; }
char* efk_effect_get_distortion_image_path(EfkEffectHandle effect, int32_t index) { return effect ? AllocUtf8FromUtf16(AsEffect(effect)->GetDistortionImagePath(index)) : nullptr; }
EfkTextureHandle efk_effect_get_distortion_image(EfkEffectHandle effect, int32_t index) { return effect ? ReturnRef<Effekseer::Texture, EfkTextureHandle>(AsEffect(effect)->GetDistortionImage(index)) : nullptr; }

int32_t efk_effect_get_wave_count(EfkEffectHandle effect) { return effect ? AsEffect(effect)->GetWaveCount() : 0; }
char* efk_effect_get_wave_path(EfkEffectHandle effect, int32_t index) { return effect ? AllocUtf8FromUtf16(AsEffect(effect)->GetWavePath(index)) : nullptr; }
EfkSoundDataHandle efk_effect_get_wave(EfkEffectHandle effect, int32_t index) { return effect ? ReturnRef<Effekseer::SoundData, EfkSoundDataHandle>(AsEffect(effect)->GetWave(index)) : nullptr; }

int32_t efk_effect_get_model_count(EfkEffectHandle effect) { return effect ? AsEffect(effect)->GetModelCount() : 0; }
char* efk_effect_get_model_path(EfkEffectHandle effect, int32_t index) { return effect ? AllocUtf8FromUtf16(AsEffect(effect)->GetModelPath(index)) : nullptr; }
EfkModelHandle efk_effect_get_model(EfkEffectHandle effect, int32_t index) { return effect ? ReturnRef<Effekseer::Model, EfkModelHandle>(AsEffect(effect)->GetModel(index)) : nullptr; }

int32_t efk_effect_get_material_count(EfkEffectHandle effect) { return effect ? AsEffect(effect)->GetMaterialCount() : 0; }
char* efk_effect_get_material_path(EfkEffectHandle effect, int32_t index) { return effect ? AllocUtf8FromUtf16(AsEffect(effect)->GetMaterialPath(index)) : nullptr; }
EfkMaterialHandle efk_effect_get_material(EfkEffectHandle effect, int32_t index) { return effect ? ReturnRef<Effekseer::Material, EfkMaterialHandle>(AsEffect(effect)->GetMaterial(index)) : nullptr; }

int32_t efk_effect_get_curve_count(EfkEffectHandle effect) { return effect ? AsEffect(effect)->GetCurveCount() : 0; }
char* efk_effect_get_curve_path(EfkEffectHandle effect, int32_t index) { return effect ? AllocUtf8FromUtf16(AsEffect(effect)->GetCurvePath(index)) : nullptr; }
EfkCurveHandle efk_effect_get_curve(EfkEffectHandle effect, int32_t index) { return effect ? ReturnRef<Effekseer::Curve, EfkCurveHandle>(AsEffect(effect)->GetCurve(index)) : nullptr; }

int32_t efk_effect_get_procedural_model_count(EfkEffectHandle effect) { return effect ? AsEffect(effect)->GetProceduralModelCount() : 0; }
EfkModelHandle efk_effect_get_procedural_model(EfkEffectHandle effect, int32_t index) { return effect ? ReturnRef<Effekseer::Model, EfkModelHandle>(AsEffect(effect)->GetProceduralModel(index)) : nullptr; }

void efk_effect_set_texture(EfkEffectHandle effect, int32_t index, int32_t texture_type, EfkTextureHandle texture) {
    if (auto* e = AsEffect(effect)) e->SetTexture(index, static_cast<Effekseer::TextureType>(texture_type), Retain(AsTexture(texture)));
}

void efk_effect_set_sound(EfkEffectHandle effect, int32_t index, EfkSoundDataHandle sound) {
    if (auto* e = AsEffect(effect)) e->SetSound(index, Retain(AsSoundData(sound)));
}

void efk_effect_set_model(EfkEffectHandle effect, int32_t index, EfkModelHandle model) {
    if (auto* e = AsEffect(effect)) e->SetModel(index, Retain(AsModel(model)));
}

void efk_effect_set_material(EfkEffectHandle effect, int32_t index, EfkMaterialHandle material) {
    if (auto* e = AsEffect(effect)) e->SetMaterial(index, Retain(AsMaterial(material)));
}

void efk_effect_set_curve(EfkEffectHandle effect, int32_t index, EfkCurveHandle curve) {
    if (auto* e = AsEffect(effect)) e->SetCurve(index, Retain(AsCurve(curve)));
}

void efk_effect_set_procedural_model(EfkEffectHandle effect, int32_t index, EfkModelHandle model) {
    if (auto* e = AsEffect(effect)) e->SetProceduralModel(index, Retain(AsModel(model)));
}

bool efk_effect_reload_from_memory(EfkEffectHandle effect, const EfkManagerHandle* managers, int32_t managers_count, const void* data, int32_t size, const char* material_path, int32_t reloading_thread_type) {
    if (!effect || !data || size <= 0) return false;
    std::vector<Effekseer::ManagerRef> refs;
    if (managers && managers_count > 0) {
        refs.reserve(static_cast<size_t>(managers_count));
        for (int32_t i = 0; i < managers_count; ++i)
            refs.push_back(Retain(AsManager(managers[i])));
    }
    std::u16string matPath = material_path ? Utf8ToUtf16(material_path) : std::u16string();
    return AsEffect(effect)->Reload(
        refs.empty() ? nullptr : refs.data(),
        static_cast<int32_t>(refs.size()),
        data,
        size,
        material_path ? matPath.c_str() : nullptr,
        static_cast<Effekseer::ReloadingThreadType>(reloading_thread_type));
}

bool efk_effect_reload_from_path(EfkEffectHandle effect, const EfkManagerHandle* managers, int32_t managers_count, const char* path, const char* material_path, int32_t reloading_thread_type) {
    if (!effect || !path) return false;
    std::vector<Effekseer::ManagerRef> refs;
    if (managers && managers_count > 0) {
        refs.reserve(static_cast<size_t>(managers_count));
        for (int32_t i = 0; i < managers_count; ++i)
            refs.push_back(Retain(AsManager(managers[i])));
    }
    std::u16string p = Utf8ToUtf16(path);
    std::u16string matPath = material_path ? Utf8ToUtf16(material_path) : std::u16string();
    return AsEffect(effect)->Reload(
        refs.empty() ? nullptr : refs.data(),
        static_cast<int32_t>(refs.size()),
        p.c_str(),
        material_path ? matPath.c_str() : nullptr,
        static_cast<Effekseer::ReloadingThreadType>(reloading_thread_type));
}

void efk_effect_reload_resources(EfkEffectHandle effect, const void* data, int32_t size, const char* material_path) {
    if (!effect) return;
    std::u16string matPath = material_path ? Utf8ToUtf16(material_path) : std::u16string();
    AsEffect(effect)->ReloadResources(data, size, material_path ? matPath.c_str() : nullptr);
}

void efk_effect_unload_resources(EfkEffectHandle effect) {
    if (auto* e = AsEffect(effect)) e->UnloadResources();
}

EfkEffectTerm efk_effect_calculate_term(EfkEffectHandle effect) {
    EfkEffectTerm out{};
    if (auto* e = AsEffect(effect)) {
        auto t = e->CalculateTerm();
        out.term_min = t.TermMin;
        out.term_max = t.TermMax;
    }
    return out;
}

EfkVector4f efk_effect_get_default_dynamic_inputs(EfkEffectHandle effect) {
    EfkVector4f out{};
    if (auto* e = AsEffect(effect)) {
        auto d = e->GetDefaultDynamicInputs();
        out = {d[0], d[1], d[2], d[3]};
    }
    return out;
}

EfkEffectNodeHandle efk_effect_get_root(EfkEffectHandle effect) {
    return effect ? reinterpret_cast<EfkEffectNodeHandle>(AsEffect(effect)->GetRoot()) : nullptr;
}

/* EffectNode */
int32_t efk_effect_node_get_type(EfkEffectNodeHandle node) {
    return node ? static_cast<int32_t>(AsEffectNode(node)->GetType()) : 0;
}

int32_t efk_effect_node_get_generation(EfkEffectNodeHandle node) {
    return node ? AsEffectNode(node)->GetGeneration() : 0;
}

int32_t efk_effect_node_get_children_count(EfkEffectNodeHandle node) {
    return node ? AsEffectNode(node)->GetChildrenCount() : 0;
}

EfkEffectNodeHandle efk_effect_node_get_child(EfkEffectNodeHandle node, int32_t index) {
    return node ? reinterpret_cast<EfkEffectNodeHandle>(AsEffectNode(node)->GetChild(index)) : nullptr;
}

/* Renderer */
EfkRendererHandle efk_renderer_create(int32_t square_max_count, const EfkRendererCallbacks* callbacks) {
    if (!callbacks)
        return nullptr;
    auto* r = new BridgeRenderer(square_max_count, *callbacks);
    return reinterpret_cast<EfkRendererHandle>(r);
}

void efk_renderer_detach_and_release(EfkRendererHandle renderer) {
    if (auto* r = AsRenderer(renderer)) {
        r->Detach();
        r->Release();
    }
}

void efk_renderer_attach_to_manager(EfkRendererHandle renderer, EfkManagerHandle manager) {
    auto* r = AsRenderer(renderer);
    auto* m = AsManager(manager);
    if (!r || !m)
        return;
    m->SetSpriteRenderer(r->CreateSpriteRenderer());
    m->SetRibbonRenderer(r->CreateRibbonRenderer());
    m->SetRingRenderer(r->CreateRingRenderer());
    m->SetTrackRenderer(r->CreateTrackRenderer());
    m->SetModelRenderer(r->CreateModelRenderer());
}

EfkTextureLoaderHandle efk_renderer_create_texture_loader(EfkRendererHandle renderer, EfkFileInterfaceHandle file_interface, int32_t color_space_type) {
    auto* r = AsRenderer(renderer);
    if (!r) return nullptr;
    return ReturnRef<Effekseer::TextureLoader, EfkTextureLoaderHandle>(
        EffekseerRenderer::CreateTextureLoader(r->GetGraphicsDevice(), Retain(AsFileInterface(file_interface)), static_cast<Effekseer::ColorSpaceType>(color_space_type)));
}

EfkModelLoaderHandle efk_renderer_create_model_loader(EfkRendererHandle renderer, EfkFileInterfaceHandle file_interface) {
    auto* r = AsRenderer(renderer);
    if (!r) return nullptr;
    return ReturnRef<Effekseer::ModelLoader, EfkModelLoaderHandle>(
        r->CreateModelLoader(Retain(AsFileInterface(file_interface))));
}

bool efk_renderer_begin_rendering(EfkRendererHandle renderer) {
    return renderer && AsRenderer(renderer)->BeginRendering();
}

bool efk_renderer_end_rendering(EfkRendererHandle renderer) {
    return renderer && AsRenderer(renderer)->EndRendering();
}

void efk_renderer_reset_render_state(EfkRendererHandle renderer) {
    if (auto* r = AsRenderer(renderer)) r->ResetRenderState();
}

EfkVector3f efk_renderer_get_light_direction(EfkRendererHandle renderer) {
    return renderer ? ToC(AsRenderer(renderer)->GetLightDirection()) : EfkVector3f{};
}

void efk_renderer_set_light_direction(EfkRendererHandle renderer, EfkVector3f direction) {
    if (auto* r = AsRenderer(renderer)) r->SetLightDirection(FromC(direction));
}

EfkColor efk_renderer_get_light_color(EfkRendererHandle renderer) {
    return renderer ? ToC(AsRenderer(renderer)->GetLightColor()) : EfkColor{};
}

void efk_renderer_set_light_color(EfkRendererHandle renderer, EfkColor color) {
    if (auto* r = AsRenderer(renderer)) r->SetLightColor(FromC(color));
}

EfkColor efk_renderer_get_light_ambient_color(EfkRendererHandle renderer) {
    return renderer ? ToC(AsRenderer(renderer)->GetLightAmbientColor()) : EfkColor{};
}

void efk_renderer_set_light_ambient_color(EfkRendererHandle renderer, EfkColor color) {
    if (auto* r = AsRenderer(renderer)) r->SetLightAmbientColor(FromC(color));
}

int32_t efk_renderer_get_square_max_count(EfkRendererHandle renderer) {
    return renderer ? AsRenderer(renderer)->GetSquareMaxCount() : 0;
}

EfkMatrix44 efk_renderer_get_projection_matrix(EfkRendererHandle renderer) {
    return renderer ? ToC(AsRenderer(renderer)->GetProjectionMatrix()) : EfkMatrix44{};
}

void efk_renderer_set_projection_matrix(EfkRendererHandle renderer, const EfkMatrix44* mat) {
    if (renderer && mat) AsRenderer(renderer)->SetProjectionMatrix(FromC(*mat));
}

EfkMatrix44 efk_renderer_get_camera_matrix(EfkRendererHandle renderer) {
    return renderer ? ToC(AsRenderer(renderer)->GetCameraMatrix()) : EfkMatrix44{};
}

void efk_renderer_set_camera_matrix(EfkRendererHandle renderer, const EfkMatrix44* mat) {
    if (renderer && mat) AsRenderer(renderer)->SetCameraMatrix(FromC(*mat));
}

EfkMatrix44 efk_renderer_get_camera_projection_matrix(EfkRendererHandle renderer) {
    return renderer ? ToC(AsRenderer(renderer)->GetCameraProjectionMatrix()) : EfkMatrix44{};
}

EfkVector3f efk_renderer_get_camera_front_direction(EfkRendererHandle renderer) {
    return renderer ? ToC(AsRenderer(renderer)->GetCameraFrontDirection()) : EfkVector3f{};
}

EfkVector3f efk_renderer_get_camera_position(EfkRendererHandle renderer) {
    return renderer ? ToC(AsRenderer(renderer)->GetCameraPosition()) : EfkVector3f{};
}

void efk_renderer_set_camera_parameter(EfkRendererHandle renderer, EfkVector3f front, EfkVector3f position) {
    if (auto* r = AsRenderer(renderer)) r->SetCameraParameter(FromC(front), FromC(position));
}

int32_t efk_renderer_get_draw_call_count(EfkRendererHandle renderer) {
    return renderer ? AsRenderer(renderer)->GetDrawCallCount() : 0;
}

int32_t efk_renderer_get_draw_vertex_count(EfkRendererHandle renderer) {
    return renderer ? AsRenderer(renderer)->GetDrawVertexCount() : 0;
}

void efk_renderer_reset_draw_call_count(EfkRendererHandle renderer) {
    if (auto* r = AsRenderer(renderer)) r->ResetDrawCallCount();
}

void efk_renderer_reset_draw_vertex_count(EfkRendererHandle renderer) {
    if (auto* r = AsRenderer(renderer)) r->ResetDrawVertexCount();
}

int32_t efk_renderer_get_render_mode(EfkRendererHandle renderer) {
    return renderer ? static_cast<int32_t>(AsRenderer(renderer)->GetRenderMode()) : 0;
}

void efk_renderer_set_render_mode(EfkRendererHandle renderer, int32_t render_mode) {
    if (auto* r = AsRenderer(renderer)) r->SetRenderMode(static_cast<Effekseer::RenderMode>(render_mode));
}

int32_t efk_renderer_get_texture_uv_style(EfkRendererHandle renderer) {
    return renderer ? static_cast<int32_t>(AsRenderer(renderer)->GetTextureUVStyle()) : 0;
}

void efk_renderer_set_texture_uv_style(EfkRendererHandle renderer, int32_t style) {
    if (auto* r = AsRenderer(renderer)) r->SetTextureUVStyle(static_cast<EffekseerRenderer::UVStyle>(style));
}

int32_t efk_renderer_get_background_texture_uv_style(EfkRendererHandle renderer) {
    return renderer ? static_cast<int32_t>(AsRenderer(renderer)->GetBackgroundTextureUVStyle()) : 0;
}

void efk_renderer_set_background_texture_uv_style(EfkRendererHandle renderer, int32_t style) {
    if (auto* r = AsRenderer(renderer)) r->SetBackgroundTextureUVStyle(static_cast<EffekseerRenderer::UVStyle>(style));
}

float efk_renderer_get_time(EfkRendererHandle renderer) {
    return renderer ? AsRenderer(renderer)->GetTime() : 0.0f;
}

void efk_renderer_set_time(EfkRendererHandle renderer, float time) {
    if (auto* r = AsRenderer(renderer)) r->SetTime(time);
}

void efk_renderer_set_background(EfkRendererHandle renderer, uintptr_t texture_user_handle, int32_t width, int32_t height, int32_t format) {
    auto* r = AsRenderer(renderer);
    if (!r) return;
    if (texture_user_handle == 0) {
        r->SetBackground(nullptr);
        return;
    }
    Effekseer::Backend::TextureParameter param;
    param.Format = static_cast<Effekseer::Backend::TextureFormatType>(format);
    param.Size = {width, height, 1};
    r->SetBackground(Effekseer::Backend::TextureRef(new BridgeTexture(texture_user_handle, param, r->GetCallbackState(), false)));
}

void efk_renderer_set_depth(EfkRendererHandle renderer, uintptr_t texture_user_handle, int32_t width, int32_t height, int32_t format, const EfkDepthReconstructionParameter* reconstruction_param) {
    auto* r = AsRenderer(renderer);
    if (!r) return;
    EffekseerRenderer::DepthReconstructionParameter dp;
    if (reconstruction_param) {
        dp.DepthBufferScale = reconstruction_param->depth_buffer_scale;
        dp.DepthBufferOffset = reconstruction_param->depth_buffer_offset;
        dp.ProjectionMatrix33 = reconstruction_param->projection_matrix_33;
        dp.ProjectionMatrix34 = reconstruction_param->projection_matrix_34;
        dp.ProjectionMatrix43 = reconstruction_param->projection_matrix_43;
        dp.ProjectionMatrix44 = reconstruction_param->projection_matrix_44;
    }
    if (texture_user_handle == 0) {
        r->SetDepth(nullptr, dp);
        return;
    }
    Effekseer::Backend::TextureParameter param;
    param.Format = static_cast<Effekseer::Backend::TextureFormatType>(format);
    param.Size = {width, height, 1};
    r->SetDepth(Effekseer::Backend::TextureRef(new BridgeTexture(texture_user_handle, param, r->GetCallbackState(), false)), dp);
}

void efk_renderer_set_maintain_gamma_color_in_linear_color_space(EfkRendererHandle renderer, bool value) {
    if (auto* r = AsRenderer(renderer)) r->SetMaintainGammaColorInLinearColorSpace(value);
}

void efk_renderer_set_soft_particle_enabled(EfkRendererHandle renderer, bool enabled) {
    if (auto* r = AsRenderer(renderer)) r->GetImpl()->isSoftParticleEnabled = enabled;
}

void efk_renderer_set_premultiplied_alpha_enabled(EfkRendererHandle renderer, bool enabled) {
    if (auto* r = AsRenderer(renderer)) r->GetImpl()->IsPremultipliedAlphaEnabled = enabled;
}

/* Resources */
EfkTextureHandle efk_texture_create(uintptr_t user_handle, int32_t width, int32_t height, int32_t format) {
    Effekseer::Backend::TextureParameter param;
    param.Format = static_cast<Effekseer::Backend::TextureFormatType>(format);
    param.Size = {width, height, 1};
    auto* tex = new Effekseer::Texture();
    tex->SetBackend(Effekseer::Backend::TextureRef(new BridgeTexture(user_handle, param, nullptr, false)));
    return reinterpret_cast<EfkTextureHandle>(tex);
}

uintptr_t efk_texture_get_user_handle(EfkTextureHandle texture) {
    if (!texture) return 0;
    const auto& backend = AsTexture(texture)->GetBackend();
    return backend ? static_cast<BridgeTexture*>(backend.Get())->user_handle : 0;
}

int32_t efk_texture_get_width(EfkTextureHandle texture) {
    return texture ? AsTexture(texture)->GetWidth() : 0;
}

int32_t efk_texture_get_height(EfkTextureHandle texture) {
    return texture ? AsTexture(texture)->GetHeight() : 0;
}

void efk_texture_release(EfkTextureHandle texture) {
    if (auto* t = AsTexture(texture)) t->Release();
}

EfkModelHandle efk_model_create_from_memory(const void* data, int32_t size) {
    if (!data || size <= 0) return nullptr;
    return reinterpret_cast<EfkModelHandle>(new Effekseer::Model(data, size));
}

EfkModelHandle efk_model_create_from_vertices(const EfkModelVertex* vertices, int32_t vertex_count, const EfkModelFace* faces, int32_t face_count) {
    if (!vertices || vertex_count <= 0 || !faces || face_count <= 0) return nullptr;
    Effekseer::CustomVector<Effekseer::Model::Vertex> v;
    v.resize(static_cast<size_t>(vertex_count));
    std::memcpy(v.data(), vertices, static_cast<size_t>(vertex_count) * sizeof(Effekseer::Model::Vertex));
    Effekseer::CustomVector<Effekseer::Model::Face> f;
    f.resize(static_cast<size_t>(face_count));
    std::memcpy(f.data(), faces, static_cast<size_t>(face_count) * sizeof(Effekseer::Model::Face));
    return reinterpret_cast<EfkModelHandle>(new Effekseer::Model(v, f));
}

int32_t efk_model_get_frame_count(EfkModelHandle model) { return model ? AsModel(model)->GetFrameCount() : 0; }
int32_t efk_model_get_vertex_count(EfkModelHandle model, int32_t frame_index) { return model ? AsModel(model)->GetVertexCount(frame_index) : 0; }
int32_t efk_model_get_face_count(EfkModelHandle model, int32_t frame_index) { return model ? AsModel(model)->GetFaceCount(frame_index) : 0; }
bool efk_model_get_is_valid(EfkModelHandle model) { return model && AsModel(model)->GetIsValid(); }

bool efk_model_store_buffer_to_gpu(EfkModelHandle model, EfkRendererHandle renderer, bool flip_vertex_color) {
    if (!model || !renderer) return false;
    return AsModel(model)->StoreBufferToGPU(AsRenderer(renderer)->GetGraphicsDevice().Get(), flip_vertex_color);
}

void efk_model_release(EfkModelHandle model) {
    if (auto* m = AsModel(model)) m->Release();
}

EfkMaterialHandle efk_material_create(const EfkMaterialCreateInfo* info) {
    if (!info) return nullptr;
    return reinterpret_cast<EfkMaterialHandle>(new BridgeMaterial(*info));
}

uintptr_t efk_material_get_user_handle(EfkMaterialHandle material) {
    return material ? static_cast<BridgeMaterial*>(AsMaterial(material))->user_handle : 0;
}

void efk_material_release(EfkMaterialHandle material) {
    if (auto* m = AsMaterial(material)) m->Release();
}

EfkMaterialFileHandle efk_material_file_create(void) {
    return reinterpret_cast<EfkMaterialFileHandle>(new Effekseer::MaterialFile());
}

void efk_material_file_destroy(EfkMaterialFileHandle material_file) {
    delete AsMaterialFile(material_file);
}

bool efk_material_file_load(EfkMaterialFileHandle material_file, const uint8_t* data, int32_t size) {
    if (!material_file || !data || size <= 0) return false;
    return AsMaterialFile(material_file)->Load(data, size);
}

uint64_t efk_material_file_get_guid(EfkMaterialFileHandle mf) { return mf ? AsMaterialFile(mf)->GetGUID() : 0; }
int32_t efk_material_file_get_shading_model(EfkMaterialFileHandle mf) { return mf ? static_cast<int32_t>(AsMaterialFile(mf)->GetShadingModel()) : 0; }
bool efk_material_file_get_is_simple_vertex(EfkMaterialFileHandle mf) { return mf && AsMaterialFile(mf)->GetIsSimpleVertex(); }
bool efk_material_file_get_has_refraction(EfkMaterialFileHandle mf) { return mf && AsMaterialFile(mf)->GetHasRefraction(); }
const char* efk_material_file_get_generic_code(EfkMaterialFileHandle mf) { return mf ? AsMaterialFile(mf)->GetGenericCode() : nullptr; }
int32_t efk_material_file_get_texture_count(EfkMaterialFileHandle mf) { return mf ? AsMaterialFile(mf)->GetTextureCount() : 0; }
const char* efk_material_file_get_texture_name(EfkMaterialFileHandle mf, int32_t index) { return mf ? AsMaterialFile(mf)->GetTextureName(index) : nullptr; }
int32_t efk_material_file_get_texture_wrap(EfkMaterialFileHandle mf, int32_t index) { return mf ? static_cast<int32_t>(AsMaterialFile(mf)->GetTextureWrap(index)) : 0; }
int32_t efk_material_file_get_texture_color_type(EfkMaterialFileHandle mf, int32_t index) { return mf ? static_cast<int32_t>(AsMaterialFile(mf)->GetTextureColorType(index)) : 0; }
int32_t efk_material_file_get_texture_index(EfkMaterialFileHandle mf, int32_t index) { return mf ? AsMaterialFile(mf)->GetTextureIndex(index) : -1; }
int32_t efk_material_file_get_uniform_count(EfkMaterialFileHandle mf) { return mf ? AsMaterialFile(mf)->GetUniformCount() : 0; }
const char* efk_material_file_get_uniform_name(EfkMaterialFileHandle mf, int32_t index) { return mf ? AsMaterialFile(mf)->GetUniformName(index) : nullptr; }
int32_t efk_material_file_get_uniform_index(EfkMaterialFileHandle mf, int32_t index) { return mf ? AsMaterialFile(mf)->GetUniformIndex(index) : -1; }
int32_t efk_material_file_get_custom_data1_count(EfkMaterialFileHandle mf) { return mf ? AsMaterialFile(mf)->GetCustomData1Count() : 0; }
int32_t efk_material_file_get_custom_data2_count(EfkMaterialFileHandle mf) { return mf ? AsMaterialFile(mf)->GetCustomData2Count() : 0; }

EfkCurveHandle efk_curve_create_from_memory(const void* data, int32_t size) {
    if (!data || size <= 0) return nullptr;
    return reinterpret_cast<EfkCurveHandle>(new Effekseer::Curve(data, size));
}

bool efk_curve_get_is_valid(EfkCurveHandle curve) { return curve && AsCurve(curve)->GetIsValid(); }
float efk_curve_get_length(EfkCurveHandle curve) { return curve ? AsCurve(curve)->GetLength() : 0.0f; }
EfkVector3f efk_curve_calculate_point(EfkCurveHandle curve, float t, float magnification) { return curve ? ToC(AsCurve(curve)->CalcuratePoint(t, magnification)) : EfkVector3f{}; }
void efk_curve_release(EfkCurveHandle curve) { if (auto* c = AsCurve(curve)) c->Release(); }

EfkVectorFieldHandle efk_vector_field_create(int32_t size_x, int32_t size_y, int32_t size_z, int32_t stride) {
    auto* vf = new Effekseer::VectorField();
    vf->Init({size_x, size_y, size_z}, stride);
    return reinterpret_cast<EfkVectorFieldHandle>(vf);
}

void efk_vector_field_get_size(EfkVectorFieldHandle vector_field, int32_t* out_x, int32_t* out_y, int32_t* out_z) {
    if (!vector_field) return;
    auto sz = AsVectorField(vector_field)->GetSize();
    if (out_x) *out_x = sz[0];
    if (out_y) *out_y = sz[1];
    if (out_z) *out_z = sz[2];
}

EfkVector3f efk_vector_field_get_data(EfkVectorFieldHandle vector_field, EfkVector3f position, int32_t sampling_mode) {
    if (!vector_field) return {};
    std::array<float, 3> p{position.x, position.y, position.z};
    auto d = AsVectorField(vector_field)->GetData(p, static_cast<Effekseer::VectorFieldSamplingMode>(sampling_mode));
    return {d[0], d[1], d[2]};
}

void efk_vector_field_release(EfkVectorFieldHandle vector_field) {
    if (auto* vf = AsVectorField(vector_field)) vf->Release();
}

EfkSoundDataHandle efk_sound_data_create(uintptr_t user_handle) {
    return reinterpret_cast<EfkSoundDataHandle>(new BridgeSoundData(user_handle));
}

uintptr_t efk_sound_data_get_user_handle(EfkSoundDataHandle sound_data) {
    return sound_data ? static_cast<BridgeSoundData*>(AsSoundData(sound_data))->user_handle : 0;
}

void efk_sound_data_release(EfkSoundDataHandle sound_data) {
    if (auto* s = AsSoundData(sound_data)) s->Release();
}

/* Default loader factories */
EfkEffectLoaderHandle efk_create_default_effect_loader(EfkFileInterfaceHandle file_interface) {
    return ReturnRef<Effekseer::EffectLoader, EfkEffectLoaderHandle>(
        Effekseer::Effect::CreateEffectLoader(Retain(AsFileInterface(file_interface))));
}

EfkCurveLoaderHandle efk_create_default_curve_loader(EfkFileInterfaceHandle file_interface) {
    return reinterpret_cast<EfkCurveLoaderHandle>(new Effekseer::CurveLoader(Retain(AsFileInterface(file_interface))));
}

EfkVectorFieldLoaderHandle efk_create_default_vector_field_loader(EfkFileInterfaceHandle file_interface) {
    return reinterpret_cast<EfkVectorFieldLoaderHandle>(new Effekseer::VectorFieldLoader(Retain(AsFileInterface(file_interface))));
}

/* Bridge lifecycle */
EfkFileInterfaceHandle efk_file_interface_create(const EfkFileInterfaceCallbacks* callbacks) {
    return callbacks ? reinterpret_cast<EfkFileInterfaceHandle>(new BridgeFileInterface(*callbacks)) : nullptr;
}
void efk_file_interface_release(EfkFileInterfaceHandle handle) {
    if (auto* b = static_cast<BridgeFileInterface*>(AsFileInterface(handle))) {
        b->Detach();
        b->Release();
    }
}

EfkEffectLoaderHandle efk_effect_loader_create(const EfkEffectLoaderCallbacks* callbacks) {
    return callbacks ? reinterpret_cast<EfkEffectLoaderHandle>(new BridgeEffectLoader(*callbacks)) : nullptr;
}
void efk_effect_loader_release(EfkEffectLoaderHandle handle) {
    if (auto* b = dynamic_cast<BridgeEffectLoader*>(AsEffectLoader(handle)))
        b->Detach();
    if (auto* p = AsEffectLoader(handle))
        p->Release();
}

EfkTextureLoaderHandle efk_texture_loader_create(const EfkTextureLoaderCallbacks* callbacks) {
    return callbacks ? reinterpret_cast<EfkTextureLoaderHandle>(new BridgeTextureLoader(*callbacks)) : nullptr;
}
void efk_texture_loader_release(EfkTextureLoaderHandle handle) {
    if (auto* b = dynamic_cast<BridgeTextureLoader*>(AsTextureLoader(handle)))
        b->Detach();
    if (auto* p = AsTextureLoader(handle))
        p->Release();
}

EfkModelLoaderHandle efk_model_loader_create(const EfkModelLoaderCallbacks* callbacks) {
    return callbacks ? reinterpret_cast<EfkModelLoaderHandle>(new BridgeModelLoader(*callbacks)) : nullptr;
}
void efk_model_loader_release(EfkModelLoaderHandle handle) {
    if (auto* b = dynamic_cast<BridgeModelLoader*>(AsModelLoader(handle)))
        b->Detach();
    if (auto* p = AsModelLoader(handle))
        p->Release();
}

EfkMaterialLoaderHandle efk_material_loader_create(const EfkMaterialLoaderCallbacks* callbacks) {
    return callbacks ? reinterpret_cast<EfkMaterialLoaderHandle>(new BridgeMaterialLoader(*callbacks)) : nullptr;
}
void efk_material_loader_release(EfkMaterialLoaderHandle handle) {
    if (auto* b = dynamic_cast<BridgeMaterialLoader*>(AsMaterialLoader(handle)))
        b->Detach();
    if (auto* p = AsMaterialLoader(handle))
        p->Release();
}

EfkCurveLoaderHandle efk_curve_loader_create(const EfkCurveLoaderCallbacks* callbacks) {
    return callbacks ? reinterpret_cast<EfkCurveLoaderHandle>(new BridgeCurveLoader(*callbacks)) : nullptr;
}
void efk_curve_loader_release(EfkCurveLoaderHandle handle) {
    if (auto* b = dynamic_cast<BridgeCurveLoader*>(AsCurveLoader(handle)))
        b->Detach();
    if (auto* p = AsCurveLoader(handle))
        p->Release();
}

EfkVectorFieldLoaderHandle efk_vector_field_loader_create(const EfkVectorFieldLoaderCallbacks* callbacks) {
    return callbacks ? reinterpret_cast<EfkVectorFieldLoaderHandle>(new BridgeVectorFieldLoader(*callbacks)) : nullptr;
}
void efk_vector_field_loader_release(EfkVectorFieldLoaderHandle handle) {
    if (auto* b = dynamic_cast<BridgeVectorFieldLoader*>(AsVectorFieldLoader(handle)))
        b->Detach();
    if (auto* p = AsVectorFieldLoader(handle))
        p->Release();
}

EfkSoundLoaderHandle efk_sound_loader_create(const EfkSoundLoaderCallbacks* callbacks) {
    return callbacks ? reinterpret_cast<EfkSoundLoaderHandle>(new BridgeSoundLoader(*callbacks)) : nullptr;
}
void efk_sound_loader_release(EfkSoundLoaderHandle handle) {
    if (auto* b = dynamic_cast<BridgeSoundLoader*>(AsSoundLoader(handle)))
        b->Detach();
    if (auto* p = AsSoundLoader(handle))
        p->Release();
}

EfkSoundPlayerHandle efk_sound_player_create(const EfkSoundPlayerCallbacks* callbacks) {
    return callbacks ? reinterpret_cast<EfkSoundPlayerHandle>(new BridgeSoundPlayer(*callbacks)) : nullptr;
}
void efk_sound_player_release(EfkSoundPlayerHandle handle) {
    if (auto* b = dynamic_cast<BridgeSoundPlayer*>(AsSoundPlayer(handle)))
        b->Detach();
    if (auto* p = AsSoundPlayer(handle))
        p->Release();
}

} // extern "C"
