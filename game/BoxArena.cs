using Bts.Rollback;
using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>Draws the stage and the fighters of a match, and the effects of what happens in it.</summary>
public sealed partial class BoxArena : Node2D
{
    private const int TagFontSize = 15;

    /// <summary>With more players than this, names move out of each other's way.</summary>
    private const int MostPlainTags = 4;

    /// <summary>The space between names, in pixels, and the part of the way that they move per tick.</summary>
    private const float TagGap = 8;
    private const float TagGlide = 0.3f;

    /// <summary>Launch speed at which hits look their strongest.</summary>
    private const float FullStrengthPower = 24;

    /// <summary>What the player at this PC has no part in shakes their view less.</summary>
    private const float OthersShake = 0.35f;

    /// <summary>Ticks between two wisps of smoke.</summary>
    private const int SmokeTicks = 5;

    /// <summary>Faster than this, in units per tick, the wisps would be too far apart to look like smoke.</summary>
    private const float SmokeSpeed = 4;

    private const int FlashTicks = 4;
    private const int StretchTicks = 8;

    /// <summary>Lies over everything beyond the boundary.</summary>
    private static readonly Color Outside = new("0a0c0e73");
    private static readonly Color AttackFill = new("e0202b8c");
    private static readonly Color AttackEdge = new("ff5b52");
    private static readonly Color Coffee = new("5b3219");
    private static readonly Color CoffeeFoam = new("a9713f");
    private static readonly Color Moss = new("6d9a4e");
    private static readonly Color Steel = new("b9c2c8");
    private static readonly Color Tape = new("ffd23c");
    private static readonly Color Rage = new("ff5a26");
    private static readonly Color Lightning = new("8fd8ff");
    private static readonly Color DarkMoss = new("466b36");

    private readonly ArenaCamera _camera = new();
    private readonly ImpactEffects _effects = new();

    /// <summary>Fighters need their own layer, because only they have the shader that colours them.</summary>
    private readonly Node2D _fighters = new();
    private readonly Node2D _overlay = new();
    private readonly FighterBubbles _bubbles;
    private readonly GnomeEffects _gnome;
    private readonly Vector2[] _lastFeet = new Vector2[BoxRules.MaxPlayers];

    /// <summary>How far each name is moved up to keep clear of the others, in pixels. Null is someone without a name.</summary>
    private readonly float?[] _tagRise = new float?[BoxRules.MaxPlayers];
    private int _localPlayer;
    private MatchState? _state;
    private StagePictures? _stage;
    private IReadOnlyList<Seat> _seats = [];

    /// <summary>Whether to draw exactly where attacks hit.</summary>
    public bool ShowsHitAreas { get; set; }

