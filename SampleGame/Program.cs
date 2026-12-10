using SDL3;
using Vessel;
using Vessel.Core;
using Vessel.Helper;

Input.AddAction("forward", Input.Binding.WithKey(SDL.Keycode.W));
Input.AddAction("backward", Input.Binding.WithKey(SDL.Keycode.S));
Input.AddAction("strafe_left", Input.Binding.WithKey(SDL.Keycode.A));
Input.AddAction("strafe_right", Input.Binding.WithKey(SDL.Keycode.D));
Input.AddAction("up", Input.Binding.WithKey(SDL.Keycode.Q));
Input.AddAction("down", Input.Binding.WithKey(SDL.Keycode.E));

var world = new World();



Game.CurrentWorld = world;
Game.Run();