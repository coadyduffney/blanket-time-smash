using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>Who won, how everyone else did, and what to do next.</summary>
internal sealed partial class ResultsScreen : Control
{
    /// <summary>The buttons come a little later, so that nobody presses one while still fighting.</summary>
    private const float ButtonDelaySeconds = 0.8f;

    private const float RowsTop = 254;
    private const float RowsHeight = 290;
    private const float LargestRow = 84;

    private readonly MatchState _state;
    private readonly IReadOnlyList<Seat> _seats;
    private readonly bool _canRematch;
    private readonly string _leaveText;
    private readonly Node2D _pictures = new();

    private readonly int[] _winners;

    /// <summary>Everyone in the list: all but a single winner, who has the title instead. Best first.</summary>
    private readonly int[] _listed;

    /// <param name="state">The match after its end. It is only read.</param>
    public ResultsScreen(MatchState state, IReadOnlyList<Seat> seats, bool canRematch, string leaveText)
    {
        _state = state;
        _seats = seats;
        _canRematch = canRematch;
        _leaveText = leaveText;
        int[] order = [.. Enumerable.Range(0, state.PlayerCount).OrderBy(player => Standings.PlaceOf(state, player))];
        _winners = [.. order.Where(player => Standings.PlaceOf(state, player) == 1)];
        _listed = _winners.Length == 1 ? order[1..] : order;

        SetAnchorsPreset(LayoutPreset.FullRect);
        _pictures.Material = FighterSprites.Material;
        _pictures.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _pictures.Draw += DrawPictures;
        AddChild(_pictures);
    }

    public event Action? RematchChosen;
    public event Action? LeaveChosen;

    public override void _Ready() =>
        GetTree().CreateTimer(ButtonDelaySeconds).Timeout += () =>
        {
            if (IsInstanceValid(this) && IsInsideTree())
                AddButtons();
        };

    private float RowHeight => Math.Min(LargestRow, RowsHeight / _listed.Length);

    public override void _Draw()
    {
        Backdrop.DrawGround(this);
        Backdrop.DrawDarkCorner(this, [new(420, 0), new(1280, 104), new(1280, 0)]);
        Backdrop.DrawDarkCorner(this, [new(0, 602), new(1280, 562), new(1280, 720), new(0, 720)]);
        DrawTitle();
        for (var row = 0; row < _listed.Length; row++)
            DrawRow(row, _listed[row]);
    }

    private void DrawTitle()
    {
        var name = _seats[_winners[0]].Name;
        var title = _winners.Length > 1 ? "It's a draw" : name == "You" ? "You win!" : $"{name} wins!";
        const float room = 600;
        var size = 76;
        while (size > 20 && Look.Shout.GetStringSize(title, fontSize: size).X > room)
            size -= 2;

        DrawSetTransform(new Vector2(880, 132), Mathf.DegToRad(-3));
        DrawTextureRect(Look.Load<Texture2D>("ink-stroke.png"), new Rect2(-410, -125, 820, 250), tile: false);
        var isDraw = _winners.Length > 1;
        DrawString(
            Look.Shout, new Vector2(-room / 2, isDraw ? size * 0.35f : size * 0.2f), title,
            HorizontalAlignment.Center, room, size);
        if (!isDraw)
        {
            DrawString(
                Look.Plain, new Vector2(-room / 2, 62), $"{_seats[_winners[0]].Character.Name} · {HowItWent(_winners[0])}", HorizontalAlignment.Center, room, 20,
                Look.Cream);
        }

        DrawSetTransform(Vector2.Zero);
    }

    private void DrawRow(int row, int player)
    {
        var height = RowHeight;
        var picture = PictureOf(row);
        DrawRect(picture, Look.Soot);
        var place = Standings.PlaceOf(_state, player);
        var placeSize = (int)(height * (place <= 2 ? 0.5f : 0.42f));
        DrawString(
            Look.Shout, new Vector2(picture.Position.X - 112, picture.GetCenter().Y + placeSize * 0.35f), Ordinal(place),
            fontSize: placeSize, modulate: Look.Soot);

        var left = picture.End.X + 18;
        var nameSize = height >= 60 ? 21 : 17;
        if (height >= 60)
        {
            DrawString(Look.PlainBold, new Vector2(left, picture.GetCenter().Y - 4), _seats[player].Name, fontSize: nameSize, modulate: Look.Soot);
            DrawString(Look.Plain, new Vector2(left, picture.GetCenter().Y + 21), $"{_seats[player].Character.Name} · {HowItWent(player)}", fontSize: 17, modulate: Look.Soot);
            return;
        }

        // Low rows have space for one line only.
        var baseline = picture.GetCenter().Y + nameSize * 0.36f;
        DrawString(Look.PlainBold, new Vector2(left, baseline), _seats[player].Name, HorizontalAlignment.Left, 200, nameSize, Look.Soot);
        DrawString(Look.Plain, new Vector2(left + 215, baseline), HowItWent(player), fontSize: 16, modulate: Look.Soot);
    }

    /// <summary>The pictures have their own layer, because only they have the shader that colours them.</summary>
    private void DrawPictures()
    {
        for (var row = 0; row < _listed.Length; row++)
            DrawPortrait(row, _seats[_listed[row]]);

        if (_winners.Length == 1)
        {
            DrawWinner(_winners[0], new Vector2(300, 655), 590, facing: 1);
            return;
        }

        DrawWinner(_winners[1], new Vector2(420, 640), 430, facing: -1);
        DrawWinner(_winners[0], new Vector2(190, 655), 460, facing: 1);
    }

    private void DrawPortrait(int row, Seat seat) =>
        _pictures.DrawTextureRect(
            FighterSprites.For(seat.Character).Portrait, PictureOf(row), tile: false, Look.ColorOf(seat.Color));

    private void DrawWinner(int player, Vector2 feet, float height, int facing)
    {
        var picture = FighterSprites.For(_seats[player].Character).Winner;
        var size = new Vector2(height * picture.GetWidth() / picture.GetHeight(), height);
        _pictures.DrawSetTransform(feet, Mathf.DegToRad(-3 * facing), new Vector2(facing, 1));
        _pictures.DrawTextureRect(
            picture, new Rect2(-size.X / 2, -size.Y, size), tile: false, Look.ColorOf(_seats[player].Color));
        _pictures.DrawSetTransform(Vector2.Zero);
    }

    private Rect2 PictureOf(int row)
    {
        var side = RowHeight * 0.74f;
        return new Rect2(770 + 14 * row * RowHeight / LargestRow, RowsTop + row * RowHeight + 8, side, side);
    }

    private string HowItWent(int player)
    {
        ref readonly var fighter = ref _state.Fighters[player];
        var lives = _state.Rules.Lives - fighter.Falls;
        if (!fighter.Active)
            return $"{(lives > 0 ? "Left" : "Out")} at {MatchClock.TimeOf(fighter.OutTick)}";
        return $"{lives} {(lives == 1 ? "life" : "lives")}, {fighter.Damage}%";
    }

    private static string Ordinal(int place) => place switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => $"{place}th" };

    private void AddButtons()
    {
        var items = new HBoxContainer { Position = new Vector2(640, 636) };
        items.AddThemeConstantOverride("separation", 20);
        var leave = InkButton.ForDark(_leaveText);
        leave.Pressed += () => LeaveChosen?.Invoke();
        var first = leave;
        if (_canRematch)
        {
            first = InkButton.ForDark("Rematch");
            first.Pressed += () => RematchChosen?.Invoke();
            items.AddChild(first);
        }

        items.AddChild(leave);
        AddChild(items);
        first.SelectQuietly();
    }
}