    public BoxArena()
    {
        _bubbles = new FighterBubbles(DrawFighter);
        _gnome = new GnomeEffects(_overlay, _camera);
    }

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _fighters.Material = FighterSprites.Material;
        _fighters.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _fighters.Draw += DrawFighters;
        _overlay.Draw += DrawOverlay;
        AddChild(_fighters);
        AddChild(_overlay);
        AddChild(_bubbles);
    }

    /// <summary>Draws the state from now on. It is only read. Call this once per tick.</summary>
    public void Show(
        MatchState state, IReadOnlyList<Seat> seats, IReadOnlyList<MatchEvent> events, int localPlayer)
    {
        _state = state;
        _stage ??= new StagePictures(state.StageId);
        _seats = seats;
        _effects.Advance();
        foreach (var matchEvent in events)
            React(matchEvent, state, localPlayer);

        for (var player = 0; player < state.PlayerCount; player++)
        {
            ref readonly var fighter = ref state.Fighters[player];
            _lastFeet[player] = ToUnits(fighter.Pos);
            if (fighter.Active && (state.Tick + player) % SmokeTicks == 0
                && ToUnits(fighter.Vel).Length() < SmokeSpeed
                && Moves.Get(MoveId.DownSpecial, fighter.Kind) is { Measure: null, Guard: null }
                && FighterSprites.For(seats[player].Character).SpotOf(fighter, state.Tick) is { } smoke)
                _effects.AddSmoke(_lastFeet[player] + smoke);
            if (fighter is { Active: true, FreezeTicks: 0 } && Moves.Of(fighter).Measure is { } measure
                && fighter.AttackTicks == measure.At)
                _effects.AddSplash(_lastFeet[player] + new Vector2(0, 62), Tape);
            if (fighter is { Active: true, FreezeTicks: 0 } && Moves.Of(fighter) is { Smack: not null } rip
                && fighter.AttackTicks == rip.Hits[0].From)
                _effects.AddCloud(_lastFeet[player] + new Vector2(0, 42));
            if (fighter is { Active: true, FreezeTicks: 0 } && Moves.Of(fighter).Recall is { } recall
                && fighter.AttackTicks == recall.At)
                _effects.AddPuff(Middle(_lastFeet[player]));
            if (!fighter.Active || state.Tick % 2 != 0)
                continue;

            if (fighter.AttackTicks > 0 && fighter.Move is MoveId.SideSpecial or MoveId.UpSpecial && Moves.Of(fighter).Vine is null)
                _effects.AddDust(Middle(_lastFeet[player]), -ToUnits(fighter.Vel) * 0.2f, 14);
            else if (fighter is { HitstunTicks: > 0, FreezeTicks: 0 } or { Motion: Motion.AirDodge })
                _effects.AddDust(Middle(_lastFeet[player]), Vector2.Zero, 16);
            else if (fighter.Motion is Motion.Skid or Motion.HeavyLanding)
                _effects.AddDust(_lastFeet[player], new Vector2(0, 1));
        }

        foreach (ref readonly var shot in state.Shots.AsSpan())
        {
            if (shot.Spilled && Moves.Of(shot).Puddle!.Damage > 0 && state.Tick % 9 == 0)
            {
                // Steam rises from one place after another.
                var across = (state.Tick / 9 * 5 % 8 / 7f - 0.5f) * Moves.Of(shot).Puddle!.Width * 0.8f;
                _effects.AddSmoke(ToUnits(shot.Pos) + new Vector2(across, 2));
            }
        }

        _camera.Follow(state);
        _bubbles.Show(state, seats, _camera, localPlayer);
        PlaceTags(state, localPlayer);
        QueueRedraw();
        _fighters.QueueRedraw();
        _overlay.QueueRedraw();
    }

    private void React(MatchEvent matchEvent, MatchState state, int localPlayer)
    {
        ref readonly var fighter = ref state.Fighters[matchEvent.Player];
        var feet = ToUnits(fighter.Pos);
        var share = matchEvent.Player == localPlayer || matchEvent.By == localPlayer ? 1 : OthersShake;
        switch (matchEvent.Kind)
        {
            case MatchEventKind.Hit:
                var strength = Math.Min(1, fighter.HitPower / FullStrengthPower);
                var direction = ToUnits(fighter.Vel);
                _effects.AddHit(Middle(feet), direction, strength, ColorOf(matchEvent.By));
                _camera.Shake((3 + 12 * strength) * share, direction);
                break;
            case MatchEventKind.Fall:
                // By now the fighter is back at the start, so this needs where they were before.
                var from = _lastFeet[matchEvent.Player];
                var centre = new Vector2(0, (state.Stage.BoundaryTop + BoxRules.BoundaryBottom) / 2f);
                _effects.AddKnockout(from, centre - from, ColorOf(matchEvent.Player));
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
            case MatchEventKind.Block:
                _effects.AddPuff(Middle(feet));
                _camera.Shake(2 * share, ToUnits(fighter.Vel));
                break;
            case MatchEventKind.Grab:
                _effects.AddPuff(Middle(feet) + new Vector2(fighter.Facing * 20, 0));
                break;
            case MatchEventKind.Burst when Shots.HasPuddle(state, matchEvent.Player):
                foreach (ref readonly var shot in state.Shots.AsSpan(matchEvent.Player * Shots.PerPlayer, Shots.PerPlayer))
                {
                    if (shot.Spilled)
                        _effects.AddSplash(ToUnits(shot.Pos), Moves.Of(shot).Puddle!.Damage > 0 ? Coffee : Moss);
                }

                break;
            case MatchEventKind.Burst:
                _camera.Shake(7 * share, Vector2.Up);
                break;
            case MatchEventKind.Break:
                _effects.AddHit(Middle(feet), Vector2.Up, 1, ColorOf(matchEvent.Player));
                _camera.Shake(12 * share, Vector2.Up);
                break;
            case MatchEventKind.Land when Moves.Of(fighter).Slam is not null:
                _camera.Shake(9 * share, Vector2.Up);
                for (var i = -3; i <= 3; i++)
                    _effects.AddDust(feet + new Vector2(i * 8, 0), new Vector2(i * 2.5f, 1.5f), 12);
                break;
            case MatchEventKind.Down:
                _camera.Shake(4 * share, Vector2.Up);
                for (var i = -2; i <= 2; i++)
                    _effects.AddDust(feet + new Vector2(i * 9, 0), new Vector2(i * 2, 1.2f), 11);
                break;
            case MatchEventKind.Tech:
                _effects.AddPuff(Middle(feet));
                _effects.AddDust(feet, new Vector2(-5, 0.5f));
                _effects.AddDust(feet, new Vector2(5, 0.5f));
                break;
            case MatchEventKind.Answer:
                _effects.AddHit(Middle(feet), Vector2.Up, 0.6f, Tape);
                _camera.Shake(6 * share, Vector2.Up);
                break;
            case MatchEventKind.Cancel:
                _effects.AddPuff(feet);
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

        _stage!.Draw(this, _camera);
        DrawOutside(_state.Stage);
        for (var player = 0; player < _state.PlayerCount; player++)
        {
            DrawReturnPlatform(_state.Fighters[player], ColorOf(player));
            DrawLadder(_state.Fighters[player]);
        }
    }

    private void DrawFighters()
    {
        // Player 0 goes over the others.
        for (var player = _state is null ? -1 : _state.PlayerCount - 1; player >= 0; player--)
            DrawFighter(_fighters, player, _camera.ToScreen(ToUnits(_state!.Fighters[player].Pos)), _camera.Zoom);
    }

    private void DrawOverlay()
    {
        if (_state is null)
            return;

        for (var player = _state.PlayerCount - 1; player >= 0; player--)
        {
            DrawAttack(_state.Fighters[player]);
            DrawShield(_state.Fighters[player], ColorOf(player));
            DrawStars(_state.Fighters[player]);
        }

        for (var player = 0; player < _state.PlayerCount; player++)
        {
            DrawGeyser(_state.Fighters[player]);
            DrawVine(_state.Fighters[player]);
            DrawTape(_state.Fighters[player]);
            DrawTools(_state.Fighters[player], ColorOf(player));
            DrawPreparedGlow(_state.Fighters[player], FighterSprites.For(_seats[player].Character));
            DrawThunder(_state.Fighters[player]);
            if (_state.Fighters[player].Active)
                _gnome.DrawIce(_state.Fighters[player]);
        }

        for (var i = 0; i < _state.PlayerCount * Shots.PerPlayer; i++)
            DrawShot(_state.Shots[i], ColorOf(Shots.OwnerOf(i)));

        _effects.Draw(_overlay, _camera);
        for (var player = _state.PlayerCount - 1; player >= 0; player--)
        {
            if (player != _localPlayer)
                DrawTag(player);
        }

        DrawTag(_localPlayer);
    }

    /// <summary>Darkens what is beyond the boundary, so that everyone sees how far they can go.</summary>
    private void DrawOutside(Stage stage)
    {
        const float far = 4000;
        var height = stage.BoundaryTop - BoxRules.BoundaryBottom;
        DrawRect(Area(-far, stage.BoundaryTop, 2 * far, far), Outside);
        DrawRect(Area(-far, BoxRules.BoundaryBottom - far, 2 * far, far), Outside);
        DrawRect(Area(-far, BoxRules.BoundaryBottom, far - stage.BoundaryX, height), Outside);
        DrawRect(Area(stage.BoundaryX, BoxRules.BoundaryBottom, far - stage.BoundaryX, height), Outside);
    }

    /// <param name="feet">Where the feet are on the canvas.</param>
    /// <param name="zoom">Pixels per unit.</param>
    private void DrawFighter(CanvasItem canvas, int player, Vector2 feet, float zoom)
    {
        ref readonly var fighter = ref _state!.Fighters[player];
        if (!fighter.Active)
            return;

        var color = ColorOf(player);
        float flash = 0;
        if (WasHitWithin(fighter, FlashTicks))
            flash = 0.85f;
        if (fighter.FreezeTicks > 0 && fighter.HitstunTicks > 0)
            feet.X += (fighter.FreezeTicks % 2 == 0 ? 4 : -4) * zoom; // Whoever was hit rattles in place.
        else if (fighter.ChargeTicks > 0 && fighter.AttackTicks == Moves.Of(fighter).ChargeAt)
        {
            feet.X += (_state.Tick % 4 < 2 ? 1 : -1) * zoom;
            flash = _state.Tick / 4 % 2 * (0.15f + 0.35f * fighter.ChargeTicks / BoxRules.MaxChargeTicks);
        }
        else if (Movement.IsInvulnerable(fighter))
            flash = _state.Tick / 3 % 2 == 0 ? 0.55f : 0.15f;
        else if (fighter.Motion == Motion.Helpless)
            color = color.Darkened(0.4f);

        var stretch = Stretch(fighter);
        var scale = new Vector2(fighter.Facing / stretch, stretch) * zoom;
        FighterSprites.For(_seats[player].Character).Draw(canvas, fighter, _state.Tick, feet, scale, color, flash);
    }

    /// <summary>How tall to draw a fighter: a little taller after a jump, and flatter after a landing.</summary>
    private float Stretch(in BoxFighter fighter)
    {
        float After(int tick) => tick == BoxRules.Never ? 0 : Math.Max(0, 1 - (_state!.Tick - tick) / (float)StretchTicks);
        return 1 + 0.14f * After(Math.Max(fighter.JumpTick, fighter.AirJumpTick)) - 0.14f * After(fighter.LandTick);
    }

    /// <summary>The small platform under someone who comes back. It blinks before it vanishes.</summary>
    private void DrawReturnPlatform(in BoxFighter fighter, Color color)
    {
        if (!fighter.Active || fighter.Motion != Motion.Return)
            return;
        if (BoxRules.ReturnTicks - fighter.MotionTicks < 50 && fighter.MotionTicks % 10 < 4)
            return;

        var feet = ToUnits(fighter.Pos);
        DrawRect(Area(feet.X - 32, feet.Y - 10, 64, 10), color);
        DrawRect(Area(feet.X - 34, feet.Y - 4, 68, 4), Look.Paper);
    }

    private void DrawShield(in BoxFighter fighter, Color color)
    {
        if (!fighter.Active || fighter.Motion != Motion.Shield)
            return;

        // It is drawn exactly as big as it is.
        var middle = ToUnits(fighter.Pos) + new Vector2(0, Bodies.Get(fighter.Kind).Height / 2f);
        if (fighter.FreezeTicks > 0)
            middle.X += fighter.FreezeTicks % 2 == 0 ? 2 : -2;
        var centre = _camera.ToScreen(middle);
        var radius = Combat.ShieldRadius(fighter) * _camera.Zoom;
        var isBlocking = fighter.ShieldStun > 0;
        _overlay.DrawCircle(centre, radius, new Color(isBlocking ? color.Lerp(Colors.White, 0.6f) : color, 0.42f));
        _overlay.DrawArc(centre, radius, 0, Mathf.Tau, 40, color.Lerp(Colors.White, 0.55f), 2.5f * _camera.Zoom, true);
        _overlay.DrawArc(
            centre, radius * 0.78f, Mathf.Pi * 1.1f, Mathf.Pi * 1.4f, 12, new Color(Colors.White, 0.7f),
            4 * _camera.Zoom, true);
    }

    /// <summary>Stars that circle over the head of someone dizzy.</summary>
    private void DrawStars(in BoxFighter fighter)
    {
        if (!fighter.Active || fighter.Motion != Motion.Broken || !fighter.Grounded)
            return;

        const int stars = 4;
        const int corners = 10;
        for (var i = 0; i < stars; i++)
        {
            var angle = _state!.Tick * 0.09f + i * Mathf.Tau / stars;
            var at = ToUnits(fighter.Pos)
                + new Vector2(26 * Mathf.Cos(angle), Bodies.Get(fighter.Kind).Height + 4 + 7 * Mathf.Sin(angle));
            var shape = new Vector2[corners];
            for (var corner = 0; corner < corners; corner++)
            {
                var size = corner % 2 == 0 ? 6 : 2.6f;
                shape[corner] = _camera.ToScreen(
                    at + Vector2.FromAngle(Mathf.Pi / 2 + corner * Mathf.Tau / corners) * size);
            }

            _overlay.DrawColoredPolygon(shape, new Color("ffd75a"));
        }
    }

    private void DrawAttack(in BoxFighter fighter)
    {
        if (!fighter.Active || fighter.AttackTicks == 0)
            return;

        var move = Moves.Of(fighter);
        foreach (var hit in move.Hits)
        {
            if (!IsOnGeyser(fighter) && !IsOnLadder(fighter) && move.Vine is null && move.Smack is null
                && fighter is not { Kind: FighterKind.Gnome or FighterKind.Bert, Move: MoveId.DownSmash })
                DrawSwoosh(fighter, hit);
            DrawHitArea(fighter, hit);
        }

        if (move.Grab is { } grab)
            DrawHitArea(fighter, new HitArea(grab.From, grab.To, grab.X, grab.Y, grab.Width, grab.Height, 0, 0, 0, 0));
    }

    private void DrawShot(in Shot shot, Color color)
    {
        if (shot.Move == MoveId.None)
            return;

        var data = Moves.Of(shot);
        var at = ToUnits(shot.Pos) + new Vector2(0, data.Height / 2f);
        var size = new Vector2(data.Width, data.Height);
        if (shot.Spilled)
        {
            size = new Vector2(data.Puddle!.Width, Shots.PuddleHeight);
            at = ToUnits(shot.Pos) + new Vector2(0, size.Y / 2);
            if (data.Puddle.Damage > 0)
                DrawPuddle(ToUnits(shot.Pos), size.X, shot.Ticks, data.Puddle.Life, color);
            else
                DrawMoss(ToUnits(shot.Pos), size.X, shot.Ticks, data.Puddle.Life, color);
        }
        else if (shot.Kind == FighterKind.Moss)
        {
            DrawClump(at, size, shot.Ticks * -0.1f * shot.Facing, color);
        }
        else if (data.Puddle is not null)
        {
            DrawCup(at, size, shot.Ticks * -0.13f * shot.Facing, color);
        }
        else if (shot.Kind == FighterKind.Meatball)
        {
            DrawMeatball(at, size, shot.Ticks * -0.16f * shot.Facing);
        }
        else if (shot.Kind == FighterKind.Drill)
        {
            DrawNail(at, shot.Facing);
        }
        else if (shot.Kind == FighterKind.Gnome)
        {
            _gnome.DrawBall(at, size.X, shot.Ticks * -0.2f * shot.Facing, color);
        }
        else if (data.Burst is null)
        {
            DrawPillow(at, size * 1.15f, shot.Ticks * -0.28f * shot.Facing, color);
        }
        else if (Shots.IsBursting(shot))
        {
            size = new Vector2(data.Burst.Width, data.Burst.Height);
            var part = (shot.Ticks - data.Life) / (float)data.Burst.Ticks;
            DrawBlob(at, size * (0.5f + 0.5f * part), 0, 2, new Color(Colors.White, 0.85f - 0.5f * part));
            DrawBlob(at, size * 0.8f * part, 0, 2, new Color(color, 0.6f));
        }
        else
        {
            DrawClock(at, size, data.Life - shot.Ticks, color);
        }

        if (ShowsHitAreas)
            _overlay.DrawRect(Area(at.X - size.X / 2, at.Y - size.Y / 2, size.X, size.Y), AttackEdge, false, 2);
    }

    /// <summary>Flat on the ground. It spreads out quickly, and shrinks before it is gone.</summary>
    private void DrawPuddle(Vector2 at, float width, int ticks, int life, Color color)
    {
        width *= Math.Min(1, 0.4f + ticks / 10f) * Math.Min(1, (life - ticks + 8) / 40f);
        var wobble = 1 + 0.08f * Mathf.Sin(ticks * 0.2f);
        DrawBlob(at + new Vector2(0, 1), new Vector2(width + 7, 15), 0, 2.4f, Look.Paper);
        DrawBlob(at + new Vector2(0, 1), new Vector2(width + 3, 11), 0, 2.4f, color.Darkened(0.25f));
        DrawBlob(at + new Vector2(0, 1), new Vector2(width - 1, 8), 0, 2.4f, Coffee);
        DrawBlob(at + new Vector2(-width * 0.17f, 2.4f), new Vector2(width * 0.34f * wobble, 2.6f), 0, 2, CoffeeFoam);
        DrawBlob(at + new Vector2(width * 0.22f, 2), new Vector2(width * 0.12f / wobble, 2), 0, 2, CoffeeFoam);
    }

    /// <summary>A flying clump of moss with a flower in the colour of whoever threw it.</summary>
    private void DrawClump(Vector2 at, Vector2 size, float turn, Color color)
    {
        foreach (var (grow, part) in new[] { (8f, Look.Paper), (4f, Look.Soot), (0f, Moss) })
        {
            for (var i = 0; i < 5; i++)
            {
                var offset = Vector2.FromAngle(turn + i * Mathf.Tau / 5) * size * 0.27f;
                DrawBlob(at + offset, size * 0.55f + new Vector2(grow, grow), 0, 2, part);
            }
        }

        DrawBlob(at, size * 0.5f, 0, 2, DarkMoss);
        DrawBlob(at, new Vector2(7, 7), 0, 2, color);
        DrawBlob(at, new Vector2(3, 3), 0, 2, Look.Paper);
    }

    /// <summary>A bumpy carpet that grows quickly and withers at the end, with flowers that tell whose it is.</summary>
    private void DrawMoss(Vector2 at, float width, int ticks, int life, Color color)
    {
        const int bumps = 9;
        width *= Math.Min(1, 0.25f + ticks / 14f);
        var height = Math.Min(1, ticks / 10f) * Math.Min(1, (life - ticks + 4) / 40f);
        foreach (var (grow, part) in new[] { (7f, Look.Paper), (3.5f, Look.Soot), (0f, Moss) })
        {
            for (var i = 0; i < bumps; i++)
            {
                var x = (i / (bumps - 1f) - 0.5f) * (width - 16);
                var bump = (9 + 4 * ((i * 5) % 3)) * height;
                DrawBlob(at + new Vector2(x, 1), new Vector2(21 + grow, bump + grow), 0, 2.2f, part);
            }
        }

        for (var i = 0; i < 4; i++)
        {
            var x = (i / 3f - 0.5f) * (width - 30);
            DrawBlob(at + new Vector2(x + 5, 1.5f), new Vector2(9, 4 * height), 0, 2, DarkMoss);
            if (i == 1)
                continue;
            var sway = Mathf.Sin(ticks * 0.06f + i) * 1.2f;
            var top = at + new Vector2(x + sway, 11 * height);
            _overlay.DrawLine(_camera.ToScreen(at + new Vector2(x, 2)), _camera.ToScreen(top), DarkMoss, 2 * _camera.Zoom);
            DrawBlob(top, new Vector2(8, 8) * height, 0, 2, Look.Soot);
            DrawBlob(top, new Vector2(6, 6) * height, 0, 2, color);
        }
    }

    /// <summary>The vine shoots out, and then goes back or holds on to the ledge.</summary>
    private void DrawVine(in BoxFighter fighter)
    {
        if (!fighter.Active || fighter.AttackTicks == 0 || Moves.Of(fighter).Vine is not { } vine)
            return;

        var feet = ToUnits(fighter.Pos);
        var hand = feet + new Vector2(fighter.Facing * vine.X, vine.Y);
        Vector2 tip;
        if (Combat.IsReeling(fighter))
        {
            tip = ToUnits(fighter.VineAt) + new Vector2(0, -2);
        }
        else
        {
            const int backTicks = 6;
            var part = Math.Min(
                (fighter.AttackTicks - vine.From + 1) / (float)Vine.GrowTicks, 1 - (fighter.AttackTicks - vine.To) / (float)backTicks);
            if (part <= 0)
                return;
            var end = feet + new Vector2(fighter.Facing * vine.TipX, vine.TipY);
            tip = hand.Lerp(end, Math.Min(1, part));
        }

        const int pieces = 16;
        var side = (tip - hand).Normalized().Orthogonal();
        var line = new Vector2[pieces + 1];
        for (var i = 0; i <= pieces; i++)
        {
            var along = i / (float)pieces;
            var wave = Mathf.Sin(along * 9 + _state!.Tick * 0.5f) * 5 * Mathf.Sin(along * Mathf.Pi);
            line[i] = hand.Lerp(tip, along) + side * wave;
        }

        Vector2[] shown = [.. line.Select(_camera.ToScreen)];
        _overlay.DrawPolyline(shown, Look.Paper, 10 * _camera.Zoom, true);
        _overlay.DrawPolyline(shown, Look.Soot, 7.5f * _camera.Zoom, true);
        _overlay.DrawPolyline(shown, DarkMoss, 5 * _camera.Zoom, true);
        // A short vine has fewer leaves, so that they do not bunch up.
        var apart = Math.Max(3, (int)(pieces * 24 / Math.Max(1, hand.DistanceTo(tip))));
        for (var i = 2; i < pieces; i += apart)
        {
            var leaf = line[i] + side * (i % 2 == 0 ? 5 : -5);
            DrawBlob(leaf, new Vector2(13, 8), side.Angle(), 2, Look.Soot);
            DrawBlob(leaf, new Vector2(10, 5.5f), side.Angle(), 2, Moss);
        }

        DrawBlob(tip, new Vector2(13, 13), 0, 2, Look.Soot);
        DrawBlob(tip, new Vector2(10, 10), 0, 2, Moss);
    }

    private static bool IsOnLadder(in BoxFighter fighter) =>
        fighter is { Kind: FighterKind.Drill, Move: MoveId.UpSpecial, AttackTicks: > 0 };

    /// <summary>The ladder under someone who rides it. Once they stop rising, its lower end follows them up.</summary>
    private void DrawLadder(in BoxFighter fighter)
    {
        if (!fighter.Active || !IsOnLadder(fighter))
            return;

        const int foldTicks = 7;
        const float above = 58;
        const float rungStep = 17;
        var climb = Moves.Of(fighter).Rushes[1];
        var age = Math.Min(fighter.AttackTicks, climb.To) - climb.From + 1;
        var left = Math.Min(1, 1 - (fighter.AttackTicks - climb.To) / (float)foldTicks);
        if (age <= 0 || left <= 0)
            return;

        // It leans the way they climb.
        var up = new Vector2(climb.X * fighter.Facing, climb.Y).Normalized();
        var side = new Vector2(up.Y, -up.X) * 13;
        var top = ToUnits(fighter.Pos) + up * above * left;
        var length = above * left + age * new Vector2(climb.X, climb.Y).Length() * left;
        foreach (var (width, color) in new[] { (9f, Look.Paper), (6.5f, Look.Soot), (4f, new Color("e9a13b")) })
        {
            for (var at = rungStep / 2; at < length; at += rungStep)
                Line(top - up * at - side, top - up * at + side, width * 0.8f, color);
            foreach (var rail in new[] { side, -side })
                Line(top + rail, top + rail - up * length, width, color);
        }

        void Line(Vector2 from, Vector2 to, float width, Color color) =>
            DrawLine(_camera.ToScreen(from), _camera.ToScreen(to), color, width * _camera.Zoom, true);
    }

    /// <summary>The tape of a grab that reaches too far for an arm. It shoots out, and comes back with or without someone.</summary>
    private void DrawTape(in BoxFighter fighter)
    {
        const int hold = 22; // Where the hand with the tape is.
        const int longReach = 70;
        const int outTicks = 3;
        const int backTicks = 7;
        if (!fighter.Active || Moves.Get(MoveId.Grab, fighter.Kind).Grab is not { } usual || usual.X + usual.Width < longReach)
            return;

        var hand = ToUnits(fighter.Pos) + new Vector2(fighter.Facing * hold, 36);
        float length;
        if (fighter.Motion == Motion.Hold && fighter.Partner != Grabs.None && fighter.AttackTicks == 0)
        {
            length = Math.Abs(ToUnits(_state!.Fighters[fighter.Partner].Pos).X - hand.X) - 8;
        }
        else if (fighter.AttackTicks > 0 && Moves.Of(fighter).Grab is { } grab)
        {
            var part = Math.Min(
                (fighter.AttackTicks - grab.From + 1) / (float)outTicks, 1 - (fighter.AttackTicks - grab.To) / (float)backTicks);
            length = (grab.X + grab.Width - hold) * Math.Clamp(part, 0, 1);
        }
        else
        {
            return;
        }

        if (length < 6)
            return;
        var tip = hand + new Vector2(fighter.Facing * length, 0);
        foreach (var (width, color) in new[] { (10f, Look.Paper), (7.5f, Look.Soot), (4.5f, Tape) })
            Line(hand, tip, width, color);
        for (var mark = 8f; mark < length - 3; mark += 8)
            Line(hand + new Vector2(fighter.Facing * mark, 2.2f), hand + new Vector2(fighter.Facing * mark, -0.4f), 1.2f, Look.Soot);
        Line(tip + new Vector2(0, 4), tip + new Vector2(0, -8), 6, Look.Soot);
        Line(tip + new Vector2(0, 3), tip + new Vector2(0, -7), 3, Steel);

        void Line(Vector2 from, Vector2 to, float width, Color color) =>
            _overlay.DrawLine(_camera.ToScreen(from), _camera.ToScreen(to), color, width * _camera.Zoom, true);
    }

    /// <summary>What flies out of the toolbox to both sides. It stays within the reach of the hit.</summary>
    private void DrawTools(in BoxFighter fighter, Color color)
    {
        const int flightTicks = 15;
        if (!fighter.Active || fighter is not { Kind: FighterKind.Drill, Move: MoveId.DownSmash })
            return;
        var hit = Moves.Of(fighter).Hits[0];
        var part = (fighter.AttackTicks - hit.From + 1) / (float)flightTicks;
        if (part is <= 0 or > 1)
            return;

        for (var i = 0; i < 6; i++)
        {
            var side = i % 2 == 0 ? 1 : -1;
            var far = hit.Width * (0.62f + 0.17f * (i / 2)) * (1 - (1 - part) * (1 - part));
            var height = 5 + (14 + 7 * (i / 2)) * 4 * part * (1 - part);
            var at = ToUnits(fighter.Pos) + new Vector2(side * far, height);
            var turn = side * (part * 9 + i);
            var faded = Math.Min(1, (1 - part) * 4);
            DrawBlob(at, new Vector2(21, 9), turn, 3, new Color(Look.Soot, faded));
            DrawBlob(at, new Vector2(17, 5), turn, 3, new Color(Steel, faded));
            DrawBlob(
                at - Vector2.FromAngle(turn) * 5, new Vector2(9, 6.5f), turn, 3,
                new Color(i % 3 == 0 ? color : i % 3 == 1 ? Tape : new Color("cf3b2c"), faded));
        }
    }

    /// <summary>Lightning that runs along the ground to both sides, with a shock wave under it.</summary>
    private void DrawThunder(in BoxFighter fighter)
    {
        const int fadeTicks = 9;
        const int corners = 7;
        if (!fighter.Active || fighter is not { Kind: FighterKind.Bert, Move: MoveId.DownSmash })
            return;
        var hit = Moves.Of(fighter).Hits[0];
        var age = fighter.AttackTicks - hit.From + 1;
        var left = hit.To + fadeTicks - fighter.AttackTicks;
        if (age <= 0 || left <= 0)
            return;

        var far = hit.Width * Math.Min(1, age / 3f);
        var faded = Math.Min(1, left / (float)fadeTicks);
        var feet = ToUnits(fighter.Pos);
        DrawBlob(feet + new Vector2(0, 3), new Vector2(2 * far, 13), 0, 2, new Color(Lightning, 0.35f * faded));
        DrawBlob(feet + new Vector2(0, 2), new Vector2(1.7f * far, 6), 0, 2, new Color(Colors.White, 0.5f * faded));
        foreach (var side in new[] { -1, 1 })
        {
            for (var bolt = 0; bolt < 2; bolt++)
            {
                // It jumps to another shape every other tick.
                var shape = new Vector2[corners];
                for (var i = 0; i < corners; i++)
                {
                    var jump = Mathf.Sin((i + 1) * 12.9f + bolt * 7.3f + side * 3.1f + age / 2 * 5.7f);
                    var height = 9 + bolt * 9 + jump * 8;
                    shape[i] = _camera.ToScreen(feet + new Vector2(side * far * i / (corners - 1), i == corners - 1 ? 1 : height));
                }

                foreach (var (width, color) in new[] { (7f, Look.Soot), (4.5f, Lightning), (1.8f, Colors.White) })
                    _overlay.DrawPolyline(shape, new Color(color, faded), width * _camera.Zoom, true);
            }
        }
    }

    /// <summary>A pencil or a shield glows while the next attack is a strong one, so that everyone can see it coming.</summary>
    private void DrawPreparedGlow(in BoxFighter fighter, FighterSprites sprites)
    {
        if (!fighter.Active || fighter.Bonus == 0 || sprites.SpotOf(fighter, _state!.Tick) is not { } spot)
            return;

        var at = ToUnits(fighter.Pos) + spot;
        var pulse = 0.5f + 0.5f * Mathf.Sin(_state.Tick * 0.22f);
        var (glow, large) = fighter.Kind == FighterKind.Bert ? (Rage, 1.5f) : (Tape, 1);
        DrawBlob(at, Vector2.One * large * (24 + 7 * pulse), 0, 2, new Color(glow, 0.22f * large));
        DrawBlob(at, Vector2.One * large * (14 + 4 * pulse), 0, 2, new Color(glow, 0.45f));
        // A twinkling star with four points.
        foreach (var (size, color) in new[] { (11 + 3 * pulse, glow), (7 + 2 * pulse, Colors.White) })
        {
            for (var i = 0; i < 2; i++)
                DrawBlob(at, new Vector2(size * 2, 3.5f), _state.Tick * 0.03f + i * Mathf.Pi / 2, 1, color);
        }
    }

    private void DrawNail(Vector2 at, int facing)
    {
        void Part(float back, float front, float height, Color color) => DrawBlob(
            at + new Vector2(facing * (back + front) / 2, 0), new Vector2(front - back, height), 0, 5, color);

        DrawBlob(at - new Vector2(facing * 30, 0), new Vector2(50, 3), 0, 2, new Color(Colors.White, 0.35f));
        Part(-16, 16, 11, Look.Paper);
        Part(-14, 14, 7.5f, Look.Soot);
        Part(-13.5f, -9.5f, 11, Look.Soot);
        Part(-12, 12, 3.6f, Steel);
        Part(-12.5f, -10.5f, 8.5f, Steel);
    }

    /// <summary>What a smack just healed, and then how far the bowl is from being ready again.</summary>
    private void DrawRepacking(in BoxFighter fighter, Vector2 at)
    {
        const int shownTicks = 50;
        if (fighter.RepackTicks == 0 || Moves.Get(MoveId.DownSpecial, fighter.Kind).Smack is not { } smack)
            return;

        var since = smack.Cooldown - fighter.RepackTicks;
        if (since < shownTicks)
        {
            var green = new Color(new Color("9be36b"), Math.Min(1, (shownTicks - since) / 15f));
            DrawTagLine($"-{smack.Heal}%", at + new Vector2(0, -32 - since * 0.5f), TagFontSize + 6, green);
            return;
        }

        DrawRing(_overlay, at + new Vector2(0, -37), since / (float)smack.Cooldown, new Color("9be36b"));
    }

    /// <summary>A small ring that fills up until something is ready again.</summary>
    internal static void DrawRing(CanvasItem canvas, Vector2 middle, float part, Color color)
    {
        canvas.DrawCircle(middle, 6.5f, Look.Soot, antialiased: true);
        canvas.DrawArc(middle, 4.5f, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * part, 20, color, 2.5f, true);
    }

    /// <summary>A paper cup with a lid, and a band in the colour of whoever threw it.</summary>
    private void DrawCup(Vector2 at, Vector2 size, float turn, Color color)
    {
        void Part(float bottom, float top, float bottomWidth, float topWidth, Color part)
        {
            Vector2[] corners =
            [
                new(-bottomWidth / 2, bottom), new(bottomWidth / 2, bottom), new(topWidth / 2, top), new(-topWidth / 2, top),
            ];
            _overlay.DrawColoredPolygon(
                [.. corners.Select(corner => _camera.ToScreen(at + (corner * size).Rotated(turn)))], part);
        }

        Part(-0.72f, 0.8f, 0.98f, 1.42f, Look.Paper);
        Part(-0.64f, 0.72f, 0.84f, 1.26f, Look.Soot);
        Part(-0.54f, 0.42f, 0.66f, 0.94f, new Color("f6eeda"));
        Part(-0.3f, 0.2f, 0.72f, 0.88f, color);
        Part(0.42f, 0.62f, 1.08f, 1.0f, new Color("6b3f22"));
    }

    private static bool IsOnGeyser(in BoxFighter fighter) =>
        fighter is { Kind: FighterKind.Anne, Move: MoveId.UpSpecial, AttackTicks: > 0 };

    /// <summary>The jet of coffee under someone who rides it. Its lower end catches up once they stop rising.</summary>
    private void DrawGeyser(in BoxFighter fighter)
    {
        if (!fighter.Active || !IsOnGeyser(fighter))
            return;

        const int fadeTicks = 8;
        const int pieces = 12;
        var hits = Moves.Of(fighter).Hits;
        var age = fighter.AttackTicks - hits[0].From;
        var left = Math.Min(1, (hits[^1].To + fadeTicks - fighter.AttackTicks) / (float)fadeTicks);
        if (age < 0 || left <= 0)
            return;

        var feet = ToUnits(fighter.Pos) + new Vector2(0, 8);
        var length = Math.Min(-hits[^1].Y, 20 + age * 15) * left;
        foreach (var (width, color) in new[] { (21f, Look.Paper), (18f, Coffee), (8f, CoffeeFoam) })
        {
            var shape = new Vector2[2 * pieces + 2];
            for (var i = 0; i <= pieces; i++)
            {
                var part = i / (float)pieces;
                var half = width * (0.55f + 0.45f * part) * (1 + 0.16f * Mathf.Sin(part * 11 - _state!.Tick * 1.3f));
                shape[i] = _camera.ToScreen(feet + new Vector2(half, -part * length));
                shape[^(i + 1)] = _camera.ToScreen(feet + new Vector2(-half, -part * length));
            }

            _overlay.DrawColoredPolygon(shape, new Color(color, 0.92f));
        }
    }

    /// <summary>A small meatball that rolls, with an edge like a sticker.</summary>
    private void DrawMeatball(Vector2 at, Vector2 size, float turn)
    {
        DrawBlob(at, size + new Vector2(7, 7), turn, 2, Look.Paper);
        DrawBlob(at, size + new Vector2(4, 4), turn, 2, Look.Soot);
        DrawBlob(at, size, turn, 2, new Color("6e3a20"));
        DrawBlob(at + new Vector2(-1.5f, 2), size * 0.78f, turn, 2, new Color("96552f"));
        foreach (var (angle, distance, dot) in new[] { (0.4f, 0.26f, 5f), (2.3f, 0.3f, 4f), (4.1f, 0.24f, 5.5f) })
        {
            DrawBlob(
                at + Vector2.FromAngle(turn + angle) * size.X * distance, new Vector2(dot, dot), 0, 2,
                new Color("5a2c17"));
        }
    }

    /// <summary>A pillow in the colour of whoever threw it, with an edge like a sticker.</summary>
    private void DrawPillow(Vector2 at, Vector2 size, float turn, Color color)
    {
        DrawBlob(at, size + new Vector2(7, 7), turn, 5, Look.Paper);
        DrawBlob(at, size + new Vector2(4, 4), turn, 5, Look.Soot);
        DrawBlob(at, size, turn, 5, color.Lerp(Colors.White, 0.25f));
        DrawBlob(at + new Vector2(-1, 2), size * 0.6f, turn, 4, color.Lerp(Colors.White, 0.5f));
    }

    /// <summary>An alarm clock with two bells. It shakes before it goes off.</summary>
    private void DrawClock(Vector2 at, Vector2 size, int ticksLeft, Color color)
    {
        const int warningTicks = 45;
        if (ticksLeft < warningTicks)
            at.X += ticksLeft % 4 < 2 ? 1.5f : -1.5f;
        var face = new Vector2(size.X, size.X) * 0.9f;
        foreach (var side in new[] { -1, 1 })
        {
            DrawBlob(at + new Vector2(side * 7, 9.5f), new Vector2(13, 11), side * -0.6f, 2, Look.Soot);
            DrawBlob(at + new Vector2(side * 7, 9.5f), new Vector2(9, 7), side * -0.6f, 2, color);
            DrawBlob(at + new Vector2(side * 7, -11), new Vector2(6, 6), 0, 2, Look.Soot);
        }

        DrawBlob(at, face + new Vector2(6, 6), 0, 2, Look.Paper);
        DrawBlob(at, face + new Vector2(3, 3), 0, 2, Look.Soot);
        DrawBlob(at, face, 0, 2, color);
        DrawBlob(at, face * 0.72f, 0, 2, ticksLeft < warningTicks && ticksLeft % 8 < 4 ? new Color("ff5b52") : Colors.White);
        foreach (var (angle, length) in new[] { (ticksLeft * 0.12f, 6.5f), (ticksLeft * 0.02f, 4.5f) })
        {
            _overlay.DrawLine(
                _camera.ToScreen(at), _camera.ToScreen(at + Vector2.FromAngle(angle) * length), Look.Soot,
                2.2f * _camera.Zoom, true);
        }
    }

    /// <summary>A filled round shape: a power of 2 makes an ellipse, and the higher it is, the squarer.</summary>
    private void DrawBlob(Vector2 at, Vector2 size, float turn, float power, Color color)
    {
        var shape = new Vector2[28];
        for (var i = 0; i < shape.Length; i++)
        {
            var ray = Vector2.FromAngle(i * Mathf.Tau / shape.Length);
            var corner = new Vector2(
                Math.Sign(ray.X) * Mathf.Pow(Math.Abs(ray.X), 2 / power) * size.X / 2,
                Math.Sign(ray.Y) * Mathf.Pow(Math.Abs(ray.Y), 2 / power) * size.Y / 2);
            shape[i] = _camera.ToScreen(at + corner.Rotated(turn));
        }

        _overlay.DrawColoredPolygon(shape, color);
    }

    private void DrawHitArea(in BoxFighter fighter, HitArea hit)
    {
        if (!ShowsHitAreas || fighter.AttackTicks < hit.From || fighter.AttackTicks > hit.To)
            return;

        var feet = ToUnits(fighter.Pos);
        var left = fighter.Facing > 0 ? feet.X + hit.X : feet.X - hit.X - hit.Width;
        var area = Area(left, feet.Y + hit.Y, hit.Width, hit.Height);
        _overlay.DrawRect(area, AttackFill);
        _overlay.DrawRect(area.Grow(-1), AttackEdge, filled: false, width: 2);
    }

    /// <summary>A crescent along the far side of a hit area, which appears as it hits and then thins out.</summary>
    private void DrawSwoosh(in BoxFighter fighter, HitArea hit)
    {
        const int pieces = 12;
        const int fadeTicks = 5;
        var age = fighter.AttackTicks - hit.From;
        var left = hit.To + fadeTicks - fighter.AttackTicks;
        if (age < 0 || left <= 0)
            return;

        var middle = new Vector2(0, Bodies.Get(fighter.Kind).Height / 2f);
        var centre = new Vector2(hit.X + hit.Width / 2f, hit.Y + hit.Height / 2f);
        var towards = centre - middle;
        var isAround = towards.Length() < 12; // A hit area on all sides gets a whole ring.
        var heading = isAround ? 0 : towards.Angle();
        var direction = Vector2.FromAngle(heading);
        var reach = isAround
            ? hit.Width / 2f
            : towards.Length() + Math.Abs(direction.X) * hit.Width / 2 + Math.Abs(direction.Y) * hit.Height / 2;
        var half = isAround ? Mathf.Pi : 0.75f;
        var fade = Math.Min(1, left / (float)fadeTicks);

        // It sweeps clockwise, from thin to thick, in the first two ticks.
        var swept = Math.Min(1, (age + 1) / 2f);
        var feet = ToUnits(fighter.Pos);
        var facing = fighter.Facing;
        var shape = new Vector2[2 * pieces + 1];
        for (var i = 0; i <= pieces; i++)
        {
            var part = i / (float)pieces;
            var ray = Vector2.FromAngle(heading + half - 2 * half * part * swept);
            var thickness = 3 + 17 * part * fade;
            Vector2 Place(float distance)
            {
                var place = middle + ray * distance;
                return _camera.ToScreen(feet + new Vector2(place.X * facing, place.Y));
            }

            shape[i] = Place(reach);
            if (i > 0)
                shape[2 * pieces + 1 - i] = Place(reach - thickness);
        }

        _overlay.DrawColoredPolygon(shape, new Color(Colors.White, 0.8f * fade));
    }

    /// <summary>The name, with a small arrow down to the fighter.</summary>
    private void DrawTag(int player)
    {
        if (_tagRise[player] is not { } rise)
            return;

        ref readonly var fighter = ref _state!.Fighters[player];
        var head = _camera.ToScreen(OverHead(fighter));
        _overlay.DrawColoredPolygon([head, head + new Vector2(-6, -7), head + new Vector2(6, -7)], ColorOf(player));

        head.Y -= rise;
        DrawTagLine(_seats[player].Name, head + new Vector2(0, -12), TagFontSize, Colors.White);
        DrawRepacking(fighter, head);
        _gnome.DrawOver(_state, fighter, head);
    }

    /// <summary>In a large match, moves names up that would cover each other. Your own stays where it is.</summary>
    private void PlaceTags(MatchState state, int localPlayer)
    {
        _localPlayer = localPlayer;
        Span<System.Numerics.Vector2?> places = stackalloc System.Numerics.Vector2?[state.PlayerCount];
        Span<float> widths = stackalloc float[state.PlayerCount];
        Span<int> rows = stackalloc int[state.PlayerCount];
        for (var player = 0; player < state.PlayerCount; player++)
        {
            if (!state.Fighters[player].Active || _bubbles.IsShown(player))
                continue;

            var head = _camera.ToSteadyScreen(OverHead(state.Fighters[player]));
            places[player] = new System.Numerics.Vector2(head.X, head.Y);
            widths[player] = Look.PlainBold.GetStringSize(_seats[player].Name, fontSize: TagFontSize).X + TagGap;
        }

        if (state.PlayerCount > MostPlainTags)
            NameRows.Choose(places, widths, localPlayer, rows);
        for (var player = 0; player < state.PlayerCount; player++)
        {
            var rise = rows[player] * NameRows.RowHeight;
            _tagRise[player] = places[player] is null ? null : Mathf.Lerp(_tagRise[player] ?? rise, rise, TagGlide);
        }
    }

    private static Vector2 OverHead(in BoxFighter fighter) =>
        ToUnits(fighter.Pos) + new Vector2(0, Bodies.Get(fighter.Kind).Height * 1.1f);

    private void DrawTagLine(string text, Vector2 baselineCentre, int size, Color color)
    {
        var width = Look.PlainBold.GetStringSize(text, fontSize: size).X;
        var start = baselineCentre - new Vector2(width / 2, 0);
        _overlay.DrawStringOutline(Look.PlainBold, start, text, fontSize: size, size: 5, modulate: Look.Soot);
        _overlay.DrawString(Look.PlainBold, start, text, fontSize: size, modulate: color);
    }

    private Color ColorOf(int player) => Look.ColorOf(_seats[player].Color);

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
