using Bts.Lobby;
using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>
/// Where everyone who joined chooses a fighter with their token, and the host starts the match. Everyone is ready
/// while their token lies on a fighter. Then the host chooses the stage, and that starts the match. The host can also
/// choose it before, while the others still make up their minds.
/// </summary>
internal sealed partial class LobbyScreen : Control
{
    private const int Spots = BoxRules.MaxPlayers;
    private const float SpotWidth = 151;
    private const float PictureHeight = 138;
    private const float NameRoom = 144;

    private const float TileSize = 108;
    private const float TileStep = 128;
    private const float SwatchStep = 52;
    private const int SwatchColumns = 6;
    private const int CopiedTicks = 90;

    /// <summary>The middle of the values of the rules, and how far the arrows are from it.</summary>
    private const float ValueMiddle = 1150;
    private const float ArrowDistance = 58;
    private const float LivesRow = 92;
    private const float MinutesRow = 148;
    private const float StageRow = 208;

    private static readonly Vector2 TilesCorner = new(48, 548);
    private static readonly Vector2 SwatchesCorner = new(706, 554);

    private readonly ILobbyService _service;
    private readonly LobbyRoom _room;
    private readonly HandToken _token;

    /// <summary>Fighters need their own layer, because only they have the shader that colours them.</summary>
    private readonly Node2D _pictures = new();
    private readonly Node2D _texts = new();
    private readonly List<FighterTile> _tiles = [];
    private readonly List<HandSpot> _swatches = [];
    private readonly List<HandSpot> _arrows = [];
    private readonly InkButton _copy = InkButton.ForDark("Copy", 26);
    private readonly InkButton _leave = InkButton.ForDark("Leave", 26);
    private readonly StagePreview _stagePreview = new() { Position = new Vector2(764, StageRow - 27) };

    /// <summary>The whole row of the stage, which the host can press.</summary>
    private readonly HandSpot _stageRow = new() { Position = new Vector2(756, StageRow - 34), Size = new Vector2(512, 68) };
    private readonly ReadyBanner _banner = new(new Vector2(640, 296), 760);
    private readonly Hand _hand;

    /// <summary>Lies over everything while the host chooses where to fight.</summary>
    private StageSelect? _stages;

    /// <summary>Whether choosing a stage there also starts the match.</summary>
    private bool _stagesStart;
    private int _copiedTicks;

