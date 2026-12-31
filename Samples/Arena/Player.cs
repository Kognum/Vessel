using System.Numerics;
using SDL3;
using Vessel;
using Vessel.Components;
using Vessel.Core;
using Vessel.Servers;
using Vessel.Servers.Physics;

namespace Arena;

public static partial class Player
{
    public static bool isActive = false;

    public static bool Alive = true;
    
    public static float MouseSensitivity = 0.15f;
    public static float RunningSpeed = 15f;
    public static float JumpSpeed = 18f;
    public static float Wheight = 5f;

    public static float Radius = 0.35f;
    public static float Height = 3f;
    
    public static World Get()
    {
        var prefab = new World();

        prefab.AddEntity(
            called: "player",
            withComponents: [
                new TransformComponent(),
                new KinematicBodyComponent
                {
                    Shape = new CapsuleShape(Radius, Height, CapsuleOrigin.Bottom),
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
                        
                        InputServer.AddAction("jump", InputServer.Binding.WithKey(SDL.Keycode.Space));
                        InputServer.AddAction("evade", InputServer.Binding.WithKey(SDL.Keycode.LShift));
                        
                        InputServer.AddAction("primary_action", InputServer.Binding.WithMouseButton(1));
                        InputServer.AddAction("secondary_action", InputServer.Binding.WithMouseButton(3));
                    },
                    OnPhysicsUpdate = (world, self, dt) =>
                    {
                        if (InputServer.IsKeyJustPressed(SDL.Keycode.Escape))
                            Game.Quit();
                        
                        ref var physicsBody = ref world.GetComponent<KinematicBodyComponent>(of: self);
                        if (physicsBody.OnFloor)
                            physicsBody.Velocity.Y = 0f;
                        else
                            physicsBody.Velocity.Y += PhysicsServer.Gravity * Wheight * (float)dt;
                        
                        if (!InputServer.MouseCaptured || !isActive)
                            return;
                        
                        ref var headTransform = ref world.GetComponent<TransformComponent>(of: "head");
                        headTransform.RotationDegrees.Y -= InputServer.MouseDelta.X * MouseSensitivity;
                        headTransform.RotationDegrees.X = Math.Clamp(headTransform.RotationDegrees.X + InputServer.MouseDelta.Y * MouseSensitivity, -80f, 80f);
                        
                        var move = InputServer.GetVector("strafe_left", "strafe_right", "backward", "forward");
                        
                        var desiredDir = headTransform.HorizontalRight * move.X + headTransform.HorizontalForward * move.Y;
                        if (desiredDir.LengthSquared() > 1f) desiredDir = Vector3.Normalize(desiredDir);

                        physicsBody.Velocity.X = float.Lerp(physicsBody.Velocity.X, desiredDir.X * RunningSpeed, (float)dt*10f);
                        physicsBody.Velocity.Z = float.Lerp(physicsBody.Velocity.Z, desiredDir.Z * RunningSpeed, (float)dt*10f);

                        if (InputServer.IsActionJustPressed("jump") && physicsBody.OnFloor)
                            physicsBody.Velocity.Y = JumpSpeed;
                    }
                }
            ],
            withChildren: [
                prefab.AddEntity(
                    called: "head",
                    withComponents: [
                        new TransformComponent { Position = new Vector3(0f, Height, 0f) },
                        new CameraComponent(),
                        new ScriptComponent
                        {
                            OnUpdate = (world, self, dt) =>
                            {
                                ref var camera = ref world.GetComponent<CameraComponent>(of: self);
                                var cameraFov = isActive ? 70f : 60f;
                                camera.PerspectiveFov = float.Lerp(camera.PerspectiveFov, cameraFov, (float)dt * 10f);
                            }
                        }
                    ],
                    withChildren: [
                        prefab.AddEntity(
                            called: "flashlight",
                            withComponents:[
                                new LightComponent
                                {
                                    Type = LightType.Point,
                                    Range = 0f,
                                    Intensity = 0f
                                }, 
                                new ScriptComponent
                                {
                                    OnUpdate = (world, self, dt) =>
                                    {
                                        ref var light = ref world.GetComponent<LightComponent>(of: self);
                                        var range = isActive ? 100f : 50f;
                                        light.Range = float.Lerp(light.Range, range, (float)dt*10f);
                                        var intensity = isActive ? 40f : 25f;
                                        light.Intensity = float.Lerp(light.Intensity, intensity, (float)dt*10f);
                                    }
                                }
                            ]
                        ),
                        prefab.AddPrefab(
                            path: "model_arm.glb",
                            withComponents:[
                                new TransformComponent
                                {
                                    Position = new Vector3(0f, -1f, 0f),
                                    Scale = new Vector3(0.3f, 0.3f, 0.3f),
                                },
                                new ScriptComponent
                                {
                                    OnUpdate = (world, self, dt) =>
                                    {
                                        var isShooting = InputServer.IsActionPressed("primary_action") || InputServer.IsActionJustPressed("secondary_action");
                                        var position = isActive && isShooting ? 1f : 1.2f;
                                        ref var transform = ref world.GetComponent<TransformComponent>(of: self);
                                        transform.Position.Z = float.Lerp(transform.Position.Z, position, (float)dt*10f);
                                    }
                                }
                            ]
                        ),
                    ]
                ),
            ]
        );
        
        return prefab;
    }
}