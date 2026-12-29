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
// First Person
// DESC.: FPS Controller in de_dust2 map, showcase of physics and ui

using System.Numerics;
using SDL3;
using Vessel;
using Vessel.Assets;
using Vessel.Components;
using Vessel.Core;
using Vessel.Servers;
using Vessel.Servers.Graphics;
using Vessel.Servers.Physics;
using Environment = Vessel.Servers.Graphics.Environment;

const float mouseSensitivity = 0.15f;
const float walkSpeed = 8f;
const float sprintMultiplier = 1.6f;
const float crouchMultiplier = 0.5f;
const float jumpSpeed = 7f;

const float standingRadius = 0.35f;
const float standingHeight = 2.2f;
const float crouchHeight = 1.6f;

// Setup Environment
var skybox = AssetManager.LoadRaw("skybox_day.hdr");
var environment = new Environment
{
    BackgroundTexture = HdrReader.Load(skybox),
    AmbientLightSource = AmbientLightSource.Sky,
};
GltfReader.Presets.Environments.Add("default", environment);

// Setup Character Controller
var prefab = new World();
prefab.AddEntity(
    called: "firstperson",
    withComponents: [
        new TransformComponent(),
        new KinematicBodyComponent
        {
            Shape = new CapsuleShape(standingRadius, standingHeight, CapsuleOrigin.Bottom),
        },
        new ScriptComponent
        {
            OnSceneEnter = (world, self) =>
            {
                InputServer.MouseCaptured = true;

                InputServer.AddAction("forward", InputServer.Binding.WithKey(SDL.Keycode.W));
                InputServer.AddAction("backward", InputServer.Binding.WithKey(SDL.Keycode.S));
                InputServer.AddAction("strafe_left", InputServer.Binding.WithKey(SDL.Keycode.A));
                InputServer.AddAction("strafe_right", InputServer.Binding.WithKey(SDL.Keycode.D));
                InputServer.AddAction("sprint", InputServer.Binding.WithKey(SDL.Keycode.LShift));
                InputServer.AddAction("jump", InputServer.Binding.WithKey(SDL.Keycode.Space));
                InputServer.AddAction("crouch", InputServer.Binding.WithKey(SDL.Keycode.LCtrl));
            },
            OnPhysicsUpdate = (world, self, dt) =>
            {
                if (InputServer.IsKeyJustPressed(SDL.Keycode.Escape))
                    Game.Quit();
                
                if (!InputServer.MouseCaptured)
                    return;
                
                ref var headTransform = ref world.GetComponent<TransformComponent>(of: "head");
                ref var physicsBody = ref world.GetComponent<KinematicBodyComponent>(of: self);

                headTransform.RotationDegrees.Y -= InputServer.MouseDelta.X * mouseSensitivity;
                headTransform.RotationDegrees.X = Math.Clamp(headTransform.RotationDegrees.X + InputServer.MouseDelta.Y * mouseSensitivity, -80f, 80f);
                
                var isCrouching = InputServer.IsActionPressed("crouch") && physicsBody.OnFloor;
                float targetHeight = isCrouching ? crouchHeight : standingHeight;
                physicsBody.Shape.Height = targetHeight;
                headTransform.Position.Y = float.Lerp(headTransform.Position.Y, targetHeight, (float)dt*10f);

                var move = InputServer.GetVector("strafe_left", "strafe_right", "backward", "forward");
                var isSprinting = InputServer.IsActionPressed("sprint") && move != Vector2.Zero;
                float speed = isCrouching
                    ? walkSpeed * crouchMultiplier
                    : isSprinting
                        ? walkSpeed * sprintMultiplier
                        : walkSpeed;
                
                ref var camera = ref world.GetComponent<CameraComponent>(of: "head");
                var cameraFov = isSprinting ? 70f : 60f;
                camera.PerspectiveFov = float.Lerp(camera.PerspectiveFov, cameraFov, (float)dt * 10f);

                var desiredDir = headTransform.HorizontalRight * move.X + headTransform.HorizontalForward * move.Y;
                if (desiredDir.LengthSquared() > 1f) desiredDir = Vector3.Normalize(desiredDir);

                physicsBody.Velocity.X = float.Lerp(physicsBody.Velocity.X, desiredDir.X * speed, (float)dt*10f);
                physicsBody.Velocity.Z = float.Lerp(physicsBody.Velocity.Z, desiredDir.Z * speed, (float)dt*10f);

                if (physicsBody.OnFloor)
                    physicsBody.Velocity.Y = InputServer.IsActionJustPressed("jump") ? jumpSpeed : 0f;
                else
                    physicsBody.Velocity.Y += PhysicsServer.Gravity * (float)dt;
            }
        }
    ], 
    withChildren: [
        prefab.AddEntity(
            called: "head",
            withComponents: [
                new TransformComponent { Position = new Vector3(0f, standingHeight, 0f) },
                new CameraComponent(),
                ]
            ),
        prefab.AddEntity(
            called: "ui",
            withComponents: [
                new UiPageComponent
                {
                    Document = """
                         <img id="crosshair" src="texture_crosshair.png" />
                         """,
                    Style = """
                         body {
                             width: 100%;
                             height: 100%;
                             margin: 0;
                             display: flex;
                             align-items: center;
                             justify-content: center;
                             pointer-events: none;
                         }
                         #crosshair {
                             width: 16dp;
                             height: 16dp;
                         }
                         """
                }
            ]
        ),
    ]
);
GltfReader.Presets.Prefabs.Add("firstperson", prefab);

// Load Map
GraphicsServer.TextureFiltering = SDL.GPUFilter.Nearest;
HotReloader.WatchFor("map_de_dust2.glb", onReload:
    (data) => Game.CurrentWorld = GltfReader.Load(data));

Game.Run();
