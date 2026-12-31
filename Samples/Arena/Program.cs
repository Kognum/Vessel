using Arena;
using SDL3;
using Vessel;
using Vessel.Assets;
using Vessel.Helper;
using Vessel.Servers;
using Vessel.Servers.Graphics;
using Environment = Vessel.Servers.Graphics.Environment;

GraphicsServer.GiEnabled = false;
GraphicsServer.TextureFiltering = SDL.GPUFilter.Nearest;
GltfReader.Presets.Environments.Add("default", new Environment
{
    BackgroundColor = Color.Black,
    AmbientLightSource = AmbientLightSource.Background
});

GltfReader.Presets.Prefabs.Add("music", []); // TODO
GltfReader.Presets.Prefabs.Add("director", Director.Get());
GltfReader.Presets.Prefabs.Add("player", Player.Get());

var map = AssetManager.LoadRaw("map.glb");
Game.CurrentWorld = GltfReader.Load(map, name: "arena");

Game.Run();