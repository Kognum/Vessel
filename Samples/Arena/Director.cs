using Vessel;
using Vessel.Assets;
using Vessel.Components;
using Vessel.Core;
using Vessel.Servers;

namespace Arena;

public enum GameState { StartingUp, Playing, Dead }

public static class Director
{
    public static int Score = 0;
    
    public static GameState State
    {
        get;
        set
        {
            field = value;
            switch (field)
            {
                case GameState.StartingUp:
                    Score = 0;
                    var map = AssetManager.LoadRaw("map.glb");
                    Game.CurrentWorld = GltfReader.Load(map, name: "arena");
                    break;
                case GameState.Playing:
                    Game.CurrentWorld.GetComponent<UiPageComponent>(of: "ui_start").Visible = false;
                    Game.CurrentWorld.GetComponent<UiPageComponent>(of: "ui_progress").Visible = true;
                    Player.isActive = true;
                    break;
                case GameState.Dead:
                    Game.CurrentWorld.GetComponent<UiPageComponent>(of: "ui_progress").Visible = true;
                    Game.CurrentWorld.GetComponent<UiPageComponent>(of: "ui_dead").Visible = false;
                    Player.isActive = false;
                    break;
            }
        }
    } = GameState.StartingUp;
    
    public static World Get()
    {
        var prefab = new World();

        prefab.AddEntity(
            called: "director",
            withComponents: [
                new ScriptComponent
                {
                    OnUpdate = (world, self, dt) =>
                    {
                        switch (State)
                        {
                            case GameState.StartingUp:
                                if (InputServer.IsActionJustPressed("primary_action"))
                                    State = GameState.Playing;
                                break;
                            case GameState.Playing:
                                if (!Player.Alive)
                                    State = GameState.Dead;
                                break;
                            case GameState.Dead:
                                if (InputServer.IsActionJustPressed("primary_action"))
                                    State = GameState.StartingUp;
                                break;
                        }
                    }
                }
            ],
            withChildren: [
                prefab.AddEntity(
                    called: "ui_start",
                    withComponents: [
                        new UiPageComponent 
                        {
                            Visible = true,
                            Style = AssetManager.LoadText("style.css"),
                            Document = """<p>- CLICK FIRE TO START -</p>""",
                        }
                    ]
                ),
                prefab.AddEntity(
                    called: "ui_progress",
                    withComponents: [
                        new UiPageComponent 
                        {
                            Visible = false,
                            Style = AssetManager.LoadText("style.css"),
                            Document = """ """,
                        }
                    ]
                ),
                prefab.AddEntity(
                    called: "ui_dead",
                    withComponents: [
                        new UiPageComponent 
                        {
                            Visible = false,
                            Style = AssetManager.LoadText("style.css"),
                            Document = """ """,
                        }
                    ]
                ),
            ]
        );
        
        return prefab;
    }
}