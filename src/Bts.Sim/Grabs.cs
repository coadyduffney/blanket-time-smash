namespace Bts.Sim;

/// <summary>Catching someone, holding them, and how it ends: with a throw, or when they get free.</summary>
public static class Grabs
{
    public const int None = -1;

    /// <summary>How long a hold lasts at no damage. Every percent adds a tick.</summary>
    public const int HoldTicks = 70;

    /// <summary>What every press of a button or flick of the stick takes off that.</summary>
    public const int StrugglePower = 6;

    /// <summary>How long a holder who loses their grip stumbles.</summary>
    public const int ReleaseTicks = 20;
    private const int FreeStunTicks = 12;
    private const int PummelFreeze = 4;

    /// <summary>How far whoever was caught further away is pulled in each tick.</summary>
    private const int ReelSpeed = 24;

    /// <summary>What a holder can do: hit, or throw the way the stick is pushed.</summary>
    internal static void ControlHold(ref BoxFighter fighter, int x, int y, int tick)
    {
        if (fighter.AttackTicks > 0) return;
        if (fighter.Partner == None)
        {
            Movement.SetMotion(ref fighter, Motion.Stand);
            return;
        }

        // A stick held since before the catch is how the fighter got here, not a choice of throw.
        bool isNewX = fighter.TiltX != 0 && Math.Abs(fighter.TiltX) < fighter.MotionTicks;
        bool isNewY = fighter.TiltY != 0 && Math.Abs(fighter.TiltY) < fighter.MotionTicks;
        MoveId move = MoveId.None;
        if (isNewY && (!isNewX || Math.Abs(y) >= Math.Abs(x)))
            move = y > 0 ? MoveId.UpThrow : MoveId.DownThrow;
        else if (isNewX)
            move = Math.Sign(x) == fighter.Facing ? MoveId.ForwardThrow : MoveId.BackThrow;
        else if (fighter.AttackBuffer > 0 || fighter.GrabBuffer > 0)
            move = MoveId.Pummel;
        if (move == MoveId.None) return;

        ClearBuffers(ref fighter);
        Combat.Start(ref fighter, move, tick);
    }

    /// <summary>Everything new that someone who is held presses gets them free a little sooner.</summary>
    internal static void Struggle(ref BoxFighter fighter)
    {
        fighter.HeldTicks--;
        int presses = 0;
        if (fighter.JumpBuffer > 0) presses++;
        if (fighter.AttackBuffer > 0) presses++;
        if (fighter.ShieldBuffer > 0) presses++;
        if (fighter.SmashBuffer > 0) presses++;
        if (fighter.GrabBuffer > 0) presses++;
        if (fighter.SpecialBuffer > 0) presses++;
        if (Math.Abs(fighter.TiltX) == 1) presses++;
        if (Math.Abs(fighter.TiltY) == 1) presses++;
        fighter.HeldTicks -= presses * StrugglePower;
        ClearBuffers(ref fighter);
    }

    private static void ClearBuffers(ref BoxFighter fighter)
    {
        fighter.JumpBuffer = fighter.AttackBuffer = fighter.ShieldBuffer = 0;
        fighter.SmashBuffer = fighter.GrabBuffer = fighter.SpecialBuffer = 0;
    }

    /// <summary>Call this once everyone has moved and every hit has landed.</summary>
    internal static void Resolve(MatchState state)
    {
        EndBrokenHolds(state);
        for (int i = 0; i < state.PlayerCount; i++)
        {
            if (state.Fighters[i].Motion == Motion.Hold && state.Fighters[i].Partner != None) Hold(state, i);
        }
        Catch(state);
    }

    /// <summary>A hold ends when either side is hit, falls or leaves.</summary>
    private static void EndBrokenHolds(MatchState state)
    {
        for (int i = 0; i < state.PlayerCount; i++)
        {
            ref BoxFighter fighter = ref state.Fighters[i];
            if (fighter.Partner == None) continue;

            ref readonly BoxFighter partner = ref state.Fighters[fighter.Partner];
            bool isIntact = fighter.Active && partner.Active && partner.Partner == i
                && (fighter.Motion == Motion.Hold && partner.Motion == Motion.Held
                    || fighter.Motion == Motion.Held && partner.Motion == Motion.Hold);
            if (isIntact) continue;

            fighter.Partner = None;
            if (fighter.Motion == Motion.Held) GetFree(ref fighter);
        }
    }

