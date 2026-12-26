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
// DESC.: FPS Controller in de_dust2 map, showcase of physics

using System.Numerics;
using System.Runtime.InteropServices.Swift;
using SDL3;
using Vessel;
using Vessel.Assets;
using Vessel.Components;
using Vessel.Helper;
using Vessel.Servers;
using Vessel.Servers.Graphics;
using Vessel.Servers.Physics;
using Environment = Vessel.Servers.Graphics.Environment;
var entryPointDir = AppContext.GetData("EntryPointFileDirectoryPath")! as string ?? "";

// Settings
const float mouseSensitivity = 0.15f;
const float walkSpeed = 5f;
const float sprintMultiplier = 1.6f;
const float crouchSpeedMultiplier = 0.5f;
const float jumpSpeed = 5.5f;

const float standingRadius = 0.35f;
const float standingHeight = 1.8f;
const float crouchHeight = 1.0f;

// Setup Environment
string skybox = Path.Combine(entryPointDir, "Resources", "skybox.exr");
GltfReader.Presets.Environments.Add("default", new Environment
{
    BackgroundTexture = ExrReader.Load(skybox),
    AmbientLightSource = AmbientLightSource.Sky,
});

// Setup First Person Player
bool isCrouching = false;
ulong headEntity = 0;
GltfReader.Presets.Prefabs.Add("firstperson", [
    new TransformComponent(),
    new KinematicBodyComponent
    {
        Shape = new CapsuleShape(standingRadius, standingHeight),
    },
    new ScriptComponent
    {
        OnSceneEnter = (self) =>
        {
            Input.MouseCaptured = true;

            Input.AddAction("forward", Input.Binding.WithKey(SDL.Keycode.W));
            Input.AddAction("backward", Input.Binding.WithKey(SDL.Keycode.S));
            Input.AddAction("strafe_left", Input.Binding.WithKey(SDL.Keycode.A));
            Input.AddAction("strafe_right", Input.Binding.WithKey(SDL.Keycode.D));
            Input.AddAction("sprint", Input.Binding.WithKey(SDL.Keycode.LShift));
            Input.AddAction("jump", Input.Binding.WithKey(SDL.Keycode.Space));
            Input.AddAction("crouch", Input.Binding.WithKey(SDL.Keycode.LCtrl));

            headEntity = Game.CurrentWorld.AddEntity(
                called: "head",
                asChildOf: self,
                withComponents: [
                    new TransformComponent { Position = new Vector3(0f, 5f, 0f) },
                    new CameraComponent(),
                    ]);
        },
        OnUpdate = (self, dt) =>
        {
            if (Input.IsKeyJustPressed(SDL.Keycode.Escape))
                Game.Quit();
                            
            if (!Input.MouseCaptured)
                return;
                            
            ref var headTransform = ref Game.CurrentWorld.GetComponent<TransformComponent>(of: headEntity);
            headTransform.RotationDegrees.Y -= Input.MouseDelta.X * mouseSensitivity;
            headTransform.RotationDegrees.X = Math.Clamp(headTransform.RotationDegrees.X + Input.MouseDelta.Y * mouseSensitivity, -80f, 80f);
        },
        OnPhysicsUpdate = (self, dt) =>
        {
            ref var headTransform = ref Game.CurrentWorld.GetComponent<TransformComponent>(of: headEntity);
            ref var physicsBody = ref Game.CurrentWorld.GetComponent<KinematicBodyComponent>(of: self);

            bool wantsCrouch = Input.IsActionPressed("crouch");
            if (wantsCrouch != isCrouching)
            {
                isCrouching = wantsCrouch;
                float targetHeight = isCrouching ? crouchHeight : standingHeight;
                physicsBody.Shape = new CapsuleShape(standingRadius, targetHeight);
            }

            var move = Input.GetVector("strafe_left", "strafe_right", "backward", "forward");
            float speed = walkSpeed;
            if (isCrouching)
                speed *= crouchSpeedMultiplier;
            if (Input.IsActionPressed("sprint"))
                speed *= sprintMultiplier;

            var yaw = Quaternion.CreateFromYawPitchRoll(headTransform.RotationRadians.Y, 0f, 0f);
            var forward = Vector3.Transform(Vector3.UnitZ, yaw);
            var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
            var wishDir = right * move.X + forward * move.Y;
            if (wishDir.LengthSquared() > 1f)
                wishDir = Vector3.Normalize(wishDir);

            physicsBody.Velocity.X = wishDir.X * speed;
            physicsBody.Velocity.Z = wishDir.Z * speed;

            if (physicsBody.OnFloor)
                physicsBody.Velocity.Y = Input.IsActionJustPressed("jump") ? jumpSpeed : 0f;
            else
                physicsBody.Velocity.Y += PhysicsServer.Gravity * (float)dt;
        }
    }
]);

// Load Map
GraphicsServer.TextureFiltering = SDL.GPUFilter.Nearest;
string sponza = Path.Combine(entryPointDir, "Resources", "dust.glb");
var world = GltfReader.Load(sponza);

Game.CurrentWorld = world; 
Game.Run();
