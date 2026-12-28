#!/usr/bin/env dotnet
#:project ../Vessel/Vessel.csproj

// @@@  @@@ @@@@@@@@  @@@@@@   @@@@@@  @@@@@@@@ @@@     
// @@@  @@@ @@@@@@@@ @@@@@@@  @@@@@@@  @@@@@@@@ @@@     
// @@!  @@@ @@!      !@@      !@@      @@!      @@!     
// !@!  @!@ !@!      !@!      !@!      !@!      !@!     
// @!@  !@! @!!!:!   !!@@!!   !!@@!!   @!!!:!   @!!     
// !@!  !!! !!!!!:    !!@!!!   !!@!!!  !!!!!:   !!!     
// :!:  !!: !!:           !:!      !:! !!:      !!:     
//  ::!!:!  :!:          !:!      !:!  :!:       :!:    
//   ::::    :: :::: :::: ::  :::: ::   :: ::::  :: ::::
//    :     : :: ::  :: : :   :: : :   : :: ::  : :: : : (SAMPLE)
//
// SPONZA (WITH PRESETS)
// DESC.: Same scene as b4, but now it properly supports hot reloading by making the engine keep track of
// presets that gets replaced on import. Everything is still declarative, no need for classes, easy on GC
// and on your cpu.

using System.Numerics;
using SDL3;
using Vessel;
using Vessel.Assets;
using Vessel.Components;
using Vessel.Helper;
using Vessel.Servers;
using Vessel.Servers.Graphics;
using Environment = Vessel.Servers.Graphics.Environment;
var entryPointDir = AppContext.GetData("EntryPointFileDirectoryPath")! as string ?? "";

const float mouseSensitivity = 0.15f;
const float moveSpeed = 5f;
const float sprintMultiplier = 3f;

// Setup Environment
string skybox = Path.Combine(entryPointDir, "Resources", "skybox_day.exr");
GltfReader.Presets.Environments.Add("default", new Environment
{
    BackgroundTexture = ExrReader.Load(skybox),
    AmbientLightSource = AmbientLightSource.Sky,
});

// Setup Camera
GltfReader.Presets.Prefabs.Add("flycam", [
    new TransformComponent(),
    new CameraComponent(),
    new ScriptComponent
    {
        OnSceneEnter = (world, self) =>
        {
            InputServer.MouseCaptured = true;
            
            InputServer.AddAction("forward", InputServer.Binding.WithKey(SDL.Keycode.W));
            InputServer.AddAction("backward", InputServer.Binding.WithKey(SDL.Keycode.S));
            InputServer.AddAction("strafe_left", InputServer.Binding.WithKey(SDL.Keycode.A));
            InputServer.AddAction("strafe_right", InputServer.Binding.WithKey(SDL.Keycode.D));
            InputServer.AddAction("up", InputServer.Binding.WithKey(SDL.Keycode.E));
            InputServer.AddAction("down", InputServer.Binding.WithKey(SDL.Keycode.Q));
            InputServer.AddAction("sprint", InputServer.Binding.WithKey(SDL.Keycode.LShift));
        },
        OnUpdate = (world, self, dt) =>
        {
            if (InputServer.IsKeyJustPressed(SDL.Keycode.Escape))
                Game.Quit();

            if (!InputServer.MouseCaptured)
                return;
            
            ref var transform = ref world.GetComponent<TransformComponent>(of: self);

            transform.RotationDegrees.Y -= InputServer.MouseDelta.X * mouseSensitivity;
            transform.RotationDegrees.X = Math.Clamp(transform.RotationDegrees.X + InputServer.MouseDelta.Y * mouseSensitivity, -80f, 80f);

            Vector2 move = InputServer.GetVector("strafe_left", "strafe_right", "backward", "forward");
            float vertical = InputServer.GetAxis("down", "up");
            
            float speed = moveSpeed 
                * (InputServer.IsActionPressed("sprint") 
                    ? sprintMultiplier 
                    : 1f);

            transform.Position += (
                transform.Right * move.X + 
                transform.Forward * move.Y + 
                Vector3.UnitY * vertical
                ) 
                * speed * (float)dt;
        }
    }
]);

// Load Map
string map = Path.Combine(entryPointDir, "Resources", "map_sponza_with_presets.glb");
HotReloader.WatchFor(map, onReload: 
    (path) => Game.CurrentWorld = GltfReader.Load(path));

Game.Run();
