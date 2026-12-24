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

// Setup Environment
string skybox = Path.Combine(entryPointDir, "Resources", "skybox.exr");
GltfReader.Presets.Environments.Add("default", new Environment
{
    BackgroundTexture = ExrReader.Load(skybox),
    AmbientLightSource = AmbientLightSource.Sky,
    Tonemapping = Tonemapping.AgX,
    TonemappingExposure = .75f,
});

// Setup Camera
GltfReader.Presets.Prefabs.Add("flycam", [
    new TransformComponent(),
    new CameraComponent(),
    new ScriptComponent
    {
        OnSceneEnter = (self) =>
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
        OnUpdate = (self, dt) =>
        {
            if (Input.IsKeyJustPressed(SDL.Keycode.Escape))
                Game.Quit();

            ref var transform = ref Game.CurrentWorld.GetComponent<TransformComponent>(of: self);

            const float mouseSensitivity = 0.15f;
            if (Input.MouseCaptured)
            {
                transform.RotationDegrees.Y -= Input.MouseDelta.X * mouseSensitivity;
                transform.RotationDegrees.X = Math.Clamp(transform.RotationDegrees.X + Input.MouseDelta.Y * mouseSensitivity, -80f, 80f);
            }

            var move = Input.GetVector("strafe_left", "strafe_right", "backward", "forward");
            float vertical = Input.GetAxis("down", "up");
            
            const float moveSpeed = 5f;
            const float sprintMultiplier = 3f;
            float speed = moveSpeed 
                * (Input.IsActionPressed("sprint") 
                    ? sprintMultiplier 
                    : 1f);

            var _rotation = Quaternion.CreateFromYawPitchRoll(transform.RotationRadians.Y, transform.RotationRadians.X, 0f);
            var _forward = Vector3.Transform(Vector3.UnitZ, _rotation);
            var _right = Vector3.Normalize(Vector3.Cross(_forward, Vector3.UnitY));
            transform.Position += (
                _right * move.X + 
                _forward * move.Y + 
                Vector3.UnitY * vertical
                ) * speed * (float)dt;
        }
    }
]);

// Load Map
string sponza = Path.Combine(entryPointDir, "Resources", "sponza_with_presets.glb");
var world = GltfReader.Load(sponza);

Game.CurrentWorld = world; 
Game.Run();
