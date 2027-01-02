using Godot;

namespace Bts.Game;

/// <summary>Where a player chooses their fighter, their colour, how many bots to fight, and where.</summary>
internal sealed partial class SelectScreen : Control
{
    private const int TileColumns = 4;
    private const int TileRows = 2;
    private const float TileSize = 122;
    private const float TileGap = 16;
    private const float RowLeft = 582;
    private const float ValueLeft = 810;
    private const float ColorTop = 384;
    private const float BotsTop = 440;
    private const float StageTop = 496;
    private const float CardWidth = 98;
    private const float CardTop = 606;
    private const float CardFace = 66;

    private static readonly Vector2 TilesCorner = new(620, 104);

    private readonly List<FighterTile> _tiles = [];
    private readonly List<Button> _swatches = [];
    private readonly Label _botLabel = CreateValue(88);
    private readonly Label _stageLabel = CreateValue(186);
    private readonly StagePreview _stagePreview = new();

    /// <summary>Fighters need their own layer, because only they have the shader that colours them.</summary>
    private readonly Node2D _pictures = new();
    private readonly Node2D _texts = new();
    private FighterChoice _choice;

    public SelectScreen(FighterChoice choice)
    {
        _choice = choice;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public event Action<FighterChoice>? Chosen;

    /// <summary>The player wants to go back to the menu. The choice so far is worth keeping.</summary>
    public event Action<FighterChoice>? Left;

    public override void _Ready()
    {
        var color = InkButton.ForMenu("Colour", 36);
        var bots = InkButton.ForMenu("Bots", 36);
        var stage = InkButton.ForMenu("Stage", 36);
        var fight = InkButton.ForDark("Fight!", 44);
        var back = InkButton.ForDark("Back");
        color.Position = new Vector2(RowLeft, ColorTop);
        bots.Position = new Vector2(RowLeft, BotsTop);
        stage.Position = new Vector2(RowLeft, StageTop);
        fight.Position = new Vector2(880, 622);
        back.Position = new Vector2(1114, 630);

        color.ChangesWith(change => ChangeColor((_choice.Color + change + Seating.Colors) % Seating.Colors));
        bots.ChangesWith(ChangeBots);
        stage.ChangesWith(ChangeStage);
        fight.Pressed += () => Chosen?.Invoke(_choice);
        back.Pressed += () => Left?.Invoke(_choice);

        for (var i = 0; i < TileColumns * TileRows; i++)
        {
            var character = i < Roster.All.Length ? Roster.All[i] : null;
            var tile = new FighterTile(character)
            {
                Position = TilesCorner + new Vector2(i % TileColumns, i / TileColumns) * (TileSize + TileGap),
                Size = new Vector2(TileSize, TileSize),
            };
            AddChild(tile);
            if (character is null)
                continue;

            tile.Pressed += () =>
            {
                Choose(_choice with { Character = character });
                color.FocusNeighborTop = color.GetPathTo(tile);
                fight.GrabFocus();
            };
            _tiles.Add(tile);
        }

        foreach (var item in new[] { color, bots, stage, fight, back })
            AddChild(item);
        for (var i = 0; i < Seating.Colors; i++)
            AddChild(CreateSwatch(i));
        AddChild(CreateRow(BotsTop + 11, ChangeBots, _botLabel));
        AddChild(CreateRow(StageTop + 2, ChangeStage, _stagePreview, _stageLabel));

        _pictures.Material = FighterSprites.Material;
        _pictures.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _pictures.Draw += DrawPictures;
        _texts.Draw += DrawTexts;
        AddChild(_pictures);
        AddChild(_texts);

        for (var i = 0; i < _tiles.Count; i++)
        {
            // Below the first row is the second, even where that has no tile right underneath.
            var isLastRow = i / TileColumns == (_tiles.Count - 1) / TileColumns;
            Control below = isLastRow ? color : _tiles[Math.Min(i + TileColumns, _tiles.Count - 1)];
            _tiles[i].FocusNeighborBottom = _tiles[i].GetPathTo(below);
            if (i >= TileColumns)
                _tiles[i].FocusNeighborTop = _tiles[i].GetPathTo(_tiles[i - TileColumns]);
            if (i > 0)
            {
                _tiles[i].FocusNeighborLeft = _tiles[i].GetPathTo(_tiles[i - 1]);
                _tiles[i - 1].FocusNeighborRight = _tiles[i - 1].GetPathTo(_tiles[i]);
            }
        }

        Connect(color, bots);
        Connect(bots, stage);
        Connect(stage, fight);
        back.FocusNeighborTop = back.GetPathTo(stage);
        foreach (var (from, to) in new[] { (fight, back), (back, fight) })
            from.FocusNeighborLeft = from.FocusNeighborRight = from.GetPathTo(to);

        var chosen = _tiles.Find(tile => tile.Character == _choice.Character) ?? _tiles[0];
        color.FocusNeighborTop = color.GetPathTo(chosen);
        Choose(_choice);
        chosen.SelectQuietly();
    }

    private static void Connect(Control upper, Control lower)
    {
        upper.FocusNeighborBottom = upper.GetPathTo(lower);
        lower.FocusNeighborTop = lower.GetPathTo(upper);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel"))
            return;

        GetViewport().SetInputAsHandled();
        Sounds.Play("menu_choose");
        Left?.Invoke(_choice);
    }

    private void ChangeColor(int color)
    {
        if (color == _choice.Color)
            return;

        Sounds.Play("menu_move");
        Choose(_choice with { Color = color });
    }

    private void ChangeBots(int change)
    {
        var count = Mathf.Clamp(_choice.BotCount + change, 0, OfflineTest.MaxBots);
        if (count == _choice.BotCount)
            return;

        Sounds.Play("menu_move");
        Choose(_choice with { BotCount = count });
    }

    private void ChangeStage(int change)
    {
        Sounds.Play("menu_move");
        Choose(_choice with { Stage = StagePictures.After(_choice.Stage, change) });
    }

    private void Choose(FighterChoice choice)
    {
        _choice = choice;
        _botLabel.Text = choice.BotCount switch { 0 => "No bots", 1 => "1 bot", _ => $"{choice.BotCount} bots" };
        _stageLabel.Text = StagePictures.NameOf(choice.Stage);
        _stagePreview.Show(choice.Stage);
        _pictures.QueueRedraw();
        _texts.QueueRedraw();
        _swatches.ForEach(swatch => swatch.QueueRedraw());
        _tiles.ForEach(tile => tile.Show(tile.Character == choice.Character, Look.ColorOf(choice.Color)));
        QueueRedraw();
    }

    /// <summary>Everyone who would play. The bots' characters are only drawn by lot when the match starts.</summary>
    private (string Name, int Color, bool IsYou)[] Cards() =>
    [
        .. Seating.WithBots(_choice, new Random(0)).Select((seat, i) => (seat.Name, seat.Color, i == 0)),
    ];

    public override void _Draw()
    {
        Backdrop.DrawGround(this);
        Backdrop.DrawDarkCorner(this, [new(0, 100), new(1280, 52), new(1280, 0), new(0, 0)]);
        Backdrop.DrawDarkCorner(this, [new(0, 590), new(1280, 560), new(1280, 720), new(0, 720)]);
        DrawSetTransform(new Vector2(48, 66), Mathf.DegToRad(-2));
        DrawString(Look.Shout, Vector2.Zero, "Choose your fighter", fontSize: 42, modulate: Look.Paper);
        DrawSetTransform(Vector2.Zero);

        var cards = Cards();
        for (var i = 0; i < cards.Length; i++)
            DrawRect(CardPicture(i), Look.ColorOf(cards[i].Color).Darkened(0.5f));
    }

    private void DrawPictures()
    {
        var sprites = FighterSprites.For(_choice.Character);
        const float height = 455;
        var size = new Vector2(height * sprites.Winner.GetWidth() / sprites.Winner.GetHeight(), height);
        _pictures.DrawTextureRect(
            sprites.Winner, new Rect2(new Vector2(292, 564) - new Vector2(size.X / 2, size.Y), size), tile: false,
            Look.ColorOf(_choice.Color));

        foreach (var tile in _tiles)
        {
            _pictures.DrawTextureRect(
                FighterSprites.For(tile.Character!).Portrait, new Rect2(tile.Position + new Vector2(11, 2), 100, 100),
                tile: false, Look.ColorOf(_choice.Color));
        }

        var cards = Cards();
        for (var i = 0; i < cards.Length; i++)
        {
            if (cards[i].IsYou || Roster.All.Length == 1)
                _pictures.DrawTextureRect(sprites.Portrait, CardPicture(i), tile: false, Look.ColorOf(cards[i].Color));
        }
    }

    private void DrawTexts()
    {
        const float room = 400;
        var name = _choice.Character.Name;
        var fontSize = 46;
        while (fontSize > 20 && Look.Shout.GetStringSize(name, fontSize: fontSize).X > room)
            fontSize--;
        _texts.DrawSetTransform(new Vector2(292, 512), Mathf.DegToRad(-3));
        _texts.DrawTextureRect(Look.Load<Texture2D>("ink-stroke.png"), new Rect2(-285, -72, 570, 140), tile: false);
        _texts.DrawString(
            Look.Shout, new Vector2(-room / 2, fontSize * 0.34f), name, HorizontalAlignment.Center, room, fontSize);
        _texts.DrawSetTransform(Vector2.Zero);

        DrawCheck(_tiles.Find(tile => tile.Character == _choice.Character)!);

        var cards = Cards();
        for (var i = 0; i < cards.Length; i++)
        {
            var picture = CardPicture(i);
            if (!cards[i].IsYou && Roster.All.Length > 1)
            {
                _texts.DrawString(
                    Look.Shout, picture.Position + new Vector2(0, 46), "?", HorizontalAlignment.Center, CardFace, 36,
                    Look.Paper);
            }

            _texts.DrawString(
                Look.PlainBold, new Vector2(picture.Position.X - 12, picture.End.Y + 21), cards[i].Name,
                HorizontalAlignment.Center, CardFace + 24, 15, cards[i].IsYou ? Colors.White : Look.Cream);
        }
    }

    /// <summary>A tick on the corner of the chosen fighter's tile.</summary>
    private void DrawCheck(FighterTile tile)
    {
        var middle = tile.Position + new Vector2(TileSize - 4, 4);
        _texts.DrawCircle(middle, 21, Look.Paper, antialiased: true);
        _texts.DrawCircle(middle, 17, new Color("2f9e4f"), antialiased: true);
        _texts.DrawPolyline(
            [middle + new Vector2(-8, 0), middle + new Vector2(-2, 7), middle + new Vector2(9, -6)], Colors.White, 5,
            antialiased: true);
    }

    private static Rect2 CardPicture(int card) => new(48 + card * CardWidth, CardTop, CardFace, CardFace);

    private Button CreateSwatch(int color)
    {
        var swatch = new Button
        {
            Flat = true,
            FocusMode = FocusModeEnum.None,
            Position = new Vector2(ValueLeft + color * 37, ColorTop + 6),
            Size = new Vector2(34, 44),
        };
        swatch.Draw += () =>
        {
            var isChosen = color == _choice.Color;
            if (isChosen)
                swatch.DrawCircle(swatch.Size / 2, 17, Look.Paper, antialiased: true);
            swatch.DrawCircle(swatch.Size / 2, isChosen ? 15 : 13, Look.Soot, antialiased: true);
            swatch.DrawCircle(swatch.Size / 2, isChosen ? 12 : 10, Look.ColorOf(color), antialiased: true);
        };
        swatch.Pressed += () => ChangeColor(color);
        _swatches.Add(swatch);
        return swatch;
    }

    private static Label CreateValue(float width)
    {
        var label = Look.Label("", Look.PlainBold, 20, Look.Soot);
        label.CustomMinimumSize = new Vector2(width, 0);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        return label;
    }

    /// <summary>What was chosen, between two arrows for the mouse.</summary>
    private static HBoxContainer CreateRow(float top, Action<int> apply, params Control[] values)
    {
        var row = new HBoxContainer { Position = new Vector2(ValueLeft + 4, top) };
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(CreateArrow("<", () => apply(-1)));
        foreach (var value in values)
            row.AddChild(value);
        row.AddChild(CreateArrow(">", () => apply(1)));
        return row;
    }

    private static Button CreateArrow(string text, Action apply)
    {
        var arrow = new Button
        {
            Text = text,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(34, 30),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        arrow.AddThemeFontOverride("font", Look.PlainBold);
        arrow.AddThemeFontSizeOverride("font_size", 18);
        arrow.Pressed += apply;
        return arrow;
    }
}
