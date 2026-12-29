using System.Numerics;
using Vessel.Effekseer.Native;

namespace Vessel.Effekseer;

public sealed class Texture : IDisposable
{
    private nint _handle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _handle;
        }
    }

    internal Texture(nint handle)
    {
        _handle = handle;
    }

    public static Texture? Create(nuint userHandle, int width, int height, BackendTextureFormatType format = BackendTextureFormatType.R8G8B8A8_UNORM)
    {
        nint h = NativeMethods.efk_texture_create(userHandle, width, height, (int)format);
        return h == 0 ? null : new Texture(h);
    }

    public nuint UserHandle => NativeMethods.efk_texture_get_user_handle(Handle);
    public int Width => NativeMethods.efk_texture_get_width(Handle);
    public int Height => NativeMethods.efk_texture_get_height(Handle);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_handle != 0)
        {
            NativeMethods.efk_texture_release(_handle);
            _handle = 0;
        }
        GC.SuppressFinalize(this);
    }

    ~Texture() => Dispose();
}

public sealed class Model : IDisposable
{
    private nint _handle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _handle;
        }
    }

    internal Model(nint handle)
    {
        _handle = handle;
    }

    public static unsafe Model? Create(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
            return null;
        fixed (byte* p = data)
        {
            nint h = NativeMethods.efk_model_create_from_memory(p, data.Length);
            return h == 0 ? null : new Model(h);
        }
    }

    public static unsafe Model? Create(ReadOnlySpan<ModelVertex> vertices, ReadOnlySpan<ModelFace> faces)
    {
        if (vertices.IsEmpty || faces.IsEmpty)
            return null;
        fixed (ModelVertex* v = vertices)
        fixed (ModelFace* f = faces)
        {
            nint h = NativeMethods.efk_model_create_from_vertices(v, vertices.Length, f, faces.Length);
            return h == 0 ? null : new Model(h);
        }
    }

    public int FrameCount => NativeMethods.efk_model_get_frame_count(Handle);
    public int GetVertexCount(int frameIndex = 0) => NativeMethods.efk_model_get_vertex_count(Handle, frameIndex);
    public int GetFaceCount(int frameIndex = 0) => NativeMethods.efk_model_get_face_count(Handle, frameIndex);
    public bool IsValid => NativeMethods.efk_model_get_is_valid(Handle);

    public bool StoreBufferToGpu(Renderer renderer, bool flipVertexColor = false)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        return NativeMethods.efk_model_store_buffer_to_gpu(Handle, renderer.Handle, flipVertexColor);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_handle != 0)
        {
            NativeMethods.efk_model_release(_handle);
            _handle = 0;
        }
        GC.SuppressFinalize(this);
    }

    ~Model() => Dispose();
}

public sealed class Material : IDisposable
{
    private nint _handle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _handle;
        }
    }

    internal Material(nint handle)
    {
        _handle = handle;
    }

    public static unsafe Material? Create(in MaterialCreateInfo info)
    {
        var native = new EfkMaterialCreateInfo
        {
            UserHandle = info.UserHandle,
            ShadingModel = (int)info.ShadingModel,
            IsSimpleVertex = info.IsSimpleVertex ? (byte)1 : (byte)0,
            IsRefractionRequired = info.IsRefractionRequired ? (byte)1 : (byte)0,
            CustomData1 = info.CustomData1,
            CustomData2 = info.CustomData2,
            TextureCount = info.TextureCount,
            UniformCount = info.UniformCount,
        };
        if (info.TextureWrapTypes is not null)
        {
            int count = Math.Min(info.TextureWrapTypes.Length, 6);
            for (int i = 0; i < count; i++)
                native.TextureWrapTypes[i] = (int)info.TextureWrapTypes[i];
        }
        nint h = NativeMethods.efk_material_create(&native);
        return h == 0 ? null : new Material(h);
    }

    public nuint UserHandle => NativeMethods.efk_material_get_user_handle(Handle);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_handle != 0)
        {
            NativeMethods.efk_material_release(_handle);
            _handle = 0;
        }
        GC.SuppressFinalize(this);
    }

    ~Material() => Dispose();
}

public sealed class MaterialFile : IDisposable
{
    private nint _handle;
    private bool _disposed;

