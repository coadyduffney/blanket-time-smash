using Bts.Rollback;
using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>Draws a match with boxes for fighters, and the effects of what happens in it.</summary>
public sealed partial class BoxArena : Node2D
{
    private const float PlatformThickness = 12;
    private const int TagFontSize = 15;
    private const int TagLineHeight = 18;

    /// <summary>Damage at which hits look their strongest.</summary>
    private const float FullStrengthDamage = 130;

    /// <summary>What the player at this PC has no part in shakes their view less.</summary>
    private const float OthersShake = 0.35f;

    private const int FlashTicks = 4;
    private const int StretchTicks = 8;
    private const int TagPopTicks = 14;

    private static readonly Color Outside = new("171c1f");
    private static readonly Color Inside = new("1c2225");
    private static readonly Color FloorSide = new("4a4a41");
    private static readonly Color AttackFill = new("e0202b8c");
    private static readonly Color AttackEdge = new("ff5b52");

    private static readonly Color[] PlayerColors =
    [
        new("e8352e"), new("2f7de1"), new("f2c230"), new("3daa5c"),
        new("9b5de0"), new("f08bc0"), new("27b7b7"), new("e9e4d4"),
    ];

    private readonly ArenaCamera _camera = new();
    private readonly ImpactEffects _effects = new();
    private readonly Vector2[] _lastFeet = new Vector2[BoxRules.MaxPlayers];
    private MatchState? _state;
    private IReadOnlyList<string> _names = [];

    /// <summary>Whether to draw exactly where attacks hit.</summary>
    public bool ShowsHitAreas { get; set; }

    /// <summary>Draws the state from now on. It is only read. Call this once per tick.</summary>
    public void Show(
        MatchState state, IReadOnlyList<string> names, IReadOnlyList<MatchEvent> events, int localPlayer)
    {
        _state = state;
        _names = names;
        _effects.Advance();
        foreach (var matchEvent in events)
            React(matchEvent, state, localPlayer);

        for (var player = 0; player < state.PlayerCount; player++)
        {
            ref readonly var fighter = ref state.Fighters[player];
            _lastFeet[player] = ToUnits(fighter.Pos);
            if (!fighter.Active || state.Tick % 2 != 0)
                continue;

            if (fighter is { HitstunTicks: > 0, FreezeTicks: 0 } or { Motion: Motion.AirDodge })
                _effects.AddDust(Middle(_lastFeet[player]), Vector2.Zero, 16);
            else if (fighter.Motion is Motion.Skid or Motion.HeavyLanding)
                _effects.AddDust(_lastFeet[player], new Vector2(0, 1));
        }

        _camera.Follow(state);
        QueueRedraw();
    }

    private void React(MatchEvent matchEvent, MatchState state, int localPlayer)
    {
        ref readonly var fighter = ref state.Fighters[matchEvent.Player];
        var feet = ToUnits(fighter.Pos);
        var share = matchEvent.Player == localPlayer || matchEvent.By == localPlayer ? 1 : OthersShake;
        switch (matchEvent.Kind)
        {
            case MatchEventKind.Hit:
                var strength = Math.Min(1, fighter.Damage / FullStrengthDamage);
                var direction = ToUnits(fighter.Vel);
                _effects.AddHit(Middle(feet), direction, strength, PlayerColors[matchEvent.By]);
                _camera.Shake((3 + 12 * strength) * share, direction);
                break;
            case MatchEventKind.Fall:
                // By now the fighter is back at the start, so this needs where they were before.
                var from = _lastFeet[matchEvent.Player];
                var centre = new Vector2(0, (BoxRules.BoundaryTop + BoxRules.BoundaryBottom) / 2f);
                _effects.AddKnockout(from, centre - from, PlayerColors[matchEvent.Player]);
                _camera.Shake(20 * share, from - centre);
                break;
            case MatchEventKind.AirJump:
                _effects.AddPuff(feet);
                break;
            case MatchEventKind.Dodge:
                _effects.AddPuff(Middle(feet));
                break;
            case MatchEventKind.Dash:
                for (var i = 0; i < 3; i++)
                    _effects.AddDust(feet, new Vector2(-fighter.Facing * (2 + 2 * i), 1 + i * 0.6f));
                break;
            case MatchEventKind.Jump or MatchEventKind.Land:
                _effects.AddDust(feet, new Vector2(-4, 0.5f));
                _effects.AddDust(feet, new Vector2(4, 0.5f));
                break;
        }
    }

