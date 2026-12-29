using System.Numerics;
using System.Runtime.InteropServices;

namespace Vessel.RmlUi;

[StructLayout(LayoutKind.Sequential)]
public struct Vector2i : IEquatable<Vector2i>
{
    public int X;
    public int Y;

    public Vector2i(int x, int y)
    {
        X = x;
        Y = y;
    }

    public readonly bool Equals(Vector2i other) => X == other.X && Y == other.Y;
    public override readonly bool Equals(object? obj) => obj is Vector2i other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(X, Y);
    public override readonly string ToString() => $"({X}, {Y})";

    public static bool operator ==(Vector2i left, Vector2i right) => left.Equals(right);
    public static bool operator !=(Vector2i left, Vector2i right) => !left.Equals(right);
}

[StructLayout(LayoutKind.Sequential)]
public struct Rectanglei : IEquatable<Rectanglei>
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;

    public Rectanglei(int left, int top, int right, int bottom)
    {
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }

    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;

    public readonly bool Equals(Rectanglei other) =>
        Left == other.Left && Top == other.Top && Right == other.Right && Bottom == other.Bottom;

    public override readonly bool Equals(object? obj) => obj is Rectanglei other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(Left, Top, Right, Bottom);
    public override readonly string ToString() => $"({Left}, {Top}, {Right}, {Bottom})";

    public static bool operator ==(Rectanglei left, Rectanglei right) => left.Equals(right);
    public static bool operator !=(Rectanglei left, Rectanglei right) => !left.Equals(right);
}

[StructLayout(LayoutKind.Sequential)]
public struct Colourb : IEquatable<Colourb>
{
    public byte R;
    public byte G;
    public byte B;
    public byte A;

    public Colourb(byte r, byte g, byte b, byte a = 255)
    {
        R = r;
        G = g;
        B = b;
        A = a;
    }

    public readonly bool Equals(Colourb other) => R == other.R && G == other.G && B == other.B && A == other.A;
    public override readonly bool Equals(object? obj) => obj is Colourb other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(R, G, B, A);
    public override readonly string ToString() => $"RGBA({R}, {G}, {B}, {A})";

    public static bool operator ==(Colourb left, Colourb right) => left.Equals(right);
    public static bool operator !=(Colourb left, Colourb right) => !left.Equals(right);
}

[StructLayout(LayoutKind.Sequential)]
public struct Vertex : IEquatable<Vertex>
{
    public Vector2 Position;
    public Colourb Colour;
    public Vector2 TexCoord;

    public Vertex(Vector2 position, Colourb colour, Vector2 texCoord)
    {
        Position = position;
        Colour = colour;
        TexCoord = texCoord;
    }

    public readonly bool Equals(Vertex other) =>
        Position.Equals(other.Position) && Colour.Equals(other.Colour) && TexCoord.Equals(other.TexCoord);

    public override readonly bool Equals(object? obj) => obj is Vertex other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(Position, Colour, TexCoord);

    public static bool operator ==(Vertex left, Vertex right) => left.Equals(right);
    public static bool operator !=(Vertex left, Vertex right) => !left.Equals(right);
}

[StructLayout(LayoutKind.Sequential)]
public struct ScrollIntoViewOptions
{
    public ScrollAlignment Vertical;
    public ScrollAlignment Horizontal;
    public ScrollBehavior Behavior;
    public ScrollParentage Parentage;

    public ScrollIntoViewOptions(
        ScrollAlignment vertical = ScrollAlignment.Start,
        ScrollAlignment horizontal = ScrollAlignment.Nearest,
        ScrollBehavior behavior = ScrollBehavior.Instant,
        ScrollParentage parentage = ScrollParentage.All)
    {
        Vertical = vertical;
        Horizontal = horizontal;
        Behavior = behavior;
        Parentage = parentage;
    }
}

public enum LogType
{
    Always = 0,
    Error = 1,
    Assert = 2,
    Warning = 3,
    Info = 4,
    Debug = 5,
    Max = 6,
}

public enum BoxArea
{
    Margin,
    Border,
    Padding,
    Content,
    Auto,
}

public enum ModalFlag
{
    None,
    Modal,
    Keep,
}

public enum FocusFlag
{
    None,
    Document,
    Keep,
    Auto,
}

public enum ScrollFlag
{
    None,
    Auto,
}

public enum ScrollBehavior
{
    Auto,
    Smooth,
    Instant,
}

public enum ScrollAlignment
{
    Start,
    Center,
    End,
    Nearest,
    Adaptive,
}

public enum ScrollParentage
{
    All,
    Closest,
}

public enum EventPhase
{
    None = 0,
    Capture = 1,
    Target = 2,
    Bubble = 4,
}

public enum EventId : ushort
{
    Invalid,

    // Core events
    Mousedown,
    Mousescroll,
    Mouseover,
    Mouseout,
    Focus,
    Blur,
    Keydown,
    Keyup,
    Textinput,
    Mouseup,
    Click,
    Dblclick,
    Load,
    Unload,
    Show,
    Hide,
    Mousemove,
    Dragmove,
    Drag,
    Dragstart,
    Dragover,
    Dragdrop,
    Dragout,
    Dragend,
    Handledrag,
    Resize,
    Scroll,
    Animationend,
    Transitionend,

