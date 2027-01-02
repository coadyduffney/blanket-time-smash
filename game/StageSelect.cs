using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>Where to fight, which is chosen last. It lies over the screen where the fighters were chosen.</summary>
internal sealed partial class StageSelect : Control
{
    private const int Columns = 4;

    private static readonly Vector2 PictureSize = new(166, 93);
    private static readonly Vector2 Step = new(186, 126);
    private static readonly Vector2 Corner = new(48, 128);
    private static readonly Rect2 Large = new(816, 190, 416, 234);

    private readonly Hand _hand;
    private readonly StagePreview _preview = new() { Position = Large.Position, Size = Large.Size };

    /// <summary>Null for a random one.</summary>
    private StageId? _shown;

    /// <param name="stage">The one to point at first.</param>
    /// <param name="mouse">Where the mouse is, if the player uses it.</param>
    public StageSelect(StageId stage, Vector2? mouse)
    {
        _shown = stage;
        _hand = new Hand(mouse ?? CornerOf(StagePictures.Stages.IndexOf(stage)) + PictureSize * new Vector2(0.5f, 0.6f));
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    /// <summary>The hand is over this stage.</summary>
    public event Action<StageId>? Pointed;

    public event Action<StageId>? Chosen;

    /// <summary>The player wants to go back to the fighters.</summary>
    public event Action? Closed;

    public override void _Ready()
    {
        var stages = StagePictures.Stages;
        for (var i = 0; i < stages.Count; i++)
            AddTile(i, stages[i]);
        AddTile(stages.Count, null);
        AddChild(_preview);

        var back = InkButton.ForDark("Back");
        back.Position = new Vector2(1114, 650);
        back.Pressed += () => Closed?.Invoke();
        AddChild(back);
        AddChild(new HandHints(hasToken: false, Look.Cream) { Position = new Vector2(48, 670) });

        _hand.AddTarget(back);
        _hand.CanStart = true;
        _hand.StartPressed += Choose;
        _hand.Left += () => Closed?.Invoke();
        AddChild(_hand);
        Show(_shown);
    }

    private static Vector2 CornerOf(int place) => Corner + new Vector2(place % Columns, place / Columns) * Step;

    private void AddTile(int place, StageId? stage)
    {
        var tile = new HandSpot { Position = CornerOf(place), Size = PictureSize + new Vector2(0, 22) };
        tile.Draw += () =>
        {
            var picture = new Rect2(Vector2.Zero, PictureSize);
            var isShown = stage == _shown;
            tile.DrawRect(new Rect2(Vector2.Zero, tile.Size).Grow(isShown ? 6 : 3), isShown ? Look.Paper : Look.Soot);
            if (stage is null)
            {
                tile.DrawRect(picture, new Color("2c3135"));
                tile.DrawString(Look.Shout, new Vector2(0, 65), "?", HorizontalAlignment.Center, PictureSize.X, 54, Look.Cream);
            }

            tile.DrawString(
                Look.PlainBold, new Vector2(0, tile.Size.Y - 6), NameOf(stage), HorizontalAlignment.Center, PictureSize.X, 12,
                isShown ? Look.Soot : Look.Paper);
        };
        if (stage is { } known)
        {
            var picture = new StagePreview { Size = PictureSize };
            picture.Show(known);
            tile.AddChild(picture);
        }

        tile.Pointed += () => Show(stage);
        AddChild(tile);
        _hand.AddTarget(tile, Choose);
    }

    private static string NameOf(StageId? stage) => stage is { } known ? StagePictures.NameOf(known) : "Random";

    private void Show(StageId? stage)
    {
        _preview.Visible = stage is not null;
        if (stage is { } known)
            _preview.Show(known);
        if (stage == _shown)
            return;

        _shown = stage;
        Sounds.Play("menu_move");
        foreach (var child in GetChildren().OfType<HandSpot>())
            child.QueueRedraw();
        QueueRedraw();
        if (stage is { } pointed)
            Pointed?.Invoke(pointed);
    }

    private void Choose()
    {
        Sounds.Play("menu_choose");
        Chosen?.Invoke(_shown ?? StagePictures.Stages[Random.Shared.Next(StagePictures.Stages.Count)]);
    }

    public override void _Draw()
    {
        Backdrop.DrawGround(this);
        Backdrop.DrawDarkCorner(this, [new(0, 100), new(1280, 52), new(1280, 0), new(0, 0)]);
        Backdrop.DrawDarkCorner(this, [new(0, 642), new(1280, 616), new(1280, 720), new(0, 720)]);
        DrawSetTransform(new Vector2(48, 66), Mathf.DegToRad(-2));
        DrawString(Look.Shout, Vector2.Zero, "Choose a stage", fontSize: 42, modulate: Look.Paper);
        DrawSetTransform(Vector2.Zero);

        DrawRect(Large.Grow(4), Look.Soot);
        if (_shown is null)
            DrawString(Look.Shout, Large.Position + new Vector2(0, 166), "?", HorizontalAlignment.Center, Large.Size.X, 130, Look.Cream);

        const float room = 400;
        var name = NameOf(_shown);
        var fontSize = 36;
        while (fontSize > 20 && Look.Shout.GetStringSize(name, fontSize: fontSize).X > room)
            fontSize--;
        DrawSetTransform(new Vector2(Large.GetCenter().X, 492), Mathf.DegToRad(-3));
        DrawTextureRect(Look.Load<Texture2D>("ink-stroke.png"), new Rect2(-250, -66, 500, 128), tile: false);
        DrawString(Look.Shout, new Vector2(-room / 2, 13), name, HorizontalAlignment.Center, room, fontSize);
        DrawSetTransform(Vector2.Zero);
    }
}
