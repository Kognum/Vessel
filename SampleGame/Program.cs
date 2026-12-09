using SDL3;
using Vessel;
using Vessel.Core;
using Vessel.Helper;

Input.AddAction("forward", Input.InputBinding.FromKey(SDL.Keycode.W));
Input.AddAction("backward", Input.InputBinding.FromKey(SDL.Keycode.S));
Input.AddAction("strafe_left", Input.InputBinding.FromKey(SDL.Keycode.A));
Input.AddAction("strafe_right", Input.InputBinding.FromKey(SDL.Keycode.D));
Input.AddAction("up", Input.InputBinding.FromKey(SDL.Keycode.Q));
Input.AddAction("down", Input.InputBinding.FromKey(SDL.Keycode.E));

var world = new World();



Game.CurrentWorld = world;
Game.Run();