    private static void Hold(MatchState state, int slot)
    {
        ref BoxFighter holder = ref state.Fighters[slot];
        ref BoxFighter held = ref state.Fighters[holder.Partner];
        Move move = Moves.Of(holder);
        int distance = Bodies.Get(holder.Kind).HoldDistance;
        bool isActing = holder.AttackTicks > 0 && holder.FreezeTicks == 0 && holder.HitMask == 0;

        // Over the first part of a throw, the one who is held is carried to where it lets go of them.
        int x = distance, y = 0;
        Fix part = default;
        if (move.Throw is { } carried)
        {
            x = carried.X;
            y = carried.Y;
            part = Fix.Ratio(Math.Min(holder.AttackTicks, carried.At), carried.At);
        }
        Fix ahead = Fix.FromInt(distance) + Fix.FromInt(x - distance) * part;
        Fix there = holder.Facing < 0 ? holder.Pos.X - ahead : holder.Pos.X + ahead;
        Fix step = Fix.FromInt(ReelSpeed);
        held.Pos = new FixVec2(
            held.Pos.X + Fix.Clamp(there - held.Pos.X, -step, step), holder.Pos.Y + Fix.FromInt(y) * part);
        held.Vel = default;

        if (isActing && move.Pummel is { } pummel && holder.AttackTicks == pummel.At)
        {
            holder.HitMask = (byte)(1 << holder.Partner);
            held.Damage += pummel.Damage;
            held.HitDamage = pummel.Damage;
            held.HitTick = state.Tick;
            held.HitBy = (sbyte)slot;
            held.HitPower = 0;
            holder.FreezeTicks = held.FreezeTicks = PummelFreeze;
        }
        else if (isActing && move.Throw is { } thrown && holder.AttackTicks == thrown.At)
        {
            held.Damage += thrown.Damage;
            held.HitDamage = thrown.Damage;
            Fix speed = Fix.FromInt(thrown.Knockback) + Fix.Ratio(thrown.Growth * held.Damage, 100);
            held.HitTick = state.Tick;
            held.HitBy = (sbyte)slot;
            Combat.Launch(ref held, speed, thrown.Angle, holder.Facing);
            Combat.Stun(ref held);
            holder.FreezeTicks = held.FreezeTicks = Combat.FreezeFor(thrown.Damage, speed);
            holder.Partner = held.Partner = None;
        }
        else if (held.HeldTicks <= 0 && move.Throw is null)
        {
            holder.Partner = held.Partner = None;
            GetFree(ref held);
            LoseGrip(ref holder);
        }
    }

    private static void GetFree(ref BoxFighter fighter)
    {
        Movement.LeaveGround(ref fighter);
        fighter.Vel = new FixVec2(Fix.FromInt(-fighter.Facing * 4), Fix.FromInt(6));
        fighter.HitstunTicks = FreeStunTicks;
        fighter.HitPower = 0;
    }

    private static void LoseGrip(ref BoxFighter fighter)
    {
        Combat.Stop(ref fighter);
        Movement.SetMotion(ref fighter, Motion.Release);
        fighter.Vel = fighter.Vel with { X = Fix.FromInt(-fighter.Facing * 5) };
    }

    private static void Catch(MatchState state)
    {
        // Everyone reaches out before anyone is caught, so that two who reach for each other are treated alike.
        Span<int> reached = stackalloc int[BoxRules.MaxPlayers];
        for (int i = 0; i < state.PlayerCount; i++) reached[i] = FindTarget(state, i);

        for (int i = 0; i < state.PlayerCount; i++)
        {
            int t = reached[i];
            if (t == None) continue;

            ref BoxFighter holder = ref state.Fighters[i];
            ref BoxFighter target = ref state.Fighters[t];
            if (reached[t] == i)
            {
                reached[t] = None;
                LoseGrip(ref holder);
                LoseGrip(ref target);
                continue;
            }
            if (holder.Partner != None || target.Partner != None) continue;

            reached[t] = None; // Whoever is caught catches nobody.
            Combat.Stop(ref holder);
            Movement.SetMotion(ref holder, Motion.Hold);
            holder.Partner = (sbyte)t;
            holder.GrabTick = state.Tick;
            ClearBuffers(ref holder);

            Combat.Stop(ref target);
            Movement.LeaveGround(ref target);
            Movement.SetMotion(ref target, Motion.Held);
            target.Partner = (sbyte)i;
            target.Facing = (sbyte)-holder.Facing;
            target.Vel = default;
            target.ShieldStun = 0;
            target.TechTicks = target.TechLockout = 0;
            target.HeldTicks = HoldTicks + target.Damage;
            ClearBuffers(ref target);
        }
    }

    /// <summary>The nearest fighter that a grab reaches this tick. A shield is no help against it.</summary>
    private static int FindTarget(MatchState state, int slot)
    {
        ref readonly BoxFighter grabber = ref state.Fighters[slot];
        if (!grabber.Active || grabber.AttackTicks == 0 || grabber.FreezeTicks > 0 || !grabber.Grounded
            || Moves.Of(grabber).Grab is not { } area
            || grabber.AttackTicks < area.From || grabber.AttackTicks > area.To)
            return None;

        int nearest = None;
        Fix least = default;
        for (int t = 0; t < state.PlayerCount; t++)
        {
            ref readonly BoxFighter target = ref state.Fighters[t];
            // Nobody can be caught while stunned, or a throw could lead to the next catch for ever.
            if (t == slot || !target.Active || target.Partner != None || target.HitstunTicks > 0
                || target.Motion == Motion.Down || Movement.IsOnLedge(target) || Movement.IsInvulnerable(target)
                || !Combat.Overlaps(grabber, target, area.X, area.Y, area.Width, area.Height))
                continue;

            Fix distance = Fix.Abs(target.Pos.X - grabber.Pos.X);
            if (nearest != None && distance >= least) continue;
            nearest = t;
            least = distance;
        }
        return nearest;
    }
}
