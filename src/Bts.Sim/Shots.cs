namespace Bts.Sim;

/// <summary>Something that a move threw or dropped. The slot says whose it is.</summary>
public struct Shot
{
    /// <summary>The move it came from, or None if the slot is free.</summary>
    public MoveId Move;

    /// <summary>Whose version of the move.</summary>
    public FighterKind Kind;

    /// <summary>The middle of its lower edge.</summary>
    public FixVec2 Pos;
    public FixVec2 Vel;
    public sbyte Facing;

    /// <summary>Since it was let go, or since it spilled.</summary>
    public int Ticks;

    /// <summary>Whom it has hit, one bit per player.</summary>
    public byte HitMask;

    /// <summary>Whether it is a puddle by now.</summary>
    public bool Spilled;
}

/// <summary>Everything that flies or lies around during a match.</summary>
public static class Shots
{
    public const int PerPlayer = 2;

    /// <summary>A dropped object cannot be set off by a touch before this, so that it is never a close attack.</summary>
    public const int ArmTicks = 25;

    /// <summary>How high above the ground a puddle still burns.</summary>
    public const int PuddleHeight = 10;

    public static int OwnerOf(int slot) => slot / PerPlayer;

    /// <summary>Whether something that the player threw has spilled and not dried up yet.</summary>
    public static bool HasPuddle(MatchState state, int player)
    {
        for (int i = player * PerPlayer; i < (player + 1) * PerPlayer; i++)
        {
            if (state.Shots[i].Spilled) return true;
        }
        return false;
    }

    /// <summary>How much the puddles of others slow a player on the ground, in percent. Only the worst one counts.</summary>
    internal static int SlowFor(MatchState state, int player)
    {
        int slow = 0;
        for (int i = 0; i < state.PlayerCount * PerPlayer; i++)
        {
            ref readonly Shot shot = ref state.Shots[i];
            if (!shot.Spilled || OwnerOf(i) == player) continue;
            int percent = Moves.Of(shot).Puddle!.Slow;
            if (percent > slow && Touches(shot, state.Fighters[player], out _)) slow = percent;
        }
        return slow;
    }

    /// <summary>Whether it is going off right now.</summary>
    public static bool IsBursting(in Shot shot) =>
        shot.Move != MoveId.None && Moves.Of(shot) is { Burst: not null } data && shot.Ticks > data.Life;

    /// <summary>Moves everything on, and then adds what the fighters let go of in this tick.</summary>
    internal static void Step(MatchState state)
    {
        for (int i = 0; i < state.Shots.Length; i++)
        {
            ref Shot shot = ref state.Shots[i];
            if (shot.Move != MoveId.None) Advance(state, i, ref shot);
        }

        for (int i = 0; i < state.PlayerCount; i++)
        {
            ref readonly BoxFighter fighter = ref state.Fighters[i];
            if (!fighter.Active || fighter.AttackTicks == 0 || fighter.FreezeTicks > 0) continue;
            if (Moves.Of(fighter).Shot is { } data && data.At == fighter.AttackTicks) Add(state, i, data);
        }
    }

    private static void Advance(MatchState state, int slot, ref Shot shot)
    {
        ShotData data = Moves.Of(shot);
        shot.Ticks++;
        if (shot.Spilled)
        {
            Puddle puddle = data.Puddle!;
            if (shot.Ticks > puddle.Life) shot = default;
            else if (shot.Ticks % puddle.Every == 0) shot.HitMask = 0;
            return;
        }
        if (data.Burst is { } burst && shot.Ticks > data.Life)
        {
            if (shot.Ticks == data.Life + 1) state.Fighters[OwnerOf(slot)].BurstTick = state.Tick;
            if (shot.Ticks > data.Life + burst.Ticks) shot = default;
            return;
        }
        if (shot.Ticks > data.Life)
        {
            shot = default;
            return;
        }

        if (data.Return > 0)
        {
            ref readonly BoxFighter owner = ref state.Fighters[OwnerOf(slot)];
            if (!owner.Active || owner.FallTick == state.Tick)
            {
                shot = default;
                return;
            }
            if (shot.Ticks >= data.Return)
            {
                FlyBack(ref shot, data, owner);
                return;
            }
        }

        FixVec2 old = shot.Pos;
        shot.Vel = shot.Vel with { Y = shot.Vel.Y - Fix.Ratio(data.Gravity, 100) };
        shot.Pos += shot.Vel;
        if (shot.Vel.Y > default(Fix)) return;

        bool found = false;
        Fix highest = default;
        // What bursts, bounces or spills uses every surface. Anything else flies past platforms and ends at the floor.
        bool usesAll = data.Burst is not null || data.Bounce > 0 || data.Puddle is not null;
        Surface ground = default;
        Surface[] surfaces = state.Stage.Surfaces;
        foreach (ref readonly Surface surface in surfaces.AsSpan(0, usesAll ? surfaces.Length : 1))
        {
            Fix height = Fix.FromInt(surface.Y);
            if (old.Y < height || shot.Pos.Y > height || !surface.IsUnder(shot.Pos.X)) continue;
            if (found && height <= highest) continue;
            highest = height;
            ground = surface;
            found = true;
        }
        if (!found) return;

        if (data.Bounce > 0)
        {
            shot.Pos = shot.Pos with { Y = highest };
            shot.Vel = shot.Vel with { Y = Fix.FromInt(data.Bounce) };
            return;
        }
        if (data.Puddle is { } spill)
        {
            // All of it lies on the surface, however close to the edge it landed.
            Fix middle = Fix.FromInt(ground.X), room = Fix.FromInt(ground.HalfWidth) - Fix.Ratio(spill.Width, 2);
            shot.Pos = new FixVec2(Fix.Clamp(shot.Pos.X, middle - room, middle + room), highest);
            shot.Vel = default;
            shot.Ticks = 0;
            shot.Spilled = true;
            state.Fighters[OwnerOf(slot)].BurstTick = state.Tick;
            return;
        }
        if (data.Burst is null)
        {
            shot = default;
            return;
        }
        shot.Pos = shot.Pos with { Y = highest };
        shot.Vel = default;
    }

