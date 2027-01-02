using Godot;

namespace Bts.Game;

/// <summary>Where a player chooses their fighter with a token, their colour and how many bots to fight, and then where.</summary>
internal sealed partial class SelectScreen : Control
{
    private const int TileColumns = 4;
    private const int TileRows = 2;
    private const float TileSize = 122;
    private const float TileGap = 16;
    private const float CardWidth = 98;
    private const float CardTop = 606;
    private const float CardFace = 66;
    private const int Cards = OfflineTest.MaxBots + 1;

    private static readonly Vector2 TilesCorner = new(620, 104);
    private static readonly Vector2 SwatchesCorner = new(770, 388);

    private readonly HandToken _token;
    private readonly Hand _hand;
    private readonly List<FighterTile> _tiles = [];
    private readonly List<HandSpot> _swatches = [];
    private readonly List<HandSpot> _cards = [];
    private readonly ReadyBanner _banner = new(new Vector2(914, 530), 560);

    /// <summary>Fighters need their own layer, because only they have the shader that colours them.</summary>
    private readonly Node2D _pictures = new();
    private readonly Node2D _texts = new();
    private FighterChoice _choice;

    /// <summary>Lies over everything while the player chooses where to fight.</summary>
    private StageSelect? _stages;

    /// <param name="hasChosen">Whether the fighter is from the last match, so that the token already lies on it.</param>
    public SelectScreen(FighterChoice choice, bool hasChosen)
    {
        _choice = choice;
        _token = new HandToken(hasChosen ? Array.IndexOf(Roster.All, choice.Character) : null);
        _hand = new Hand(new Vector2(510, 300), _token);
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public event Action<FighterChoice>? Chosen;

    /// <summary>The player wants to go back to the menu. The choice so far is worth keeping.</summary>
    public event Action<FighterChoice>? Left;

    public override void _Ready()
    {
        for (var i = 0; i < TileColumns * TileRows; i++)
        {
            var character = i < Roster.All.Length ? Roster.All[i] : null;
            var tile = new FighterTile(character)
            {
                Position = TilesCorner + new Vector2(i % TileColumns, i / TileColumns) * (TileSize + TileGap),
                Size = new Vector2(TileSize, TileSize),
            };
            AddChild(tile);
            if (character is not null)
                _tiles.Add(tile);
        }

        _hand.UseTiles(_tiles);
        for (var i = 0; i < Seating.Colors; i++)
            AddSwatch(i);
        for (var i = 0; i < Cards; i++)
            AddCard(i);

        var back = InkButton.ForDark("Back");
        back.Position = new Vector2(1114, 612);
        back.Pressed += () => Left?.Invoke(_choice);
        AddChild(back);
        _hand.AddTarget(back);

        _pictures.Material = FighterSprites.Material;
        _pictures.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _pictures.Draw += DrawPictures;
        _texts.Draw += DrawTexts;
        AddChild(_pictures);
        AddChild(_texts);
        AddChild(new HandHints(hasToken: true, Look.Soot) { Position = new Vector2(620, 439) });
        AddChild(_banner);
        _hand.AddTarget(_banner, OpenStages);

        _hand.TokenMoved += tile =>
            Choose(tile is { } index ? _choice with { Character = Roster.All[index] } : _choice);
        _hand.TokenPlaced += tile => Choose(_choice with { Character = Roster.All[tile] });
        _hand.ColorChanged += change => ChangeColor((_choice.Color + change + Seating.Colors) % Seating.Colors);
        _hand.StartPressed += OpenStages;
        _hand.Left += () => Left?.Invoke(_choice);
        AddChild(_hand);

        InputDevices.Changed += ShowReady;
        Choose(_choice);
    }

    public override void _ExitTree() => InputDevices.Changed -= ShowReady;

    private void ShowReady()
    {
        _hand.CanStart = !_token.IsHeld;
        _banner.Show(!_token.IsHeld, ReadyBanner.PressStart());
    }

    private void OpenStages()
    {
        if (_token.IsHeld || _stages is not null)
            return;

        Sounds.Play("menu_choose");
        _stages = new StageSelect(_choice.Stage, _hand.MousePlace);
        _stages.Pointed += stage => _choice = _choice with { Stage = stage };
        _stages.Closed += () =>
        {
            _stages.QueueFree();
            _stages = null;
            _hand.Visible = true;
        };
        _stages.Chosen += stage => Chosen?.Invoke(_choice with { Stage = stage });
        _hand.Visible = false;
        AddChild(_stages);
    }

    private void ChangeColor(int color)
    {
        if (color == _choice.Color)
            return;

        Sounds.Play("menu_move");
        Choose(_choice with { Color = color });
    }

    /// <summary>Pressing a bot sends it away, and pressing an open place adds one.</summary>
    private void PressCard(int card)
    {
        Sounds.Play("menu_choose");
        Choose(_choice with { BotCount = _choice.BotCount + (card <= _choice.BotCount ? -1 : 1) });
    }

    private void Choose(FighterChoice choice)
    {
        _choice = choice;
        ShowReady();
        _hand.Dress(Look.ColorOf(choice.Color), "P1");
        _pictures.QueueRedraw();
        _texts.QueueRedraw();
        _swatches.ForEach(swatch => swatch.QueueRedraw());
        _cards.ForEach(card => card.QueueRedraw());
        for (var i = 0; i < _tiles.Count; i++)
            _tiles[i].Show(i == _token.Tile, Look.ColorOf(choice.Color));
        QueueRedraw();
    }

    /// <summary>Everyone who would play. The bots' characters are only drawn by lot when the match starts.</summary>
    private Seat[] Seats() => Seating.WithBots(_choice, new Random(0));

    /// <summary>Who the player has, or would have if they let go of the token here. Null if it is not over anyone.</summary>
    private Character? Shown => _hand.ShownTile is { } tile ? Roster.All[tile] : null;

    public override void _Draw()
    {
        Backdrop.DrawGround(this);
        Backdrop.DrawDarkCorner(this, [new(0, 100), new(1280, 52), new(1280, 0), new(0, 0)]);
        Backdrop.DrawDarkCorner(this, [new(0, 590), new(1280, 560), new(1280, 720), new(0, 720)]);
        DrawSetTransform(new Vector2(48, 66), Mathf.DegToRad(-2));
        DrawString(Look.Shout, Vector2.Zero, "Choose your fighter", fontSize: 42, modulate: Look.Paper);
        DrawSetTransform(Vector2.Zero);
        DrawString(Look.Shout, new Vector2(620, SwatchesCorner.Y + 34), "Colour", fontSize: 32, modulate: Look.Soot);
    }

    private void DrawPictures()
    {
        if (Shown is { } character)
        {
            var winner = FighterSprites.For(character).Winner;
            const float height = 455;
            var size = new Vector2(height * winner.GetWidth() / winner.GetHeight(), height);
            _pictures.DrawTextureRect(
                winner, new Rect2(new Vector2(292, 564) - new Vector2(size.X / 2, size.Y), size), tile: false,
                Look.ColorOf(_choice.Color));
            _pictures.DrawTextureRect(
                FighterSprites.For(character).Portrait, CardPicture(0), tile: false, Look.ColorOf(_choice.Color));
        }

        foreach (var tile in _tiles)
        {
            _pictures.DrawTextureRect(
                FighterSprites.For(tile.Character!).Portrait, new Rect2(tile.Position + new Vector2(11, 2), 100, 100),
                tile: false, Look.ColorOf(_choice.Color));
        }
    }

    private void DrawTexts()
    {
        if (Shown is null)
        {
            _texts.DrawString(
                Look.Shout, new Vector2(92, 430), "?", HorizontalAlignment.Center, 400, 260, new Color(Look.Soot, 0.4f));
        }

        const float room = 400;
        var name = Shown?.Name ?? "Who will it be?";
        var fontSize = 46;
        while (fontSize > 20 && Look.Shout.GetStringSize(name, fontSize: fontSize).X > room)
            fontSize--;
        _texts.DrawSetTransform(new Vector2(292, 512), Mathf.DegToRad(-3));
        _texts.DrawTextureRect(Look.Load<Texture2D>("ink-stroke.png"), new Rect2(-285, -72, 570, 140), tile: false);
        _texts.DrawString(
            Look.Shout, new Vector2(-room / 2, fontSize * 0.34f), name, HorizontalAlignment.Center, room, fontSize);
        _texts.DrawSetTransform(Vector2.Zero);
    }

    private static Rect2 CardPicture(int card) => new(48 + card * CardWidth, CardTop, CardFace, CardFace);

    /// <summary>One of the places in the match along the bottom. All but the player's own can be pressed.</summary>
    private void AddCard(int place)
    {
        var picture = CardPicture(place);
        var card = new HandSpot { Position = picture.Position, Size = picture.Size + new Vector2(0, 28) };
        card.Draw += () =>
        {
            var face = new Rect2(Vector2.Zero, picture.Size);
            var seats = Seats();
            var isOpen = place >= seats.Length;
            if (card.IsPointed)
                card.DrawRect(face.Grow(5), Look.Paper);
            card.DrawRect(face, isOpen ? new Color("2c3135") : Look.ColorOf(seats[place].Color).Darkened(0.5f));
            if (isOpen || place > 0)
            {
                card.DrawString(
                    Look.Shout, new Vector2(0, 46), isOpen ? "+" : "?", HorizontalAlignment.Center, CardFace, 36,
                    isOpen ? new Color(Look.Cream, 0.5f) : Look.Paper);
            }

            var text = isOpen ? "Add bot" : place > 0 && card.IsPointed ? "Remove" : seats[place].Name;
            card.DrawString(
                Look.PlainBold, new Vector2(-14, CardFace + 23), text, HorizontalAlignment.Center, CardFace + 28, 14,
                place == 0 ? Colors.White : new Color(Look.Cream, isOpen && !card.IsPointed ? 0.5f : 1));
        };
        AddChild(card);
        _cards.Add(card);
        if (place > 0)
            _hand.AddTarget(card, () => PressCard(place));
    }

    private void AddSwatch(int color)
    {
        var swatch = new HandSpot { Position = SwatchesCorner + new Vector2(color * 39, 0), Size = new Vector2(39, 46) };
        swatch.Draw += () =>
        {
            var isChosen = color == _choice.Color;
            if (isChosen || swatch.IsPointed)
                swatch.DrawCircle(swatch.Size / 2, 18, Look.Paper, antialiased: true);
            swatch.DrawCircle(swatch.Size / 2, isChosen ? 16 : 14, Look.Soot, antialiased: true);
            swatch.DrawCircle(swatch.Size / 2, isChosen ? 13 : 11, Look.ColorOf(color), antialiased: true);
        };
        AddChild(swatch);
        _swatches.Add(swatch);
        _hand.AddTarget(swatch, () => ChangeColor(color));
    }
}
