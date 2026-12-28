using System.Reflection;
using SDL3;
using Vessel.Core;
using Vessel.Helper;
using Vessel.Servers;

namespace Vessel;

public static partial class Game
{
    public static int ViewportWidth = 1280;
    public static int ViewportHeight = 720;
    public static int WindowWidth = ViewportWidth;
    public static int WindowHeight = ViewportHeight;
    
    public static int TargetFps = 0;
    public static int TargetPhysicsFps = 60;

    public static World CurrentWorld
    {
        get;
        set
        {
            DeinitializeWorldScripts();
            if (_engineReady && field != value)
            {
                GraphicsServer.DisposeWorldResources();
                PhysicsServer.DisposeWorldResources();
            }
            field = value;
            if (_engineReady) CurrentWorld.RunSystems(CallbackType.Startup);
            InitializeWorldScripts();
        }
    } = new ();

    private static bool _engineReady = false;
    private static bool _shouldQuit = false;
    internal static IntPtr Window;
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
                    .FirstOrDefault(a => a.Key == "ApplicationId")
                    ?.Value ?? ""
                );

            Assert.SdlCondition(
                SDL.Init(SDL.InitFlags.Video)
                );

            Window = Assert.SdlPointer(
                SDL.CreateWindow(assembly.Name ?? "", WindowWidth, WindowHeight, SDL.WindowFlags.Resizable | SDL.WindowFlags.HighPixelDensity)
                );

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
                Window
            );
            
            _shouldQuit = true;
        }
#endif
        finally
        {
            Cleanup();
            
            if (Window != IntPtr.Zero) SDL.DestroyWindow(Window);
            SDL.Quit();
        }
    }

    public static void Quit() => _shouldQuit = true;
}