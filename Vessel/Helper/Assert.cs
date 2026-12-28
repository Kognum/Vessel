using SDL3;
using Vessel.FMOD;

namespace Vessel.Helper;

public static class Assert
{
    public static void Condition(bool condition, string message = "")
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
    
    public static void SdlCondition(bool success)
    {
        if (!success) 
            throw new InvalidOperationException(SDL.GetError());
    }
    public static IntPtr SdlPointer(IntPtr handle) =>
        (handle != IntPtr.Zero) ? 
            handle : 
            throw new InvalidOperationException(SDL.GetError());
    
    public static void FmodCondition(RESULT result)
    {
        if (result != RESULT.OK)
            throw new InvalidOperationException(Error.String(result));
    }
        
}