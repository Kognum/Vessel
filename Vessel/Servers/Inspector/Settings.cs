using System.Numerics;
using ImGuiNET;
using SDL3;
using Vessel.Assets;
using Vessel.Helper;
using Vessel.Servers.Graphics;

namespace Vessel.Servers;

public static unsafe partial class InspectorServer
{
    private static bool _showSettings = false;
    
    private static readonly string[] AmbientSourceNames = Enum.GetNames<AmbientLightSource>();
    private static readonly string[] TonemappingNames = Enum.GetNames<Tonemapping>();

    private static void DrawSettings(ImGuiIOPtr io)
    {
        if (!_showSettings) return;

        ImGui.SetNextWindowPos(new Vector2(1008f, 30f), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSize(new Vector2(260f, 200f), ImGuiCond.FirstUseEver);
        
        if (ImGui.Begin("Settings", ref _showSettings))
        {
            ImGui.Text("WARNING: Everything here is runtime-only !!");
            ImGui.Separator();
            
            DrawEngineSettings();
            DrawGraphicsSettings();
            DrawWorldSettings();
            DrawEnvironmentSettings();
        }
        ImGui.End();
    }

    private static void DrawEngineSettings()
    {
        if (!ImGui.CollapsingHeader("Engine", ImGuiTreeNodeFlags.None))
            return;

        if (ImGui.DragInt("Target FPS", ref Game.TargetFps, 1f, 0, 1000))
            Game.TargetFps = Math.Max(0, Game.TargetFps);

        if (ImGui.DragInt("Physics FPS", ref Game.TargetPhysicsFps, 1f, 1, 240))
            Game.TargetPhysicsFps = Math.Max(1, Game.TargetPhysicsFps);
    }

    private static void DrawGraphicsSettings()
    {
        if (!ImGui.CollapsingHeader("Graphics", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        ImGui.SliderFloat("Render Scale", ref GraphicsServer.RenderScale, 0.1f, 2f, "%.2f");
        ImGui.SliderFloat("FSR Sharpness", ref GraphicsServer.FsrSharpness, 0.25f, 1f, "%.2f");
        ImGui.DragFloat("SMAA Threshold", ref GraphicsServer.SmaaThreshold, 0.005f, 0.001f, 1f);

        ImGui.Separator();
        
        ImGui.SliderFloat("Gamma", ref GraphicsServer.Gamma, 0f, 2f, "%.2f");

        ImGui.Separator();

        ImGui.Checkbox("GI Enabled", ref GraphicsServer.GiEnabled);
        if (GraphicsServer.GiEnabled)
        {
            ImGui.SliderFloat("GI Intensity", ref GraphicsServer.GiIntensity, 0f, 4f, "%.2f");
            ImGui.SliderInt("GI Surfel Samples", ref GraphicsServer.GiSamplesPerSurfel, 1, 32);
            if (ImGui.Button("Reset Surfels")) GraphicsServer.ResetGi();
        }

        ImGui.Separator();

        ImGui.Checkbox("Contact Shadows", ref GraphicsServer.ContactShadowsEnabled);
        if (GraphicsServer.ContactShadowsEnabled)
        {
            ImGui.SliderFloat("Contact Distance", ref GraphicsServer.ContactShadowDistance, 0.05f, 2f, "%.2f");
            ImGui.SliderFloat("Contact Thickness", ref GraphicsServer.ContactShadowThickness, 0.005f, 0.5f, "%.3f");
        }
    }

    private static void DrawWorldSettings()
    {
        if (!ImGui.CollapsingHeader("World", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        var world = Game.CurrentWorld;
        ImGui.Checkbox("Paused", ref world.IsPaused);

        if (ImGui.DragFloat("Time Scale", ref world.TimeScale, 0.01f, 0f, 10f))
            world.TimeScale = Math.Max(0f, world.TimeScale);

        ImGui.TextDisabled($"Ticks: {world.TickCount} | Time: {world.ElapsedTime:F1}s");
        ImGui.TextDisabled($"Entities: {world.AliveEntities.Count} | Pools: {world.GetPoolCount}");
    }

    private static void DrawEnvironmentSettings()
    {
        if (!ImGui.CollapsingHeader("Environment", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        ref var env = ref Game.CurrentWorld.Environment;
        
        ImGui.TextDisabled($"Background Texture: {env.BackgroundTexture?.Name ?? "(None)"}");
        if (ImGui.Button("Open Background Texture"))
        {
            var callback = new SDL.DialogFileCallback((IntPtr userdata, IntPtr filelistPtr, int filter) =>
            {
                Assert.SdlCondition(filelistPtr != IntPtr.Zero);
            
                var list = SDL.PointerToStringArray(filelistPtr) ?? [];
                if (list.Length == 0) return; 

                var file = list[0];
                var data = File.ReadAllBytes(file);
                Game.CurrentWorld.Environment.BackgroundTexture = HdrReader.Load(data, file);
            });
        
            var fileFilters = new SDL.DialogFileFilter[] { new("EXR File", "exr") };
            SDL.ShowOpenFileDialog(callback, IntPtr.Zero, Game.Window, fileFilters, fileFilters.Length, null, false);
        }
        
        ImGui.ColorEdit3("Background Color", ref env.BackgroundColor);

        int ambientSource = (int)env.AmbientLightSource;
        if (ImGui.Combo("Ambient Source", ref ambientSource, AmbientSourceNames, AmbientSourceNames.Length))
            env.AmbientLightSource = (AmbientLightSource)ambientSource;

        ImGui.ColorEdit3("Ambient Color", ref env.AmbientLightColor);

        int tonemapping = (int)env.Tonemapping;
        if (ImGui.Combo("Tonemapping", ref tonemapping, TonemappingNames, TonemappingNames.Length))
            env.Tonemapping = (Tonemapping)tonemapping;

        if (ImGui.DragFloat("Exposure", ref env.TonemappingExposure, 0.05f, 0f, 10f))
            env.TonemappingExposure = Math.Max(0f, env.TonemappingExposure);
        
        ImGui.TextDisabled($"Color Grading LUT: {env.ColorGradingLut?.Name ?? "(None)"}");
        if (ImGui.Button("Open Color LUT Texture"))
        {
            var callback = new SDL.DialogFileCallback((IntPtr userdata, IntPtr filelistPtr, int filter) =>
            {
                Assert.SdlCondition(filelistPtr != IntPtr.Zero);
            
                var list = SDL.PointerToStringArray(filelistPtr) ?? [];
                if (list.Length == 0) return; 

                var file = list[0];
                var data = File.ReadAllBytes(file);
                Game.CurrentWorld.Environment.ColorGradingLut = PngReader.Load(data, file);
            });
        
            var fileFilters = new SDL.DialogFileFilter[] { new("PNG File", "png") };
            SDL.ShowOpenFileDialog(callback, IntPtr.Zero, Game.Window, fileFilters, fileFilters.Length, null, false);
        }
    }
}
