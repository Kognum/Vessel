using System.Numerics;
using System.Runtime.InteropServices;

namespace Vessel.RmlUi.Native;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RmlRenderInterfaceCallbacks
{
    public nint UserData;
    public delegate* unmanaged[Cdecl]<nint, Vertex*, nuint, int*, nuint, nuint> CompileGeometry;
    public delegate* unmanaged[Cdecl]<nint, nuint, Vector2, nuint, void> RenderGeometry;
    public delegate* unmanaged[Cdecl]<nint, nuint, void> ReleaseGeometry;
    public delegate* unmanaged[Cdecl]<nint, Vector2i*, byte*, nuint> LoadTexture;
    public delegate* unmanaged[Cdecl]<nint, byte*, nuint, Vector2i, nuint> GenerateTexture;
    public delegate* unmanaged[Cdecl]<nint, nuint, void> ReleaseTexture;
    public delegate* unmanaged[Cdecl]<nint, byte, void> EnableScissorRegion;
    public delegate* unmanaged[Cdecl]<nint, Rectanglei, void> SetScissorRegion;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RmlSystemInterfaceCallbacks
{
    public nint UserData;
    public delegate* unmanaged[Cdecl]<nint, double> GetElapsedTime;
    public delegate* unmanaged[Cdecl]<nint, byte*, delegate* unmanaged[Cdecl]<nint, byte*, nuint, void>, nint, int> TranslateString;
    public delegate* unmanaged[Cdecl]<nint, byte*, byte*, delegate* unmanaged[Cdecl]<nint, byte*, nuint, void>, nint, void> JoinPath;
    public delegate* unmanaged[Cdecl]<nint, int, byte*, byte> LogMessage;
    public delegate* unmanaged[Cdecl]<nint, byte*, void> SetMouseCursor;
    public delegate* unmanaged[Cdecl]<nint, byte*, void> SetClipboardText;
    public delegate* unmanaged[Cdecl]<nint, delegate* unmanaged[Cdecl]<nint, byte*, nuint, void>, nint, void> GetClipboardText;
    public delegate* unmanaged[Cdecl]<nint, Vector2, float, void> ActivateKeyboard;
    public delegate* unmanaged[Cdecl]<nint, void> DeactivateKeyboard;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RmlFileInterfaceCallbacks
{
    public nint UserData;
    public delegate* unmanaged[Cdecl]<nint, byte*, nuint> Open;
    public delegate* unmanaged[Cdecl]<nint, nuint, void> Close;
    public delegate* unmanaged[Cdecl]<nint, void*, nuint, nuint, nuint> Read;
    public delegate* unmanaged[Cdecl]<nint, nuint, long, int, byte> Seek;
    public delegate* unmanaged[Cdecl]<nint, nuint, nuint> Tell;
    public delegate* unmanaged[Cdecl]<nint, nuint, nuint> Length;
    public delegate* unmanaged[Cdecl]<nint, byte*, delegate* unmanaged[Cdecl]<nint, byte*, nuint, void>, nint, byte> LoadFile;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RmlEventListenerCallbacks
{
    public nint UserData;
    public delegate* unmanaged[Cdecl]<nint, nint, void> ProcessEvent;
    public delegate* unmanaged[Cdecl]<nint, nint, void> OnAttach;
    public delegate* unmanaged[Cdecl]<nint, nint, void> OnDetach;
}