    /// <param name="hasChosen">Whether the fighter is from the last match, so that the token already lies on it.</param>
    public LobbyScreen(ILobbyService service, LobbyRoom room, bool hasChosen)
    {
        _service = service;
        _room = room;
        _token = new HandToken(hasChosen ? IndexOf(room.Mine.Kind) : null);
        _hand = new Hand(new Vector2(560, 500), _token);
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    /// <summary>The player wants to leave the lobby.</summary>
    public event Action? Left;

    public override void _Ready()
    {
        for (var i = 0; i < Roster.All.Length; i++)
        {
            var tile = new FighterTile(Roster.All[i], isOnDark: true)
            {
                Position = TilesCorner + new Vector2(i * TileStep, 0),
                Size = new Vector2(TileSize, TileSize),
            };
            AddChild(tile);
            _tiles.Add(tile);
        }

        _hand.UseTiles(_tiles);

        _copy.Position = new Vector2(468, 82);
        _leave.Position = new Vector2(1130, 640);
        _copy.Pressed += () =>
        {
            DisplayServer.ClipboardSet(_service.Code);
            _copy.Text = "Copied";
            _copiedTicks = CopiedTicks;
        };
        _leave.Pressed += () => Left?.Invoke();
        foreach (var item in new[] { _copy, _leave })
        {
            AddChild(item);
            _hand.AddTarget(item);
        }

        foreach (var direction in new[] { -1, 1 })
        {
            AddArrow(LivesRow, direction, () => ChangeRules(direction, 0));
            AddArrow(MinutesRow, direction, () => ChangeRules(0, direction));
        }

        _stageRow.Draw += DrawStageRow;
        AddChild(_stageRow);
        _hand.AddTarget(_stageRow, () => OpenStages(start: false));
        AddChild(_stagePreview);
        for (var i = 0; i < Seating.Colors; i++)
            AddSwatch(i);

        _pictures.Material = FighterSprites.Material;
        _pictures.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _pictures.Draw += DrawPictures;
        _texts.Draw += DrawTexts;
        AddChild(_pictures);
        AddChild(_texts);
        AddChild(new HandHints(hasToken: true, Look.Cream) { Position = new Vector2(48, 682) });
        AddChild(_banner);
        _hand.AddTarget(_banner, () => OpenStages(start: true));

        _hand.TokenMoved += tile =>
        {
            if (tile is { } index)
                _room.Choose(Roster.All[index].Kind, _room.Mine.Color);
        };
        _hand.TokenPlaced += tile =>
        {
            _room.Choose(Roster.All[tile].Kind, _room.Mine.Color);
            _room.SetReady(true);
        };
        _hand.TokenTaken += () => _room.SetReady(false);
        _hand.ColorChanged += ChangeColor;
        _hand.StartPressed += () => OpenStages(start: true);
        _hand.Left += () => Left?.Invoke();
        AddChild(_hand);

        _room.SetReady(!_token.IsHeld);
        Refresh();
    }

    /// <summary>Shows how the lobby is now. Call it once per tick.</summary>
    public void Refresh()
    {
        if (_copiedTicks > 0 && --_copiedTicks == 0)
            _copy.Text = "Copy";
        if (_stages is not null && _stagesStart && !_room.CanStart)
            CloseStages(); // Someone left, joined or took their token back.

        // Only the host can change the rules. Everyone else just sees them.
        foreach (var arrow in _arrows)
            arrow.Visible = _room.IsHost;
        _hand.CanStart = _room.CanStart;
        _hand.Dress(Look.ColorOf(_room.Mine.Color), LabelOf(_room.Seats.ToList().FindIndex(seat => seat.Id == _service.LocalId)));
        _banner.Show(
            _room.IsEveryoneReady,
            _room.IsHost ? ReadyBanner.PressStart() : $"{Shorten(_service.NameOf(_room.HostId), 19, 260)} chooses the stage");

        for (var i = 0; i < _tiles.Count; i++)
            _tiles[i].Show(i == _token.Tile, Look.ColorOf(_room.Mine.Color));
        _stagePreview.Show(_room.Stage);
        _stageRow.QueueRedraw();
        _swatches.ForEach(swatch => swatch.QueueRedraw());
        _pictures.QueueRedraw();
        _texts.QueueRedraw();
        QueueRedraw();
    }

    private static int IndexOf(FighterKind kind) => Array.FindIndex(Roster.All, character => character.Kind == kind);

    /// <summary>What is on the token of the player in this spot. Nothing until the host has given them one.</summary>
    private static string LabelOf(int spot) => spot < 0 ? "" : $"P{spot + 1}";

    /// <param name="start">Whether to start the match with the stage, or only to choose it for later.</param>
    private void OpenStages(bool start)
    {
        if (_stages is not null || !(start ? _room.CanStart : _room.IsHost))
            return;

        Sounds.Play("menu_choose");
        _stagesStart = start;
        _stages = new StageSelect(_room.Stage, _hand.MousePlace);
        _stages.Pointed += _room.SetStage; // The others see what the host is looking at.
        _stages.Closed += CloseStages;
        _stages.Chosen += stage =>
        {
            _room.SetStage(stage);
            if (start)
                _room.Start(Random.Shared);
            else
                CloseStages();
        };
        _hand.Visible = false;
        AddChild(_stages);
    }

    private void CloseStages()
    {
        _stages?.QueueFree();
        _stages = null;
        _hand.Visible = true;
    }

    private void ChangeRules(int lives, int minutes)
    {
        var before = _room.Rules;
        _room.SetRules(_room.Lives + lives, _room.Minutes + minutes);
        if (_room.Rules != before)
            Sounds.Play("menu_move");
    }

    /// <summary>Moves on to the next colour that nobody else has.</summary>
    private void ChangeColor(int change)
    {
        var color = _room.Mine.Color + change;
        while (_room.IsTaken((color + Seating.Colors) % Seating.Colors))
            color += change;
        ChooseColor((color + Seating.Colors) % Seating.Colors);
    }

    private void ChooseColor(int color)
    {
        var before = _room.Mine.Color;
        _room.Choose(_room.Mine.Kind, color);
        if (_room.Mine.Color != before)
            Sounds.Play("menu_move");
    }

    public override void _Draw()
    {
        Backdrop.DrawGround(this);
        Backdrop.DrawDarkCorner(this, [new(0, 132), new(865, 0), new(0, 0)]);
        Backdrop.DrawDarkCorner(this, [new(0, 420), new(1280, 380), new(1280, 720), new(0, 720)]);

        DrawSetTransform(new Vector2(330, 108), Mathf.DegToRad(-3));
        DrawTextureRect(Look.Load<Texture2D>("ink-stroke.png"), new Rect2(-345, -98, 690, 196), tile: false);
        DrawString(Look.Plain, new Vector2(-252, -40), "Join code", fontSize: 17);
        DrawString(Look.Shout, new Vector2(-254, 38), _service.Code, fontSize: 74);
        DrawSetTransform(Vector2.Zero);

        DrawRow(LivesRow, "Lives", $"{_room.Lives}", 30);
        DrawRow(MinutesRow, "Minutes", $"{_room.Minutes}", 30);

        for (var spot = 0; spot < Spots; spot++)
        {
            if (spot >= _room.Seats.Count)
                DrawOpenSpot(spot, "Open spot");
            else if (IsUndecided(spot))
                DrawOpenSpot(spot, null);
        }

        DrawString(Look.Plain, new Vector2(48, 527), "Your fighter:", fontSize: 18, modulate: Look.Cream);
        var fighter = _hand.ShownTile is { } shown ? Roster.All[shown].Name : "put your token on one";
        DrawString(Look.PlainBold, new Vector2(172, 527), fighter, fontSize: 18, modulate: Look.Paper);
        DrawString(Look.Plain, new Vector2(706, 527), "Your colour:", fontSize: 18, modulate: Look.Cream);
        DrawMultilineString(
            Look.Plain, new Vector2(1050, 571), Hint(), width: 196, fontSize: 16, modulate: Look.Cream);
    }

    /// <summary>What the stage is. It says that it can be pressed to whoever can do that.</summary>
    private void DrawStageRow()
    {
        var isPointed = _stageRow.IsPointed && _room.IsHost;
        if (isPointed)
            _stageRow.DrawRect(new Rect2(Vector2.Zero, _stageRow.Size), Look.Soot);
        var color = isPointed ? Look.Paper : Look.Soot;
        _stageRow.DrawString(Look.Shout, new Vector2(142, 45), "Stage", fontSize: 30, modulate: color);
        const float room = 240;
        var left = ValueMiddle - _stageRow.Position.X - room / 2;
        var name = StagePictures.NameOf(_room.Stage);
        var fontSize = 20;
        while (fontSize > 12 && Look.Shout.GetStringSize(name, fontSize: fontSize).X > room)
            fontSize--;
        _stageRow.DrawString(
            Look.Shout, new Vector2(left, _room.IsHost ? 34 : 41), name, HorizontalAlignment.Center, room, fontSize, color);
        if (_room.IsHost)
            _stageRow.DrawString(Look.Plain, new Vector2(left, 55), "Press to change", HorizontalAlignment.Center, room, 14, color);
    }

    private void DrawRow(float middle, string title, string value, int size)
    {
        DrawString(Look.Shout, new Vector2(898, middle + 11), title, fontSize: 30, modulate: Look.Soot);
        const float room = 240;
        DrawString(
            Look.Shout, new Vector2(ValueMiddle - room / 2, middle + size * 0.37f), value,
            HorizontalAlignment.Center, room, size, Look.Soot);
    }

    private string Hint()
    {
        if (_token.IsHeld)
            return "Put your token on a fighter to get ready.";
        if (_service.Members.Count < LobbyRoom.MinPlayers)
            return "Give your friends the code.";
        foreach (var seat in _room.Seats)
        {
            if (seat.Id != _service.LocalId && seat.Presence != Presence.Ready)
                return $"Waiting for {Shorten(_service.NameOf(seat.Id), 16, 180)}";
        }

        return _room.IsEveryoneReady ? "Everyone is ready." : "Someone is joining...";
    }
    /// <summary>Where the feet of a player are, on the edge of the dark ground.</summary>
    private static Vector2 FeetAt(int spot)
    {
        var x = 112 + spot * SpotWidth;
        return new Vector2(x, 420 - 40 * x / 1280 + 2);
    }

    private void DrawOpenSpot(int spot, string? text)
    {
        var feet = FeetAt(spot);
        var color = new Color(Look.Soot, 0.55f);
        var head = feet + new Vector2(0, -98);
        for (var i = 0; i < 12; i++)
            DrawArc(head, 24, i * Mathf.Tau / 12, (i + 0.55f) * Mathf.Tau / 12, 4, color, 3, antialiased: true);
        Vector2[] body = [new(-27, -4), new(-27, -58), new(-12, -72), new(12, -72), new(27, -58), new(27, -4)];
        for (var i = 1; i < body.Length; i++)
            DrawDashedLine(feet + body[i - 1], feet + body[i], color, 3, 8, aligned: true, antialiased: true);
        if (text is not null)
            DrawCentered(this, Look.Plain, feet + new Vector2(0, 30), text, 14, new Color(Look.Cream, 0.6f));
    }

    private void DrawPictures()
    {
        for (var spot = 0; spot < _room.Seats.Count; spot++)
        {
            if (IsUndecided(spot))
                continue;

            var seat = Shown(spot);
            var picture = FighterSprites.For(Array.Find(Roster.All, character => character.Kind == seat.Kind)!).Winner;
            var size = new Vector2(PictureHeight * picture.GetWidth() / picture.GetHeight(), PictureHeight);
            _pictures.DrawTextureRect(
                picture, new Rect2(FeetAt(spot) - new Vector2(size.X / 2, size.Y), size), tile: false, Look.ColorOf(seat.Color));
        }

        foreach (var tile in _tiles)
        {
            _pictures.DrawTextureRect(
                FighterSprites.For(tile.Character!).Portrait, new Rect2(tile.Position + new Vector2(11, 1), 86, 86),
                tile: false, Look.ColorOf(_room.Mine.Color));
        }
    }

    /// <summary>What someone chose. This player sees their own choice at once, not only when the host agrees.</summary>
    private LobbySeat Shown(int spot) =>
        _room.Seats[spot].Id == _service.LocalId ? _room.Mine : _room.Seats[spot];

    /// <summary>Whether this is the player, whose token is not over any fighter. The others only see the last one.</summary>
    private bool IsUndecided(int spot) => _room.Seats[spot].Id == _service.LocalId && _hand.ShownTile is null;

    private void DrawTexts()
    {
        // The others' tokens are smaller, and keep to the edge so that the portrait stays visible.
        for (var spot = 0; spot < _room.Seats.Count; spot++)
        {
            var seat = _room.Seats[spot];
            if (seat.Id == _service.LocalId || seat.Presence != Presence.Ready)
                continue;

            var place = _tiles[IndexOf(seat.Kind)].Position + new Vector2(15 + spot % 4 * 26, spot < 4 ? 8 : 74);
            Hand.DrawToken(_texts, place, Look.ColorOf(seat.Color), LabelOf(spot), 15);
        }

        for (var spot = 0; spot < _room.Seats.Count; spot++)
        {
            var seat = Shown(spot);
            var feet = FeetAt(spot);
            var isMine = seat.Id == _service.LocalId;
            var tag = seat.Presence switch { Presence.Ready => "Ready", Presence.Playing => "Playing", _ => null };
            if (tag is not null)
                DrawTag(feet, tag, seat.Presence == Presence.Ready);

            const int nameSize = 16;
            var name = isMine
                ? Shorten(_service.NameOf(seat.Id), nameSize, NameRoom - 48) + " (you)"
                : Shorten(_service.NameOf(seat.Id), nameSize, NameRoom);
            DrawCentered(_texts, Look.PlainBold, feet + new Vector2(0, 30), name, nameSize, Look.Paper);
            if (seat.Id == _room.HostId)
                DrawCentered(_texts, Look.Plain, feet + new Vector2(0, 52), "Hosting", 14, Look.Cream);
            if (!isMine)
                DrawPing(feet + new Vector2(0, seat.Id == _room.HostId ? 73 : 52), _service.ConnectionTo(seat.Id).PingMs);
        }
    }

    private void DrawTag(Vector2 feet, string text, bool isReady)
    {
        _texts.DrawSetTransform(feet + new Vector2(0, -26), Mathf.DegToRad(-7));
        _texts.DrawRect(new Rect2(-52, -18, 104, 36), isReady ? Look.Soot : Look.Cream);
        DrawCentered(_texts, Look.Shout, new Vector2(0, 8), text, 22, isReady ? Colors.White : Look.Soot);
        _texts.DrawSetTransform(Vector2.Zero);
    }

    private void DrawPing(Vector2 middle, int? ping)
    {
        if (ping is not { } ms)
            return;

        var text = $"{ms} ms";
        var width = 27 + Look.Plain.GetStringSize(text, fontSize: 14).X;
        var left = middle - new Vector2(width / 2, 0);
        var bars = ms < 80 ? 3 : ms < 130 ? 2 : 1;
        for (var i = 0; i < 3; i++)
        {
            var height = 5 + 4 * i;
            var color = i >= bars ? new Color("4a5055") : bars == 1 ? new Color("ef5b4b") : new Color("7cc4e0");
            _texts.DrawRect(new Rect2(left + new Vector2(i * 7, -height), 5, height), color);
        }

        _texts.DrawString(Look.Plain, left + new Vector2(27, 0), text, fontSize: 14, modulate: Look.Cream);
    }

    private static void DrawCentered(CanvasItem canvas, Font font, Vector2 middle, string text, int size, Color color)
    {
        const float room = 400;
        canvas.DrawString(font, middle - new Vector2(room / 2, 0), text, HorizontalAlignment.Center, room, size, color);
    }

    private static string Shorten(string name, int fontSize, float room)
    {
        bool Fits(string text) => Look.PlainBold.GetStringSize(text, fontSize: fontSize).X <= room;
        if (Fits(name))
            return name;

        var length = name.Length;
        while (length > 1 && !Fits(name[..length] + "..."))
            length--;
        return name[..length] + "...";
    }

    private void AddArrow(float row, int direction, Action change)
    {
        var arrow = HandSpot.CreateArrow(new Vector2(ValueMiddle + direction * ArrowDistance, row), direction);
        AddChild(arrow);
        _arrows.Add(arrow);
        _hand.AddTarget(arrow, change);
    }

    private void AddSwatch(int color)
    {
        var swatch = new HandSpot
        {
            Position = SwatchesCorner + new Vector2(color % SwatchColumns, color / SwatchColumns) * SwatchStep,
            Size = new Vector2(44, 44),
        };
        swatch.Draw += () =>
        {
            var middle = swatch.Size / 2;
            if (color == _room.Mine.Color || (swatch.IsPointed && !_room.IsTaken(color)))
            {
                swatch.DrawCircle(middle, 22, color == _room.Mine.Color ? Look.Paper : Look.Cream, antialiased: true);
                swatch.DrawCircle(middle, 19, Look.Soot, antialiased: true);
            }

            swatch.DrawCircle(middle, 16, new Color(Look.ColorOf(color), _room.IsTaken(color) ? 0.2f : 1), antialiased: true);
        };
        AddChild(swatch);
        _swatches.Add(swatch);
        _hand.AddTarget(swatch, () => ChooseColor(color));
    }
}
