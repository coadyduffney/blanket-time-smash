using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>The two pictures of a stage. tools/render_stages.py makes them from the drawings in art/stages.</summary>
internal sealed class StagePictures
{
    /// <summary>The size of a background in its own pixels at the normal zoom, and the height of the floor in it.</summary>
    private static readonly Vector2 BackgroundSize = new(1920, 1100);
    private const float BackgroundFloor = 640;

    /// <summary>How far the picture of the stage itself reaches past the ends of the floor and below it, in units.</summary>
    private const float SideRoom = 60;
    private const float BottomRoom = 150;

    /// <summary>How much the background follows the camera. At 1 it would be as close as the stage.</summary>
    private const float Follow = 0.35f;
    private const float NormalZoom = 0.95f;

    private static readonly Vector2 Screen = new(1280, 720);

    /// <summary>Where the floor of a background is when nothing draws it to a side.</summary>
    private static readonly Vector2 Rest = new(640, 390);

    /// <summary>In the order of the select screen. The ids are the folders in game/stages.</summary>
    private static readonly (StageId Stage, string Id, string Name)[] All =
    [
        (StageId.Fort, "fort", "Blanket Fort"),
        (StageId.DriveThru, "drive-thru", "The Drive-Thru"),
        (StageId.Bog, "bog", "The Bog"),
        (StageId.Sauce, "sauce", "Sunday Sauce"),
        (StageId.ThreeAm, "three-am", "3 AM"),
        (StageId.Garage, "garage", "The Garage"),
        (StageId.PowShed, "pow-shed", "The Pow Shed"),
        (StageId.Arena, "arena", "The Arena"),
        (StageId.Colosseum, "colosseum", "The Broken Colosseum"),
        (StageId.RingOfLaw, "ring-of-law", "Ring of Law"),
        (StageId.LumbyCastle, "lumby-castle", "Lumby Castle"),
        (StageId.Wildy, "wildy", "The Wildy"),
        (StageId.PartyRoom, "party-room", "The Party Room"),
    ];

    private readonly Stage _stage;
    private readonly Texture2D _background;
    private readonly Texture2D _front;

    public StagePictures(StageId stage)
    {
        var folder = $"res://stages/{All[IndexOf(stage)].Id}/";
        _stage = Stage.Get(stage);
        _background = GD.Load<Texture2D>(folder + "background.png");
        _front = GD.Load<Texture2D>(folder + "stage.png");
    }

    /// <summary>Every stage, in the order of the select screen.</summary>
    public static List<StageId> Stages { get; } = [.. All.Select(entry => entry.Stage)];

    public static string NameOf(StageId stage) => All[IndexOf(stage)].Name;

    /// <summary>Draws the whole screen, as the camera sees it. Call it before anything else.</summary>
    public void Draw(CanvasItem canvas, ArenaCamera camera)
    {
        // The background moves less than the stage, which makes it look far away. It always covers the screen.
        var scale = Math.Max(
            1 + (camera.Zoom / NormalZoom - 1) * Follow,
            Math.Max(Screen.X / BackgroundSize.X, Screen.Y / BackgroundSize.Y));
        var size = BackgroundSize * scale;
        var floor = Rest + (camera.ToScreen(Vector2.Zero) - Rest) * Follow;
        var corner = floor - new Vector2(BackgroundSize.X / 2, BackgroundFloor) * scale;
        canvas.DrawTextureRect(_background, new Rect2(corner.Clamp(Screen - size, Vector2.Zero), size), tile: false);
        DrawFront(canvas, camera.ToScreen(Vector2.Zero), camera.Zoom);
    }

    /// <summary>Draws a small picture of the stage. The place should be as wide for its height as the screen.</summary>
    public void DrawSmall(CanvasItem canvas, Rect2 place)
    {
        var scale = place.Size.X / Screen.X;
        var floor = new Vector2(Screen.X / 2, 500);
        var texture = _background.GetSize() / BackgroundSize;
        canvas.DrawTextureRectRegion(
            _background, place,
            new Rect2((new Vector2(BackgroundSize.X / 2, BackgroundFloor) - floor) * texture, Screen * texture));
        DrawFront(canvas, place.Position + floor * scale, NormalZoom * scale);
    }

    /// <param name="floor">Where the middle of the floor is.</param>
    /// <param name="zoom">Pixels per unit.</param>
    private void DrawFront(CanvasItem canvas, Vector2 floor, float zoom)
    {
        var width = 2 * (_stage.FloorHalfWidth + SideRoom) * zoom;
        var size = new Vector2(width, width * _front.GetHeight() / _front.GetWidth());
        canvas.DrawTextureRect(
            _front, new Rect2(floor + new Vector2(-width / 2, BottomRoom * zoom - size.Y), size), tile: false);
    }

    private static int IndexOf(StageId stage) => Array.FindIndex(All, entry => entry.Stage == stage);
}