    // Form control events
    Change,
    Submit,
    Tabchange,

    NumDefinedIds,
    FirstCustomId = NumDefinedIds,
    MaxNumIds = 0xffff,
}

public enum FontStyle : byte
{
    Normal,
    Italic,
}

public enum FontWeight : ushort
{
    Auto = 0,
    Normal = 400,
    Bold = 700,
}

public enum FileSeekOrigin
{
    Set = 0,
    Current = 1,
    End = 2,
}

public enum KeyIdentifier : byte
{
    Unknown = 0,
    Space = 1,

    D0 = 2,
    D1 = 3,
    D2 = 4,
    D3 = 5,
    D4 = 6,
    D5 = 7,
    D6 = 8,
    D7 = 9,
    D8 = 10,
    D9 = 11,

    A = 12,
    B = 13,
    C = 14,
    D = 15,
    E = 16,
    F = 17,
    G = 18,
    H = 19,
    I = 20,
    J = 21,
    K = 22,
    L = 23,
    M = 24,
    N = 25,
    O = 26,
    P = 27,
    Q = 28,
    R = 29,
    S = 30,
    T = 31,
    U = 32,
    V = 33,
    W = 34,
    X = 35,
    Y = 36,
    Z = 37,

    Oem1 = 38,
    OemPlus = 39,
    OemComma = 40,
    OemMinus = 41,
    OemPeriod = 42,
    Oem2 = 43,
    Oem3 = 44,

    Oem4 = 45,
    Oem5 = 46,
    Oem6 = 47,
    Oem7 = 48,
    Oem8 = 49,

    Oem102 = 50,

    Numpad0 = 51,
    Numpad1 = 52,
    Numpad2 = 53,
    Numpad3 = 54,
    Numpad4 = 55,
    Numpad5 = 56,
    Numpad6 = 57,
    Numpad7 = 58,
    Numpad8 = 59,
    Numpad9 = 60,
    NumpadEnter = 61,
    Multiply = 62,
    Add = 63,
    Separator = 64,
    Subtract = 65,
    Decimal = 66,
    Divide = 67,

    OemNecEqual = 68,

    Back = 69,
    Tab = 70,

    Clear = 71,
    Return = 72,

    Pause = 73,
    Capital = 74,

    Kana = 75,
    Hangul = 76,
    Junja = 77,
    Final = 78,
    Hanja = 79,
    Kanji = 80,

    Escape = 81,

    Convert = 82,
    NonConvert = 83,
    Accept = 84,
    ModeChange = 85,

    Prior = 86,
    Next = 87,
    End = 88,
    Home = 89,
    Left = 90,
    Up = 91,
    Right = 92,
    Down = 93,
    Select = 94,
    Print = 95,
    Execute = 96,
    Snapshot = 97,
    Insert = 98,
    Delete = 99,
    Help = 100,

    LWin = 101,
    RWin = 102,
    Apps = 103,

    Power = 104,
    Sleep = 105,
    Wake = 106,

    F1 = 107,
    F2 = 108,
    F3 = 109,
    F4 = 110,
    F5 = 111,
    F6 = 112,
    F7 = 113,
    F8 = 114,
    F9 = 115,
    F10 = 116,
    F11 = 117,
    F12 = 118,
    F13 = 119,
    F14 = 120,
    F15 = 121,
    F16 = 122,
    F17 = 123,
    F18 = 124,
    F19 = 125,
    F20 = 126,
    F21 = 127,
    F22 = 128,
    F23 = 129,
    F24 = 130,

    NumLock = 131,
    Scroll = 132,

    OemFjJisho = 133,
    OemFjMasshou = 134,
    OemFjTouroku = 135,
    OemFjLoya = 136,
    OemFjRoya = 137,

    LShift = 138,
    RShift = 139,
    LControl = 140,
    RControl = 141,
    LMenu = 142,
    RMenu = 143,

    BrowserBack = 144,
    BrowserForward = 145,
    BrowserRefresh = 146,
    BrowserStop = 147,
    BrowserSearch = 148,
    BrowserFavorites = 149,
    BrowserHome = 150,

    VolumeMute = 151,
    VolumeDown = 152,
    VolumeUp = 153,
    MediaNextTrack = 154,
    MediaPrevTrack = 155,
    MediaStop = 156,
    MediaPlayPause = 157,
    LaunchMail = 158,
    LaunchMediaSelect = 159,
    LaunchApp1 = 160,
    LaunchApp2 = 161,

    OemAx = 162,
    IcoHelp = 163,
    Ico00 = 164,

    ProcessKey = 165,
    IcoClear = 166,

    Attn = 167,
    CrSel = 168,
    ExSel = 169,
    ErEof = 170,
    Play = 171,
    Zoom = 172,
    Pa1 = 173,
    OemClear = 174,

    LMeta = 175,
    RMeta = 176,

    FirstCustomKey,
    LastCustomKey = 250,
}

[Flags]
public enum KeyModifier : byte
{
    None = 0,
    Ctrl = 1 << 0,
    Shift = 1 << 1,
    Alt = 1 << 2,
    Meta = 1 << 3,
    CapsLock = 1 << 4,
    NumLock = 1 << 5,
    ScrollLock = 1 << 6,
}
