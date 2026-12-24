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
// SPONZA
// DESC.: Vessel sits between a game framework and a game engine, it borrows a declarative focused architecture from
// bevy and flutter while still having the quick scene tree focused workflow of unity and godot. This sample code
// showcases how to load a basic scene with a fly navigation camera. There's barely any classes in vessel, it's mostly
// static classes, structs and arrays, so everything is really cheap on the cpu and memory efficient thanks to SIMD.
// We aren't trying to be the fastest and most modern engine around, just fast enough with a classic architecture
// all while being built on top of modern libs like sdl3, box3d and fmod.

using System.Numerics;
using SDL3;
using Vessel;
using Vessel.Assets;
using Vessel.Components;
using Vessel.Helper;
using Vessel.Servers.Graphics;
var entryPointDir = AppContext.GetData("EntryPointFileDirectoryPath")! as string ?? "";

// Load Map
string sponza = Path.Combine(entryPointDir, "Resources", "sponza.glb");
var world = GltfReader.Load(sponza);

// Setup Environment
string skybox = Path.Combine(entryPointDir, "Resources", "skybox.exr");
world.Environment.BackgroundTexture = ExrReader.Load(skybox);
world.Environment.AmbientLightSource = AmbientLightSource.Sky;
world.Environment.Tonemapping = Tonemapping.AgX;
world.Environment.TonemappingExposure = .75f;

// Create Camera
world.AddEntity(
    called: "flycam",
    withComponents: [
        new TransformComponent
        {
            Position = new Vector3(0f, 2f, 0f),
            RotationDegrees = new Vector3(0f, -90f, 0f)
        },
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

                ref var transform = ref world.GetComponent<TransformComponent>(of: self);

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

Game.CurrentWorld = world;
Game.Run();
