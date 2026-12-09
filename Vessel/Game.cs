using System.Reflection;
using System.Runtime.Intrinsics.X86;
using SDL3;
using Vessel.Core;
using Vessel.Helper;

namespace Vessel;

public static partial class Game
{
    public static int ViewportWidth = 1280;
    public static int ViewportHeight = 720;
    public static int WindowWidth = ViewportWidth;
    public static int WindowHeight = ViewportHeight;
    
    public static int TargetFps = 0;
    public static int TargetPhysicsFps = 60;

    private static readonly Lock _worldLock = new();

    public static World CurrentWorld
    {
        get;
        set
        {
            using (_worldLock.EnterScope())
            {
                DeinitializeWorldScripts();
                field = value;
                InitializeWorldScripts();
            }
        }
    } = new ();

    private static volatile bool _engineReady = false;
    private static volatile bool _shouldQuit = false;
    private static IntPtr _window;
    public static void Run()
    {
        try
        {
            AssemblyName assembly = Assembly.GetEntryAssembly()!.GetName();
            Log.Info($"{assembly.Name} v{assembly.Version?.Major}.{assembly.Version?.Minor}.{assembly.Version?.Build} @ {DateTime.Now}", true);
            SDL.SetAppMetadata(
                assembly.Name ?? "", 
                $"{assembly.Version?.Major ?? 0}.{assembly.Version?.Minor ?? 0}.{assembly.Version?.Build ?? 0}", 
                Assembly
                    .GetEntryAssembly()!
                    .GetCustomAttributes<AssemblyMetadataAttribute>()
                    .First(a => a.Key == "ApplicationId")
                    .Value ?? ""
                );

            if (!SDL.Init(SDL.InitFlags.Video))
                throw new InvalidOperationException($"Couldn't initialize SDL: {SDL.GetError()}");

            _window = SDL.CreateWindow(assembly.Name ?? "", WindowWidth, WindowHeight,
                SDL.WindowFlags.Resizable | SDL.WindowFlags.HighPixelDensity);
            if (_window == IntPtr.Zero)
                throw new InvalidOperationException($"Couldn't create window: {SDL.GetError()}");

            Initialize();

            while (!_shouldQuit)
            {
                Step();
                
                while (SDL.PollEvent(out var e))
                    Event(e);

                if (_shouldQuit) break;
                Update();
            }
        }
#if (!DEBUG) // debugging code using a txt file is a pain in the ass. keep this release only.
        catch (Exception e)
        {
            Log.Error(e.Message);
            
            string fileName = $"CrashDump.{DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss")}.txt";
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);

            File.WriteAllText(path, Log.GetHistory());

            SDL.ShowSimpleMessageBox(
                SDL.MessageBoxFlags.Error,
                "ERROR: An Exception Occurred",
                $"{e.Message}\n\nCheck \"{path}\" for more details.",
                _window
            );
            
            _shouldQuit = true;
        }
#endif
        finally
        {
            Cleanup();
            
            if (_window != IntPtr.Zero) SDL.DestroyWindow(_window);
            SDL.Quit();
        }
    }

    public static void Quit() => _shouldQuit = true;
}