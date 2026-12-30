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
// DESC.: HL1 Scientist dancing to tune, showcase of animations and audio

using SDL3;
using Vessel;
using Vessel.Assets;
using Vessel.Helper;
using Vessel.Servers;
using Vessel.Servers.Graphics;
using Environment = Vessel.Servers.Graphics.Environment;

// Presets
GltfReader.Presets.Environments.Add("default", new Environment
{
    BackgroundColor = Color.Black,
    AmbientLightSource = AmbientLightSource.Color,
});

var music = AssetManager.LoadRaw("audio_party.ogg");
GltfReader.Presets.AudioClips.Add("party", OggReader.Load(music));

// Map
GraphicsServer.TextureFiltering = SDL.GPUFilter.Nearest;
HotReloader.WatchFor("map_party.glb",
    (data) => Game.CurrentWorld = GltfReader.Load(data));

Game.Run();