    /// <summary>Heads for the height at which it was let go, wherever its owner is now. Once there, it is caught.</summary>
    private static void FlyBack(ref Shot shot, ShotData data, in BoxFighter owner)
    {
        if (shot.Ticks == data.Return) shot.HitMask = 0;
        Fix speed = Fix.FromInt(data.Speed);
        Fix across = owner.Pos.X - shot.Pos.X, up = owner.Pos.Y + Fix.FromInt(data.Y) - shot.Pos.Y;
        if (Fix.Abs(across) <= speed && Fix.Abs(up) <= speed)
        {
            shot = default;
            return;
        }
        if (across != default(Fix)) shot.Facing = (sbyte)(across > default(Fix) ? 1 : -1);
        shot.Vel = new FixVec2(Fix.Clamp(across, -speed, speed), Fix.Clamp(up, -speed, speed));
        shot.Pos += shot.Vel;
    }

    /// <summary>
    /// Each fighter can have one of each kind. Until it is gone, the move does nothing, but a puddle makes way.
    /// </summary>
    private static void Add(MatchState state, int player, ShotData data)
    {
        ref readonly BoxFighter fighter = ref state.Fighters[player];
        int free = -1;
        for (int i = player * PerPlayer; i < (player + 1) * PerPlayer; i++)
        {
            if (state.Shots[i].Spilled && state.Shots[i].Move == fighter.Move) state.Shots[i] = default;
            if (state.Shots[i].Move == fighter.Move) return;
            if (state.Shots[i].Move == MoveId.None) free = i;
        }
        if (free < 0) return;

        state.Shots[free] = new Shot
        {
            Move = fighter.Move,
            Kind = fighter.Kind,
            Pos = fighter.Pos + new FixVec2(Fix.FromInt(fighter.Facing * data.X), Fix.FromInt(data.Y)),
            Vel = new FixVec2(Fix.FromInt(fighter.Facing * data.Speed), Fix.FromInt(data.Up)),
            Facing = fighter.Facing,
        };
    }

    /// <summary>Whether the shot touches the target this tick, and whether that is only their shield.</summary>
    internal static bool Touches(in Shot shot, in BoxFighter target, out bool isBlocked)
    {
        ShotData data = Moves.Of(shot);
        int width = data.Width, height = data.Height;
        Fix bottom = shot.Pos.Y;
        if (shot.Spilled)
        {
            isBlocked = false;
            if (!target.Grounded) return false;
            width = data.Puddle!.Width;
            height = PuddleHeight;
        }
        if (data.Burst is { } burst && shot.Ticks > data.Life)
        {
            bottom -= Fix.FromInt((burst.Height - height) / 2);
            width = burst.Width;
            height = burst.Height;
        }
        Fix half = Fix.Ratio(width, 2);
        Fix across = target.Pos.X - shot.Pos.X;
        Fix above = target.Pos.Y - bottom;

        Body body = Bodies.Get(target.Kind);
        isBlocked = false;
        if (target.Motion == Motion.Shield)
        {
            Fix middle = above + Fix.FromInt(body.Height / 2);
            Fix radius = Fix.FromInt(Combat.ShieldRadius(target));
            Fix x = across - Fix.Clamp(across, -half, half);
            Fix y = middle - Fix.Clamp(middle, default, Fix.FromInt(height));
            isBlocked = x * x + y * y < radius * radius;
            if (isBlocked) return true;
        }

        return Fix.Abs(across) < half + Fix.FromInt(body.Width / 2)
            && above < Fix.FromInt(height)
            && above + Fix.FromInt(Movement.HeightOf(target)) > default(Fix);
    }

    /// <summary>The side a hit sends the target to: where the shot flies, or away from something that bursts.</summary>
    internal static int SideOf(in Shot shot, in BoxFighter target)
    {
        if (!IsBursting(shot) || target.Pos.X == shot.Pos.X) return shot.Facing;
        return target.Pos.X > shot.Pos.X ? 1 : -1;
    }
}
