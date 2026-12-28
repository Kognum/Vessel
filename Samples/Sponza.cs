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
using Vessel.Servers;
using Vessel.Servers.Graphics;
var entryPointDir = AppContext.GetData("EntryPointFileDirectoryPath")! as string ?? "";

const float mouseSensitivity = 0.15f;
const float moveSpeed = 5f;
const float sprintMultiplier = 3f;

// Load Map
string map = Path.Combine(entryPointDir, "Resources", "map_sponza.glb");
var world = GltfReader.Load(map);

// Setup Environment
string skybox = Path.Combine(entryPointDir, "Resources", "skybox_day.exr");
world.Environment.BackgroundTexture = ExrReader.Load(skybox);
world.Environment.AmbientLightSource = AmbientLightSource.Sky;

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

Game.CurrentWorld = world;
Game.Run();
