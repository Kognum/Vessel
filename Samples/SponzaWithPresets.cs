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
            Input.MouseCaptured = true;
            
            Input.AddAction("forward", Input.Binding.WithKey(SDL.Keycode.W));
            Input.AddAction("backward", Input.Binding.WithKey(SDL.Keycode.S));
            Input.AddAction("strafe_left", Input.Binding.WithKey(SDL.Keycode.A));
            Input.AddAction("strafe_right", Input.Binding.WithKey(SDL.Keycode.D));
            Input.AddAction("up", Input.Binding.WithKey(SDL.Keycode.E));
            Input.AddAction("down", Input.Binding.WithKey(SDL.Keycode.Q));
            Input.AddAction("sprint", Input.Binding.WithKey(SDL.Keycode.LShift));
        },
        OnUpdate = (world, self, dt) =>
        {
            if (Input.IsKeyJustPressed(SDL.Keycode.Escape))
                Game.Quit();

            if (!Input.MouseCaptured)
                return;
            
            ref var transform = ref world.GetComponent<TransformComponent>(of: self);

            transform.RotationDegrees.Y -= Input.MouseDelta.X * mouseSensitivity;
            transform.RotationDegrees.X = Math.Clamp(transform.RotationDegrees.X + Input.MouseDelta.Y * mouseSensitivity, -80f, 80f);

            Vector2 move = Input.GetVector("strafe_left", "strafe_right", "backward", "forward");
            float vertical = Input.GetAxis("down", "up");
            
            float speed = moveSpeed 
                * (Input.IsActionPressed("sprint") 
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
HotReloader.WatchFor(map, 
    onReload: (path) => Game.CurrentWorld = GltfReader.Load(path)
    );

Game.Run();