    public override void _Draw()
    {
        if (_state is null)
            return;

        DrawRect(new Rect2(0, 0, 1280, 720), Outside);
        DrawRect(
            Area(-BoxRules.BoundaryX, BoxRules.BoundaryBottom, 2 * BoxRules.BoundaryX,
                BoxRules.BoundaryTop - BoxRules.BoundaryBottom),
            Inside);
        DrawStage();

        // Tags go over everything, and player 0 goes over the others.
        for (var player = _state.PlayerCount - 1; player >= 0; player--)
            DrawBox(_state.Fighters[player], PlayerColors[player]);
        for (var player = _state.PlayerCount - 1; player >= 0; player--)
            DrawAttack(_state.Fighters[player]);
        _effects.Draw(this, _camera);
        for (var player = _state.PlayerCount - 1; player >= 0; player--)
            DrawTag(_state.Fighters[player], _names[player], PlayerColors[player]);
    }

    private void DrawStage()
    {
        const float lip = 14;
        var floor = Stage.Surfaces[0];
        DrawRect(Area(floor.X - floor.HalfWidth, -Stage.FloorDepth, 2 * floor.HalfWidth, Stage.FloorDepth), FloorSide);
        DrawRect(Area(floor.X - floor.HalfWidth, -lip, 2 * floor.HalfWidth, lip), Look.Cream);
        foreach (var platform in Stage.Surfaces.Skip(1))
        {
            DrawRect(
                Area(platform.X - platform.HalfWidth, platform.Y - PlatformThickness, 2 * platform.HalfWidth,
                    PlatformThickness),
                Look.Cream);
        }
    }

    private void DrawBox(in BoxFighter fighter, Color color)
    {
        if (!fighter.Active)
            return;

        var feet = ToUnits(fighter.Pos);
        if (WasHitWithin(fighter, FlashTicks))
            color = Colors.White;
        if (fighter.FreezeTicks > 0 && fighter.HitstunTicks > 0)
            feet.X += fighter.FreezeTicks % 2 == 0 ? 4 : -4; // Whoever was hit rattles in place.

        else if (Movement.IsInvulnerable(fighter))
            color = color.Lerp(Colors.White, _state!.Tick / 3 % 2 == 0 ? 0.65f : 0.25f);
        else if (fighter.Motion is Motion.AirDodge or Motion.Helpless)
            color = color.Darkened(0.4f);

        var height = BoxRules.BoxHeight * Stretch(fighter);
        var width = BoxRules.BoxWidth * BoxRules.BoxHeight / height;
        DrawRect(Area(feet.X - width / 2, feet.Y, width, height), color);

        // An eye, to show which way the fighter faces.
        var eye = new Vector2(feet.X + fighter.Facing * width * 0.25f, feet.Y + height * 0.72f);
        DrawRect(Area(eye.X - 4, eye.Y - 5, 8, 10), Look.Soot);
    }

    /// <summary>How tall to draw a fighter: taller after a jump, flatter before it and after a landing.</summary>
    private float Stretch(in BoxFighter fighter)
    {
        float After(int tick) => tick == BoxRules.Never ? 0 : Math.Max(0, 1 - (_state!.Tick - tick) / (float)StretchTicks);
        return fighter.Motion switch
        {
            Motion.Crouch => BoxRules.CrouchHeight / (float)BoxRules.BoxHeight,
            Motion.JumpSquat or Motion.HeavyLanding => 0.75f,
            _ => 1 + 0.25f * After(Math.Max(fighter.JumpTick, fighter.AirJumpTick)) - 0.25f * After(fighter.LandTick),
        };
    }