    private nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _handle;
        }
    }

    public MaterialFile()
    {
        _handle = NativeMethods.efk_material_file_create();
    }

    public unsafe bool Load(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
            return false;
        fixed (byte* p = data)
        {
            return NativeMethods.efk_material_file_load(Handle, p, data.Length);
        }
    }

    public ulong Guid => NativeMethods.efk_material_file_get_guid(Handle);
    public ShadingModelType ShadingModel => (ShadingModelType)NativeMethods.efk_material_file_get_shading_model(Handle);
    public bool IsSimpleVertex => NativeMethods.efk_material_file_get_is_simple_vertex(Handle);
    public bool HasRefraction => NativeMethods.efk_material_file_get_has_refraction(Handle);
    public string GenericCode => NativeMethods.ReadBorrowedUtf8OrEmpty(NativeMethods.efk_material_file_get_generic_code(Handle));

    public int TextureCount => NativeMethods.efk_material_file_get_texture_count(Handle);
    public string GetTextureName(int index) => NativeMethods.ReadBorrowedUtf8OrEmpty(NativeMethods.efk_material_file_get_texture_name(Handle, index));
    public TextureWrapType GetTextureWrap(int index) => (TextureWrapType)NativeMethods.efk_material_file_get_texture_wrap(Handle, index);
    public TextureColorType GetTextureColorType(int index) => (TextureColorType)NativeMethods.efk_material_file_get_texture_color_type(Handle, index);
    public int GetTextureIndex(int index) => NativeMethods.efk_material_file_get_texture_index(Handle, index);

    public int UniformCount => NativeMethods.efk_material_file_get_uniform_count(Handle);
    public string GetUniformName(int index) => NativeMethods.ReadBorrowedUtf8OrEmpty(NativeMethods.efk_material_file_get_uniform_name(Handle, index));
    public int GetUniformIndex(int index) => NativeMethods.efk_material_file_get_uniform_index(Handle, index);

    public int CustomData1Count => NativeMethods.efk_material_file_get_custom_data1_count(Handle);
    public int CustomData2Count => NativeMethods.efk_material_file_get_custom_data2_count(Handle);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_handle != 0)
        {
            NativeMethods.efk_material_file_destroy(_handle);
            _handle = 0;
        }
        GC.SuppressFinalize(this);
    }

    ~MaterialFile() => Dispose();
}

public sealed class Curve : IDisposable
{
    private nint _handle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _handle;
        }
    }

    internal Curve(nint handle)
    {
        _handle = handle;
    }

    public static unsafe Curve? Create(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
            return null;
        fixed (byte* p = data)
        {
            nint h = NativeMethods.efk_curve_create_from_memory(p, data.Length);
            return h == 0 ? null : new Curve(h);
        }
    }

    public bool IsValid => NativeMethods.efk_curve_get_is_valid(Handle);
    public float Length => NativeMethods.efk_curve_get_length(Handle);
    public Vector3 CalculatePoint(float t, float magnification = 1f) => NativeMethods.efk_curve_calculate_point(Handle, t, magnification);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_handle != 0)
        {
            NativeMethods.efk_curve_release(_handle);
            _handle = 0;
        }
        GC.SuppressFinalize(this);
    }

    ~Curve() => Dispose();
}

public sealed class VectorField : IDisposable
{
    private nint _handle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _handle;
        }
    }

    internal VectorField(nint handle)
    {
        _handle = handle;
    }

    public static VectorField? Create(int sizeX, int sizeY, int sizeZ, int stride = 3)
    {
        nint h = NativeMethods.efk_vector_field_create(sizeX, sizeY, sizeZ, stride);
        return h == 0 ? null : new VectorField(h);
    }

    public unsafe (int X, int Y, int Z) Size
    {
        get
        {
            int x = 0, y = 0, z = 0;
            NativeMethods.efk_vector_field_get_size(Handle, &x, &y, &z);
            return (x, y, z);
        }
    }

    public Vector3 GetData(Vector3 position, VectorFieldSamplingMode samplingMode = VectorFieldSamplingMode.Clamp) =>
        NativeMethods.efk_vector_field_get_data(Handle, position, (int)samplingMode);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_handle != 0)
        {
            NativeMethods.efk_vector_field_release(_handle);
            _handle = 0;
        }
        GC.SuppressFinalize(this);
    }

    ~VectorField() => Dispose();
}

public sealed class SoundData : IDisposable
{
    private nint _handle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _handle;
        }
    }

    internal SoundData(nint handle)
    {
        _handle = handle;
    }

    public static SoundData? Create(nuint userHandle)
    {
        nint h = NativeMethods.efk_sound_data_create(userHandle);
        return h == 0 ? null : new SoundData(h);
    }

    public nuint UserHandle => NativeMethods.efk_sound_data_get_user_handle(Handle);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_handle != 0)
        {
            NativeMethods.efk_sound_data_release(_handle);
            _handle = 0;
        }
        GC.SuppressFinalize(this);
    }

    ~SoundData() => Dispose();
}
