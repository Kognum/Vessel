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
// Party
// DESC.: Showcase of animations and audio inside vessel

using SDL3;
using Vessel;
using Vessel.Assets;
using Vessel.Components;
using Vessel.Core;
using Vessel.Helper;
using Vessel.Servers;
using Vessel.Servers.Graphics;
using Environment = Vessel.Servers.Graphics.Environment;
var entryPointDir = AppContext.GetData("EntryPointFileDirectoryPath")! as string ?? "";

// Setup Environment
GltfReader.Presets.Environments.Add("default", new Environment
{
    BackgroundColor = Color.Black,
    AmbientLightSource = AmbientLightSource.Color,
});

string music = Path.Combine(entryPointDir, "Resources", "audio_party.ogg");
GltfReader.Presets.AudioClips.Add("party", OggReader.Load(music));

// Load Map
GraphicsServer.TextureFiltering = SDL.GPUFilter.Nearest;
string map = Path.Combine(entryPointDir, "Resources", "map_party.glb");
HotReloader.WatchFor(map, onReload: 
    (path) => Game.CurrentWorld = GltfReader.Load(path));

// Setup
Game.CurrentWorld.AddSystem(at: CallbackType.Startup, (world) => {
    world.GetComponent<AnimationPlayerComponent>("Empty/AnimationPlayer").Play("EmptyAction");
    world.GetComponent<AnimationPlayerComponent>("Point/AnimationPlayer").Play("PointAction");
    world.GetComponent<AnimationPlayerComponent>("Point.001/AnimationPlayer").Play("Point.001Action");
    world.GetComponent<AnimationPlayerComponent>("Skinned Mesh 18/root/AnimationPlayer").Play("Dance_Simple");
});

Game.Run();