    private void DrawAttack(in BoxFighter fighter)
    {
        if (!fighter.Active || fighter.AttackTicks == 0)
            return;

        DrawSlash(fighter);
        if (!ShowsHitAreas
            || fighter.AttackTicks is < BoxRules.AttackFirstActiveTick or > BoxRules.AttackLastActiveTick)
            return;

        var feet = ToUnits(fighter.Pos);
        var near = BoxRules.BoxWidth / 2f;
        var left = fighter.Facing > 0 ? feet.X + near : feet.X - near - BoxRules.AttackReach;
        var bottom = feet.Y + (BoxRules.BoxHeight - BoxRules.AttackHeight) / 2f;
        var area = Area(left, bottom, BoxRules.AttackReach, BoxRules.AttackHeight);
        DrawRect(area, AttackFill);
        DrawRect(area.Grow(-1), AttackEdge, filled: false, width: 2);
    }

    /// <summary>A crescent that sweeps down in front of the fighter and thins out behind its tip.</summary>
    private void DrawSlash(in BoxFighter fighter)
    {
        const int pieces = 10;
        const float from = 1.25f;
        const float to = -0.95f;
        var tip = Mathf.Clamp((fighter.AttackTicks - 1) / 5f, 0, 1);
        var tail = Mathf.Clamp((fighter.AttackTicks - 5) / 7f, 0, 1);
        if (tip - tail < 0.05f)
            return;

        var centre = ToUnits(fighter.Pos) + new Vector2(fighter.Facing * 8, BoxRules.BoxHeight / 2f);
        var shape = new Vector2[2 * pieces + 1];
        for (var i = 0; i <= pieces; i++)
        {
            var part = i / (float)pieces;
            var direction = Vector2.FromAngle(Mathf.Lerp(from, to, Mathf.Lerp(tail, tip, part)));
            direction.X *= fighter.Facing;
            shape[i] = _camera.ToScreen(centre + direction * 64);
            if (i > 0)
                shape[2 * pieces + 1 - i] = _camera.ToScreen(centre + direction * (64 - 26 * part));
        }

        DrawColoredPolygon(shape, new Color(Colors.White, 0.9f - 0.5f * tail));
    }

    /// <summary>Name and damage, with a small arrow down to the box.</summary>
    private void DrawTag(in BoxFighter fighter, string name, Color color)
    {
        if (!fighter.Active)
            return;

        var head = _camera.ToScreen(ToUnits(fighter.Pos) + new Vector2(0, BoxRules.BoxHeight * 1.1f));
        DrawColoredPolygon([head, head + new Vector2(-6, -7), head + new Vector2(6, -7)], color);

        // The number jumps up in size when it changes.
        var pop = WasHitWithin(fighter, TagPopTicks) ? 1 - (_state!.Tick - fighter.HitTick) / (float)TagPopTicks : 0;
        var heat = Math.Min(1, fighter.Damage / 150f);
        DrawTagLine(
            $"{fighter.Damage}%", head + new Vector2(0, -12), TagFontSize + (int)(12 * pop),
            Colors.White.Lerp(new Color("ff4a36"), heat));
        DrawTagLine(name, head + new Vector2(0, -12 - TagLineHeight - 10 * pop), TagFontSize, Colors.White);
    }

    private void DrawTagLine(string text, Vector2 baselineCentre, int size, Color color)
    {
        var width = Look.PlainBold.GetStringSize(text, fontSize: size).X;
        var start = baselineCentre - new Vector2(width / 2, 0);
        DrawStringOutline(Look.PlainBold, start, text, fontSize: size, size: 5, modulate: Look.Soot);
        DrawString(Look.PlainBold, start, text, fontSize: size, modulate: color);
    }

    private bool WasHitWithin(in BoxFighter fighter, int ticks) =>
        fighter.HitTick != BoxRules.Never && _state!.Tick - fighter.HitTick <= ticks;

    private static Vector2 Middle(Vector2 feet) => feet + new Vector2(0, BoxRules.BoxHeight / 2f);

    /// <summary>The place on screen of a rectangle given by its bottom left corner and size in units.</summary>
    private Rect2 Area(float left, float bottom, float width, float height) =>
        new(_camera.ToScreen(new Vector2(left, bottom + height)), new Vector2(width, height) * _camera.Zoom);

    internal static Vector2 ToUnits(FixVec2 value)
    {
        float one = Fix.FromInt(1).Raw;
        return new Vector2(value.X.Raw / one, value.Y.Raw / one);
    }
}
