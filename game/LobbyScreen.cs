using Bts.Lobby;
using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>Where everyone who joined chooses a fighter and gets ready, and the host starts the match.</summary>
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

    private static readonly Vector2 TilesCorner = new(48, 552);
    private static readonly Vector2 SwatchesCorner = new(706, 574);

    private readonly ILobbyService _service;
    private readonly LobbyRoom _room;

    /// <summary>Fighters need their own layer, because only they have the shader that colours them.</summary>
    private readonly Node2D _pictures = new();
    private readonly Node2D _texts = new();
    private readonly List<FighterTile> _tiles = [];
    private readonly List<Button> _swatches = [];
    private readonly InkButton _copy = InkButton.ForDark("Copy", 26);
    private readonly InkButton _lives = InkButton.ForMenu("Lives", 30);
    private readonly InkButton _minutes = InkButton.ForMenu("Minutes", 30);
    private readonly InkButton _stage = InkButton.ForMenu("Stage", 30);
    private readonly StagePreview _stagePreview = new() { Position = new Vector2(752, 177) };
    private readonly InkButton _color = InkButton.ForDark("Colour", 26);
    private readonly InkButton _go = InkButton.ForDark("Ready", 42);
    private readonly InkButton _leave = InkButton.ForDark("Leave", 26);

    private bool? _wasHost;
    private int _copiedTicks;

    public LobbyScreen(ILobbyService service, LobbyRoom room)
    {
        _service = service;
        _room = room;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    /// <summary>The player wants to leave the lobby.</summary>
    public event Action? Left;

    public override void _Ready()
    {
        _copy.Position = new Vector2(468, 82);
        _lives.Position = new Vector2(860, 66);
        _minutes.Position = new Vector2(860, 122);
        _stage.Position = new Vector2(860, 178);
        _color.Position = new Vector2(676, 508);
        _go.Position = new Vector2(908, 530);
        _leave.Position = new Vector2(1130, 660);

        _copy.Pressed += () =>
        {
            DisplayServer.ClipboardSet(_service.Code);
            _copy.Text = "Copied";
            _copiedTicks = CopiedTicks;
        };
        _lives.ChangesWith(change => ChangeRules(change, 0));
        _minutes.ChangesWith(change => ChangeRules(0, change));
        _stage.ChangesWith(ChangeStage);
        _color.ChangesWith(ChangeColor);
        _go.Pressed += () =>
        {
            if (_room.IsHost)
                _room.Start(Random.Shared);
            else
                _room.SetReady(_room.Mine.Presence != Presence.Ready);
        };
        _leave.Pressed += () => Left?.Invoke();

        for (var i = 0; i < Roster.All.Length; i++)
        {
            var character = Roster.All[i];
            var tile = new FighterTile(character, isOnDark: true)
            {
                Position = TilesCorner + new Vector2(i * TileStep, 0),
                Size = new Vector2(TileSize, TileSize),
            };
            tile.Pressed += () =>
            {
                _room.Choose(character.Kind, _room.Mine.Color);
                _go.GrabFocus();
            };
            AddChild(tile);
            _tiles.Add(tile);
        }

        foreach (var item in new[] { _copy, _lives, _minutes, _stage, _color, _go, _leave })
            AddChild(item);
        AddChild(_stagePreview);
        for (var i = 0; i < Seating.Colors; i++)
            AddChild(CreateSwatch(i));

        _pictures.Material = FighterSprites.Material;
        _pictures.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _pictures.Draw += DrawPictures;
        _texts.Draw += DrawTexts;
        AddChild(_pictures);
        AddChild(_texts);

        _tiles[^1].FocusNeighborRight = _tiles[^1].GetPathTo(_color);
        _color.FocusNeighborBottom = _color.GetPathTo(_go);
        _go.FocusNeighborTop = _go.GetPathTo(_color);
        _go.FocusNeighborBottom = _go.GetPathTo(_leave);
        _go.FocusNeighborRight = _go.GetPathTo(_leave);
        _leave.FocusNeighborTop = _leave.FocusNeighborLeft = _leave.GetPathTo(_go);
        _copy.FocusNeighborRight = _copy.GetPathTo(_lives);
        _lives.FocusNeighborTop = _lives.GetPathTo(_copy);
        _lives.FocusNeighborBottom = _lives.GetPathTo(_minutes);
        _minutes.FocusNeighborTop = _minutes.GetPathTo(_lives);
        _minutes.FocusNeighborBottom = _minutes.GetPathTo(_stage);
        _stage.FocusNeighborTop = _stage.GetPathTo(_minutes);
        _stage.FocusNeighborBottom = _stage.GetPathTo(_color);

        Refresh();
        ChosenTile().SelectQuietly();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel"))
            return;

        GetViewport().SetInputAsHandled();
        Sounds.Play("menu_choose");
        Left?.Invoke();
    }

    /// <summary>Shows how the lobby is now. Call it once per tick.</summary>
    public void Refresh()
    {
        if (_copiedTicks > 0 && --_copiedTicks == 0)
            _copy.Text = "Copy";
        if (_wasHost != _room.IsHost)
            ShowRole();

        var isReady = _room.Mine.Presence == Presence.Ready;
        _go.Text = _room.IsHost ? "Start match" : isReady ? "Not ready" : "Ready";
        _go.Disabled = _room.IsHost && !_room.CanStart;
        _go.QueueRedraw();

        var chosen = ChosenTile();
        foreach (var tile in _tiles)
        {
            tile.Show(tile == chosen, Look.ColorOf(_room.Mine.Color));
            tile.FocusNeighborTop = tile.GetPathTo(_copy);
        }

        // Coming back to the fighters must not change the one that was chosen.
        foreach (var item in new[] { _color, _go })
            item.FocusNeighborLeft = item.GetPathTo(chosen);
        _copy.FocusNeighborBottom = _copy.GetPathTo(chosen);

        _stagePreview.Show(_room.Stage);
        _swatches.ForEach(swatch => swatch.QueueRedraw());
        _pictures.QueueRedraw();
        _texts.QueueRedraw();
        QueueRedraw();
    }

    /// <summary>Only the host can change the rules and the stage. Everyone else just sees them.</summary>
    private void ShowRole()
    {
        _wasHost = _room.IsHost;
        foreach (var item in new[] { _lives, _minutes, _stage })
        {
            item.Disabled = !_room.IsHost;
            item.FocusMode = _room.IsHost ? FocusModeEnum.All : FocusModeEnum.None;
        }

        var aboveColor = _room.IsHost ? _stage : _copy;
        _color.FocusNeighborTop = _color.GetPathTo(aboveColor);
        if (_room.IsHost)
            _room.SetReady(false); // The host starts the match instead.
    }

    private FighterTile ChosenTile() => _tiles.Find(tile => tile.Character!.Kind == _room.Mine.Kind)!;

    private void ChangeRules(int lives, int minutes)
    {
        var before = _room.Rules;
        _room.SetRules(_room.Lives + lives, _room.Minutes + minutes);
        if (_room.Rules != before)
            Sounds.Play("menu_move");
    }

    private void ChangeStage(int change)
    {
        Sounds.Play("menu_move");
        _room.SetStage(StagePictures.After(_room.Stage, change));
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

        DrawValue(_lives, $"{_room.Lives}", 1130, 30);
        DrawValue(_minutes, $"{_room.Minutes}", 1130, 30);
        DrawValue(_stage, StagePictures.NameOf(_room.Stage), 1160, 18);

        for (var spot = _room.Seats.Count; spot < Spots; spot++)
            DrawOpenSpot(spot);

        DrawString(
            Look.Plain, new Vector2(48, 531), "Your fighter:", fontSize: 18, modulate: Look.Cream);
        DrawString(Look.PlainBold, new Vector2(172, 531), ChosenTile().Character!.Name, fontSize: 18, modulate: Look.Paper);
        DrawString(Look.Plain, new Vector2(934, 614), Hint(), fontSize: 16, modulate: Look.Cream);
    }

    private void DrawValue(InkButton item, string value, float middle, int size)
    {
        const float room = 240;
        DrawString(
            Look.Shout, new Vector2(middle - room / 2, item.Position.Y + item.Size.Y / 2 + size * 0.37f),
            _room.IsHost ? $"< {value} >" : value, HorizontalAlignment.Center, room, size, Look.Soot);
    }

    private string Hint()
    {
        if (!_room.IsHost)
        {
            return _room.Mine.Presence == Presence.Ready
                ? $"Waiting for {Shorten(_service.NameOf(_room.HostId), 16, 130)} to start."
                : "Pick a fighter, then ready up.";
        }

        if (_service.Members.Count < LobbyRoom.MinPlayers)
            return "Give your friends the code.";
        foreach (var seat in _room.Seats)
        {
            if (seat.Id != _service.LocalId && seat.Presence != Presence.Ready)
                return $"Waiting for {Shorten(_service.NameOf(seat.Id), 16, 180)}";
        }

        return _room.CanStart ? "Everyone is ready." : "Someone is joining...";
    }

    /// <summary>Where the feet of a player are, on the edge of the dark ground.</summary>
    private static Vector2 FeetAt(int spot)
    {
        var x = 112 + spot * SpotWidth;
        return new Vector2(x, 420 - 40 * x / 1280 + 2);
    }

    private void DrawOpenSpot(int spot)
    {
        var feet = FeetAt(spot);
        var color = new Color(Look.Soot, 0.55f);
        var head = feet + new Vector2(0, -98);
        for (var i = 0; i < 12; i++)
            DrawArc(head, 24, i * Mathf.Tau / 12, (i + 0.55f) * Mathf.Tau / 12, 4, color, 3, antialiased: true);
        Vector2[] body = [new(-27, -4), new(-27, -58), new(-12, -72), new(12, -72), new(27, -58), new(27, -4)];
        for (var i = 1; i < body.Length; i++)
            DrawDashedLine(feet + body[i - 1], feet + body[i], color, 3, 8, aligned: true, antialiased: true);
        DrawCentered(this, Look.Plain, feet + new Vector2(0, 30), "Open spot", 14, new Color(Look.Cream, 0.6f));
    }

    private void DrawPictures()
    {
        for (var spot = 0; spot < _room.Seats.Count; spot++)
        {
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

    private void DrawTexts()
    {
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

    private Button CreateSwatch(int color)
    {
        var swatch = new Button
        {
            Flat = true,
            FocusMode = FocusModeEnum.None,
            Position = SwatchesCorner + new Vector2(color % SwatchColumns, color / SwatchColumns) * SwatchStep,
            Size = new Vector2(44, 44),
        };
        swatch.Draw += () =>
        {
            var isChosen = color == _room.Mine.Color;
            var middle = swatch.Size / 2;
            if (isChosen)
                swatch.DrawCircle(middle, 22, Look.Paper, antialiased: true);
            if (isChosen)
                swatch.DrawCircle(middle, 19, Look.Soot, antialiased: true);
            swatch.DrawCircle(middle, 16, new Color(Look.ColorOf(color), _room.IsTaken(color) ? 0.2f : 1), antialiased: true);
        };
        swatch.Pressed += () => ChooseColor(color);
        _swatches.Add(swatch);
        return swatch;
    }
}
