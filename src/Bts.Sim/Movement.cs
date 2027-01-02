namespace Bts.Sim;

/// <summary>What a fighter is doing with their body. An attack runs beside it, on the ground or in the air.</summary>
public enum Motion : byte
{
    Stand,
    Walk,
    Dash,
    Run,
    Skid,
    Crouch,
    JumpSquat,
    Landing,

    /// <summary>Landing in the middle of an attack.</summary>
    AttackLanding,
    HeavyLanding,
    Shield,
    ShieldDrop,

    /// <summary>A roll on the ground.</summary>
    Roll,

    /// <summary>Dodging on the spot.</summary>
    SpotDodge,

    /// <summary>Thrown up by a broken shield, and then dizzy.</summary>
    Broken,

    /// <summary>Holding someone.</summary>
    Hold,

    /// <summary>Being held by someone, who decides where this fighter is.</summary>
    Held,

    /// <summary>Stumbling after losing hold of someone.</summary>
    Release,

    /// <summary>On the platform that brings back whoever lost a life.</summary>
    Return,
    Air,
    AirDodge,

    /// <summary>Falling after an air dodge, able to drift but not to act until landing or grabbing a ledge.</summary>
    Helpless,
    LedgeHang,
    LedgeClimb,
    LedgeRoll,
    LedgeAttack,

    /// <summary>Flying after a strong hit, and then falling until they do something or land.</summary>
    Tumble,

    /// <summary>Lying on the floor after landing from a tumble.</summary>
    Down,

    /// <summary>Springing up at once, because shield was pressed just before landing.</summary>
    Tech,
    TechRoll,

    /// <summary>Getting up from the floor, on the spot or with a roll.</summary>
    GetUp,
    GetUpRoll,
    GetUpAttack,
}

/// <summary>How fighters get around. Everything here treats left and right as exact mirrors.</summary>
public static class Movement
{

    private static Fix HalfWidth(in BoxFighter fighter) => Fix.FromInt(Bodies.Get(fighter.Kind).Width / 2);

    /// <summary>Whether attacks pass through the fighter.</summary>
    public static bool IsInvulnerable(in BoxFighter fighter) => fighter.SafeTicks > 0 || fighter.Motion switch
    {
        Motion.Return => true,
        Motion.AirDodge => fighter.MotionTicks is >= MovementRules.AirDodgeSafeFrom and <= MovementRules.AirDodgeSafeTo,
        Motion.Roll => fighter.MotionTicks is >= MovementRules.RollSafeFrom and <= MovementRules.RollSafeTo,
        Motion.SpotDodge => fighter.MotionTicks is >= MovementRules.SpotDodgeSafeFrom and <= MovementRules.SpotDodgeSafeTo,
        Motion.Broken => !fighter.Grounded,
        // Only the first grab since touching the ground, so that nobody can stay safe by grabbing again and again.
        Motion.LedgeHang => fighter.LedgeGrabs == 1 && fighter.MotionTicks <= MovementRules.HangSafeTicks,
        Motion.LedgeClimb or Motion.LedgeRoll or Motion.LedgeAttack => true,
        _ => Knockdown.IsSafe(fighter),
    };

    public static int HeightOf(in BoxFighter fighter) => fighter.Motion switch
    {
        Motion.Crouch => Bodies.Get(fighter.Kind).CrouchHeight,
        Motion.Down => Knockdown.LyingHeight(fighter.Kind),
        _ => Bodies.Get(fighter.Kind).Height,
    };

    /// <summary>Notes what the player does, even while the fighter cannot react to it.</summary>
    internal static void ReadInput(ref BoxFighter fighter, InputFrame input)
    {
        ReadButton(input, Buttons.Jump, ref fighter.JumpHeld, ref fighter.JumpBuffer);
        ReadButton(input, Buttons.Attack, ref fighter.AttackHeld, ref fighter.AttackBuffer);
        bool heldShield = fighter.ShieldHeld;
        ReadButton(input, Buttons.Shield, ref fighter.ShieldHeld, ref fighter.ShieldBuffer);
        fighter.ShieldAge = fighter.ShieldHeld && !heldShield
            ? 0 : Math.Min(fighter.ShieldAge + 1, MovementRules.ShieldAgeMax);
        Knockdown.ReadShield(ref fighter);
        ReadButton(input, Buttons.Smash, ref fighter.SmashHeld, ref fighter.SmashBuffer);
        ReadButton(input, Buttons.Grab, ref fighter.GrabHeld, ref fighter.GrabBuffer);
        ReadButton(input, Buttons.Special, ref fighter.SpecialHeld, ref fighter.SpecialBuffer);
        fighter.TiltX = NextTilt(fighter.TiltX, input.StickX);
        fighter.TiltY = NextTilt(fighter.TiltY, input.StickY);
        if (!CanTurnInAir(fighter)) fighter.AirSide = 0;
        else if (fighter.TiltX != 0) fighter.AirSide = (sbyte)Math.Sign(fighter.TiltX);
    }

    /// <summary>
    /// Whether pushing the stick turns the next special. Just after letting go of a ledge it does not, because
    /// pushing away is how to let go, and the way back is towards the stage.
    /// </summary>
    private static bool CanTurnInAir(in BoxFighter fighter) =>
        (!fighter.Grounded || fighter.Motion == Motion.JumpSquat)
        && fighter.Motion != Motion.Return && !IsOnLedge(fighter)
        && fighter.LedgeCooldown == 0 && fighter.HitstunTicks == 0;

    private static void ReadButton(InputFrame input, Buttons button, ref bool held, ref int buffer)
    {
        bool down = (input.Buttons & button) != 0;
        if (down && !held) buffer = MovementRules.BufferTicks;
        held = down;
    }

    /// <summary>Counts how long the stick has been on one side: up from 1 for plus, down from -1 for minus.</summary>
    private static int NextTilt(int tilt, int stick)
    {
        int side = Math.Abs(stick) >= MovementRules.TiltZone ? Math.Sign(stick) : 0;
        if (side == 0 || Math.Sign(tilt) != side) return side;
        return side * Math.Min(Math.Abs(tilt) + 1, MovementRules.HangMaxTicks);
    }

    /// <summary>Advances one fighter who is not frozen. Call <see cref="ReadInput"/> first.</summary>
    internal static void Step(MatchState state, int slot, InputFrame input)
    {
        ref BoxFighter fighter = ref state.Fighters[slot];
        int x = Math.Clamp((int)input.StickX, -BoxRules.StickRange, BoxRules.StickRange);
        int y = Math.Clamp((int)input.StickY, -BoxRules.StickRange, BoxRules.StickRange);

        fighter.MotionTicks++;
        if (fighter.SafeTicks > 0) fighter.SafeTicks--;
        if (fighter.RepackTicks > 0) fighter.RepackTicks--;
        if (fighter.CounterTicks > 0) fighter.CounterTicks--;
        if (fighter.BoostTicks > 0) fighter.BoostTicks--;
        if (fighter.LedgeCooldown > 0) fighter.LedgeCooldown--;
        Combat.Advance(state.Stage, ref fighter);
        if (fighter.Motion is not (Motion.Shield or Motion.Broken))
            fighter.ShieldHealth = Math.Min(BoxRules.ShieldMax, fighter.ShieldHealth + BoxRules.ShieldRegrowth);

        if (fighter.HitstunTicks > 0)
        {
            fighter.HitstunTicks--;
            if (fighter.Grounded) Slow(ref fighter, MovementRules.Friction);
        }
        else
        {
            Control(ref fighter, x, y, state.Tick);
        }

        CountDown(ref fighter.JumpBuffer);
        CountDown(ref fighter.AttackBuffer);
        CountDown(ref fighter.ShieldBuffer);
        CountDown(ref fighter.SmashBuffer);
        CountDown(ref fighter.GrabBuffer);
        CountDown(ref fighter.SpecialBuffer);

        if (IsOnLedge(fighter)) MoveAtLedge(state.Stage, ref fighter);
        else if (fighter.Motion is not (Motion.Held or Motion.Return)) Move(state, slot);
    }

    private static void Control(ref BoxFighter fighter, int x, int y, int tick)
    {
        switch (fighter.Motion)
        {
            case Motion.JumpSquat:
                if (fighter.MotionTicks >= MovementRules.JumpSquatTicks) TakeOff(ref fighter, x, y, tick);
                break;
            case Motion.Air or Motion.Helpless:
                ControlInAir(ref fighter, x, y, tick);
                break;
            case Motion.Tumble:
                Knockdown.Tumble(ref fighter, x, y, tick);
                break;
            case Motion.Down or Motion.Tech or Motion.TechRoll or Motion.GetUp or Motion.GetUpRoll
                or Motion.GetUpAttack:
                Knockdown.Control(ref fighter, x, y, tick);
                break;
            case Motion.AirDodge:
                Glide(ref fighter);
                break;
            case Motion.LedgeHang:
                ControlAtLedge(ref fighter, tick);
                break;
            case Motion.LedgeClimb or Motion.LedgeRoll or Motion.LedgeAttack:
                break;
            case Motion.Shield:
                ControlShield(ref fighter, x, y, tick);
                break;
            case Motion.Roll or Motion.SpotDodge:
                DodgeOnGround(ref fighter);
                break;
            case Motion.Hold:
                Slow(ref fighter, MovementRules.Friction);
                Grabs.ControlHold(ref fighter, x, y, tick);
                break;
            case Motion.Return:
                ControlReturn(ref fighter);
                break;
            case Motion.Held:
                Grabs.Struggle(ref fighter);
                break;
            case Motion.Broken:
                if (!fighter.Grounded) break;
                Slow(ref fighter, MovementRules.Friction);
                if (fighter.MotionTicks >= BoxRules.BrokenTicks) SetMotion(ref fighter, Motion.Stand);
                break;
            default:
                ControlOnGround(ref fighter, x, y, tick);
                break;
        }
    }

    private static void ControlOnGround(ref BoxFighter fighter, int x, int y, int tick)
    {
        if (fighter.Motion == Motion.ShieldDrop && fighter.JumpBuffer > 0) SetMotion(ref fighter, Motion.Stand);

        int landing = fighter.Motion switch
        {
            Motion.Landing => MovementRules.LandingTicks,
            Motion.AttackLanding => fighter.LandingLag,
            Motion.HeavyLanding => MovementRules.HeavyLandingTicks,
            Motion.ShieldDrop => MovementRules.ShieldDropTicks,
            Motion.Release => Grabs.ReleaseTicks,
            _ => 0,
        };
        if (fighter.MotionTicks < landing)
        {
            bool slides = fighter.Motion == Motion.HeavyLanding;
            Slow(ref fighter, slides ? MovementRules.SlideFriction : MovementRules.Friction);
            return;
        }
        if (landing > 0) SetMotion(ref fighter, Motion.Stand);

        if (fighter.AttackTicks > 0)
        {
            if (TryRush(ref fighter)) return;
            if (Moves.Of(fighter).Push is { } push
                && fighter.AttackTicks >= push.From && fighter.AttackTicks <= push.To)
                fighter.Vel = fighter.Vel with { X = Fix.FromInt(fighter.Facing * push.Speed) };
            else
                Slow(ref fighter, MovementRules.Friction);
            return;
        }
        if (Take(ref fighter.JumpBuffer))
        {
            SetMotion(ref fighter, Motion.JumpSquat);
            return;
        }
        if (Take(ref fighter.GrabBuffer))
        {
            StartGrab(ref fighter, tick);
            return;
        }
        if (fighter.ShieldHeld && fighter.ShieldHealth > 0)
        {
            fighter.ShieldBuffer = 0; // This press is used up, so that a jump does not turn into an air dodge.
            SetMotion(ref fighter, Motion.Shield);
            ControlShield(ref fighter, x, y, tick);
            return;
        }
        if (Take(ref fighter.SpecialBuffer))
        {
            Combat.StartSpecial(ref fighter, x, y, tick);
            SetMotion(ref fighter, Motion.Stand);
            Slow(ref fighter, MovementRules.Friction);
            return;
        }
        bool smash = Take(ref fighter.SmashBuffer);
        if (Take(ref fighter.AttackBuffer) || smash)
        {
            Combat.StartOnGround(ref fighter, x, y, smash, tick);
            SetMotion(ref fighter, Motion.Stand);
            Slow(ref fighter, MovementRules.Friction);
            return;
        }
        if (IsFlicked(fighter.TiltY, y) && y < 0 && fighter.Pos.Y > default(Fix))
        {
            fighter.Pos = fighter.Pos with { Y = fighter.Pos.Y - Fix.FromInt(1) };
            fighter.Vel = fighter.Vel with { Y = default };
            fighter.TiltY = -(MovementRules.FlickTicks + 1); // The same flick must not start a fast fall as well.
            LeaveGround(ref fighter);
            return;
        }

        Walk(ref fighter, x, y, tick);
    }

    /// <summary>Pressing anything new leaves the platform. What was pressed then counts as usual.</summary>
    private static void ControlReturn(ref BoxFighter fighter)
    {
        int ticks = fighter.MotionTicks - BoxRules.ReturnPauseTicks;
        bool isNew = fighter.JumpBuffer > 0 || fighter.AttackBuffer > 0 || fighter.ShieldBuffer > 0
            || fighter.SmashBuffer > 0 || fighter.GrabBuffer > 0 || fighter.SpecialBuffer > 0
            || fighter.TiltX != 0 && Math.Abs(fighter.TiltX) < ticks
            || fighter.TiltY != 0 && Math.Abs(fighter.TiltY) < ticks;
        if (ticks < 0 || !isNew && fighter.MotionTicks < BoxRules.ReturnTicks) return;

        SetMotion(ref fighter, Motion.Air);
        fighter.SafeTicks = BoxRules.ReturnSafeTicks;
    }

    /// <summary>Carries a fighter along while their special says so, on the ground or in the air.</summary>
    private static bool TryRush(ref BoxFighter fighter)
    {
        if (Combat.IsDiving(fighter))
        {
            fighter.Vel = new FixVec2(default, Fix.FromInt(-Moves.Of(fighter).Slam!.Speed));
            return true;
        }
        if (Combat.IsReeling(fighter))
        {
            Reel(ref fighter);
            return true;
        }
        if (RushOf(fighter) is not { } rush) return false;

        fighter.Vel = new FixVec2(Fix.FromInt(fighter.Facing * rush.X), Fix.FromInt(rush.Y));
        fighter.FastFalling = false;
        if (fighter.Grounded && rush.Y > 0) LeaveGround(ref fighter);
        return true;
    }

    /// <summary>Takes hold of the edge or a platform, if the vine can do so right now.</summary>
    internal static bool TryHook(Stage stage, ref BoxFighter fighter, Vine vine)
    {
        if (fighter.AttackTicks < vine.From || fighter.AttackTicks > vine.To) return false;

        int side = Side(fighter);
        Fix beside = Fix.Abs(fighter.Pos.X) - stage.FloorEdge;
        if (!fighter.Grounded && fighter.Facing == -side
            && beside > default(Fix) && beside <= Fix.FromInt(vine.Reach)
            && fighter.Pos.Y <= default(Fix) && fighter.Pos.Y >= Fix.FromInt(-vine.Up))
        {
            fighter.VineAt = new FixVec2(side < 0 ? -stage.FloorEdge : stage.FloorEdge, default);
            return true;
        }

        // An opponent who is in the way comes first, so this waits until the vine is fully out.
        if (fighter.HitMask != 0 || fighter.AttackTicks < vine.From + Vine.GrowTicks - 1) return false;
        foreach (ref readonly Surface surface in stage.Surfaces.AsSpan(1))
        {
            Fix above = Fix.FromInt(surface.Y) - fighter.Pos.Y;
            if (above < Fix.FromInt(vine.Y) || above > Fix.FromInt(vine.TipY)) continue;

            // Where the vine crosses the platform. It also holds on if it only just misses an end.
            Fix ahead = Fix.FromInt(vine.X) + (above - Fix.FromInt(vine.Y)) * Fix.Ratio(vine.TipX - vine.X, vine.TipY - vine.Y);
            Fix x = fighter.Pos.X + (fighter.Facing < 0 ? -ahead : ahead);
            Fix middle = Fix.FromInt(surface.X), half = Fix.FromInt(surface.HalfWidth);
            if (Fix.Abs(x - middle) > half + Fix.FromInt(MovementRules.VineGrip)) continue;

            fighter.VineAt = new FixVec2(Fix.Clamp(x, middle - half, middle + half), Fix.FromInt(surface.Y));
            if (fighter.Grounded) LeaveGround(ref fighter);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Pulls a fighter straight to where they can grab the ledge, where they let go of the vine, or onto a platform.
    /// </summary>
    private static void Reel(ref BoxFighter fighter)
    {
        int speed = Moves.Of(fighter).Vine!.Speed;
        bool isLedge = fighter.VineAt.Y == default(Fix);
        FixVec2 goal = fighter.VineAt;
        if (isLedge)
        {
            Fix half = HalfWidth(fighter);
            goal = new FixVec2(
                goal.X + (goal.X < default(Fix) ? -half : half), Fix.FromInt(-MovementRules.HangDepth));
        }
        Fix across = goal.X - fighter.Pos.X, up = goal.Y - fighter.Pos.Y;
        int wholeAcross = across.ToIntFloor(), wholeUp = up.ToIntFloor();
        int length = SquareRoot(wholeAcross * wholeAcross + wholeUp * wholeUp);
        fighter.FastFalling = false;
        if (length > speed)
        {
            fighter.Vel = new FixVec2(
                across * Fix.Ratio(speed, length), up * Fix.Ratio(speed, length));
            return;
        }

        fighter.Pos = goal;
        fighter.Vel = default;
        if (!isLedge) return; // They land in this tick, which ends the move.

        Combat.Stop(ref fighter);
        fighter.LedgeCooldown = 0;
        SetMotion(ref fighter, Motion.Helpless);
    }

    /// <summary>Puts a fighter back where their move started.</summary>
    internal static void GoBack(ref BoxFighter fighter)
    {
        fighter.Pos = fighter.RecallAt;
        fighter.Vel = default;
        fighter.FastFalling = false;
        if (!fighter.RecallsToGround || fighter.Grounded) return;

        fighter.Grounded = true;
        ResetAir(ref fighter);
        SetMotion(ref fighter, Motion.Stand);
    }

    private static Rush? RushOf(in BoxFighter fighter)
    {
        if (fighter.AttackTicks == 0) return null;
        foreach (Rush rush in Moves.Of(fighter).Rushes)
        {
            if (fighter.AttackTicks >= rush.From && fighter.AttackTicks <= rush.To) return rush;
        }
        return null;
    }

    private static void StartGrab(ref BoxFighter fighter, int tick)
    {
        bool isMoving = fighter.Motion is Motion.Dash or Motion.Run;
        Combat.Start(ref fighter, isMoving ? MoveId.DashGrab : MoveId.Grab, tick);
        SetMotion(ref fighter, Motion.Stand);
        Slow(ref fighter, MovementRules.Friction);
    }

    private static void ControlShield(ref BoxFighter fighter, int x, int y, int tick)
    {
        Slow(ref fighter, MovementRules.Friction);
        if (fighter.ShieldStun > 0)
        {
            fighter.ShieldStun--;
            return;
        }

        if (Take(ref fighter.JumpBuffer))
        {
            SetMotion(ref fighter, Motion.JumpSquat);
        }
        else if (fighter.AttackBuffer > 0 || fighter.GrabBuffer > 0)
        {
            fighter.AttackBuffer = fighter.GrabBuffer = 0;
            StartGrab(ref fighter, tick);
        }
        else if (IsFlicked(fighter.TiltX, x))
        {
            // Everyone comes out of a roll facing where they came from.
            fighter.Facing = (sbyte)-Math.Sign(x);
            SetMotion(ref fighter, Motion.Roll);
            fighter.DodgeTick = tick;
        }
        else if (IsFlicked(fighter.TiltY, y) && y < 0)
        {
            SetMotion(ref fighter, Motion.SpotDodge);
            fighter.DodgeTick = tick;
        }
        else if (!fighter.ShieldHeld)
        {
            SetMotion(ref fighter, Motion.ShieldDrop);
        }
        else
        {
            fighter.ShieldHealth -= BoxRules.ShieldDrain;
            if (fighter.ShieldHealth <= 0) BreakShield(ref fighter, tick);
        }
    }

    private static void DodgeOnGround(ref BoxFighter fighter)
    {
        bool isRoll = fighter.Motion == Motion.Roll;
        bool moves = isRoll && fighter.MotionTicks is >= MovementRules.RollMoveFrom and <= MovementRules.RollMoveTo;
        fighter.Vel = fighter.Vel with { X = moves ? Fix.FromInt(-fighter.Facing * MovementRules.RollSpeed) : default };
        if (fighter.MotionTicks >= (isRoll ? MovementRules.RollTicks : MovementRules.SpotDodgeTicks))
            SetMotion(ref fighter, Motion.Stand);
    }

    internal static void BreakShield(ref BoxFighter fighter, int tick)
    {
        LeaveGround(ref fighter);
        SetMotion(ref fighter, Motion.Broken);
        fighter.Vel = new FixVec2(default, Fix.FromInt(BoxRules.BreakSpeed));
        fighter.ShieldHealth = BoxRules.ShieldMax / 2;
        fighter.ShieldStun = 0;
        fighter.BreakTick = tick;
    }

    /// <summary>Everything that the stick alone does on the ground.</summary>
    private static void Walk(ref BoxFighter fighter, int x, int y, int tick)
    {
        bool isFull = Math.Abs(x) >= MovementRules.FullZone;
        bool isForward = Math.Sign(x) == fighter.Facing;
        bool isFlicked = IsFlicked(fighter.TiltX, x);

        switch (fighter.Motion)
        {
            case Motion.Dash when !isFlicked || isForward:
                if (fighter.MotionTicks < MovementRules.DashMinTicks
                    || (isFull && isForward && fighter.MotionTicks < MovementRules.DashTicks))
                    return;
                break;
            case Motion.Run when fighter.TiltX != 0 && !isForward:
                SetMotion(ref fighter, Motion.Skid);
                break;
        }
        if (fighter.Motion == Motion.Skid && fighter.MotionTicks < MovementRules.SkidTicks)
        {
            Slow(ref fighter, MovementRules.Friction);
            return;
        }

        // Dashing on after a dash, without letting go, is running.
        if (isFlicked && !(isForward && fighter.Motion is Motion.Dash or Motion.Run))
        {
            fighter.Facing = (sbyte)Math.Sign(x);
            SetMotion(ref fighter, Motion.Dash);
            fighter.DashTick = tick;
            fighter.Vel = fighter.Vel with { X = Fix.FromInt(fighter.Facing * Bodies.Get(fighter.Kind).DashSpeed) };
        }
        else if (isFull)
        {
            fighter.Facing = (sbyte)Math.Sign(x);
            KeepMotion(ref fighter, Motion.Run);
            Fix speed = Bodies.Get(fighter.Kind).RunSpeed;
            fighter.Vel = fighter.Vel with { X = fighter.Facing < 0 ? -speed : speed };
        }
        else if (y <= -MovementRules.CrouchZone)
        {
            KeepMotion(ref fighter, Motion.Crouch);
            Slow(ref fighter, MovementRules.Friction);
        }
        else if (Math.Abs(x) >= MovementRules.TiltZone)
        {
            fighter.Facing = (sbyte)Math.Sign(x);
            KeepMotion(ref fighter, Motion.Walk);
            Fix wanted = Bodies.Get(fighter.Kind).WalkSpeed * Fix.Ratio(Math.Abs(x), MovementRules.FullZone);
            Approach(ref fighter, fighter.Facing < 0 ? -wanted : wanted, MovementRules.WalkAcceleration);
        }
        else
        {
            KeepMotion(ref fighter, Motion.Stand);
            Slow(ref fighter, MovementRules.Friction);
        }
    }

    private static void TakeOff(ref BoxFighter fighter, int x, int y, int tick)
    {
        Body body = Bodies.Get(fighter.Kind);
        Fix most = body.RunSpeed;
        Fix push = Fix.Ratio(MovementRules.JumpPush * x, BoxRules.StickRange);
        fighter.Vel = new FixVec2(
            Fix.Clamp(fighter.Vel.X + push, -most, most),
            Fix.FromInt(fighter.JumpHeld ? body.FullHopSpeed : body.ShortHopSpeed));
        fighter.JumpTick = tick;
        LeaveGround(ref fighter);
        if (Take(ref fighter.ShieldBuffer)) StartAirDodge(ref fighter, x, y, tick);
    }

    internal static void ControlInAir(ref BoxFighter fighter, int x, int y, int tick)
    {
        // During an attack, shield is for the landing. It must not turn into a dodge once the attack is over.
        if (fighter.AttackTicks > 0) fighter.ShieldBuffer = 0;
        if (TryRush(ref fighter)) return;

        Body body = Bodies.Get(fighter.Kind);

        if (fighter.Motion == Motion.Air && fighter.AttackTicks == 0)
        {
            if (Take(ref fighter.ShieldBuffer))
            {
                StartAirDodge(ref fighter, x, y, tick);
                return;
            }
            if (fighter.AirJumpsUsed < MovementRules.AirJumps && Take(ref fighter.JumpBuffer))
            {
                fighter.AirJumpsUsed++;
                fighter.AirJumpTick = tick;
                fighter.FastFalling = false;
                fighter.Vel = new FixVec2(
                    Fix.Ratio(body.AirSpeed * x, BoxRules.StickRange), Fix.FromInt(body.AirJumpSpeed));
            }
            bool smash = Take(ref fighter.SmashBuffer) | Take(ref fighter.GrabBuffer);
            if (Take(ref fighter.SpecialBuffer)) Combat.StartSpecial(ref fighter, x, y, tick);
            else if (Take(ref fighter.AttackBuffer) || smash) Combat.StartInAir(ref fighter, x, y, tick);
        }

        Fix wanted = Fix.Ratio(body.AirSpeed * x, BoxRules.StickRange);
        bool isFasterThanWanted = Fix.Abs(fighter.Vel.X) > Fix.Abs(wanted)
            && (fighter.TiltX == 0 || fighter.Vel.X > default(Fix) == x > 0);
        Approach(ref fighter, wanted, isFasterThanWanted ? MovementRules.AirFriction : body.AirAcceleration);

        // Smashes and specials come with a direction, which is not a wish to fall.
        if (IsFlicked(fighter.TiltY, y) && y < 0 && fighter.Vel.Y <= default(Fix)
            && !fighter.SmashHeld && !fighter.SpecialHeld)
            fighter.FastFalling = true;
    }

    /// <summary>Goes the way the stick points, at any angle, or stays in place if it points nowhere.</summary>
    private static void StartAirDodge(ref BoxFighter fighter, int x, int y, int tick)
    {
        SetMotion(ref fighter, Motion.AirDodge);
        fighter.DodgeTick = tick;
        fighter.FastFalling = false;
        if (fighter.TiltX == 0 && fighter.TiltY == 0)
        {
            fighter.Vel = default;
            return;
        }

        // The length is worked out in 256ths, so that every angle gets the same speed.
        int length = SquareRoot((x * x + y * y) << 16);
        const int speed = MovementRules.AirDodgeSpeed * 256;
        fighter.Vel = new FixVec2(Fix.Ratio(speed * x, length), Fix.Ratio(speed * y, length));
    }

    private static int SquareRoot(int value)
    {
        int root = 0;
        for (int bit = 1 << 15; bit > 0; bit >>= 1)
        {
            long tried = root | bit;
            if (tried * tried <= value) root |= bit;
        }
        return root;
    }

    private static void Glide(ref BoxFighter fighter)
    {
        if (fighter.MotionTicks <= MovementRules.AirDodgeGlideTicks)
        {
            Fix slowdown = Fix.FromInt(MovementRules.AirDodgeSlowdown);
            fighter.Vel = new FixVec2(
                fighter.Vel.X - fighter.Vel.X / slowdown, fighter.Vel.Y - fighter.Vel.Y / slowdown);
        }
        else if (fighter.MotionTicks >= MovementRules.AirDodgeTicks)
        {
            SetMotion(ref fighter, Motion.Helpless);
        }
    }

    private static void ControlAtLedge(ref BoxFighter fighter, int tick)
    {
        if (fighter.MotionTicks < MovementRules.HangMinTicks) return;

        // A stick held since before the grab is how the fighter got here, not a wish to leave.
        int inwards = -Side(fighter);
        int x = Math.Abs(fighter.TiltX) < fighter.MotionTicks ? Math.Sign(fighter.TiltX) : 0;
        int y = Math.Abs(fighter.TiltY) < fighter.MotionTicks ? Math.Sign(fighter.TiltY) : 0;

        if (Take(ref fighter.JumpBuffer))
        {
            LetGo(ref fighter);
            fighter.JumpTick = tick;
            fighter.Vel = new FixVec2(default, Fix.FromInt(Bodies.Get(fighter.Kind).LedgeJumpSpeed));
        }
        else if (Take(ref fighter.ShieldBuffer))
        {
            SetMotion(ref fighter, Motion.LedgeRoll);
        }
        else if (Take(ref fighter.AttackBuffer) | Take(ref fighter.SmashBuffer) | Take(ref fighter.SpecialBuffer))
        {
            SetMotion(ref fighter, Motion.LedgeAttack);
            Combat.Start(ref fighter, MoveId.LedgeAttack, tick);
        }
        else if (x == inwards || y > 0)
        {
            SetMotion(ref fighter, Motion.LedgeClimb);
        }
        else if (x != 0 || y < 0 || fighter.MotionTicks >= MovementRules.HangMaxTicks)
        {
            LetGo(ref fighter);
        }
    }

    private static void LetGo(ref BoxFighter fighter)
    {
        SetMotion(ref fighter, Motion.Air);
        fighter.LedgeCooldown = MovementRules.LedgeCooldownTicks;
    }

    /// <summary>First up beside the edge, then in over it. A fighter who only hangs stays where they are.</summary>
    private static void MoveAtLedge(Stage stage, ref BoxFighter fighter)
    {
        if (fighter.Motion == Motion.LedgeHang) return;

        (int total, int distance) = fighter.Motion switch
        {
            Motion.LedgeRoll => (MovementRules.LedgeRollTicks, MovementRules.LedgeRollDistance),
            Motion.LedgeAttack => (MovementRules.LedgeAttackClimbTicks, MovementRules.LedgeAttackDistance),
            _ => (MovementRules.ClimbTicks, MovementRules.ClimbDistance),
        };
        int up = total / 3;
        int side = Side(fighter);
        Fix half = HalfWidth(fighter);
        Fix outside = stage.FloorEdge + half;

        Fix x = outside;
        Fix y = default;
        if (fighter.MotionTicks < up)
            y = Fix.Ratio(-MovementRules.HangDepth * (up - fighter.MotionTicks), up);
        else
            x = outside - (half + Fix.FromInt(distance)) * Fix.Ratio(fighter.MotionTicks - up, total - up);
        fighter.Pos = new FixVec2(side < 0 ? -x : x, y);

        if (fighter.MotionTicks < total) return;
        fighter.Grounded = true;
        ResetAir(ref fighter);
        SetMotion(ref fighter, Motion.Stand);
    }

    private static void Move(MatchState state, int slot)
    {
        ref BoxFighter fighter = ref state.Fighters[slot];
        bool isGliding = fighter.HitstunTicks == 0 && (RushOf(fighter) is not null || Combat.IsDiving(fighter) || Combat.IsReeling(fighter))
            || fighter.Motion == Motion.AirDodge && fighter.MotionTicks <= MovementRules.AirDodgeGlideTicks;
        if (!fighter.Grounded && !isGliding)
        {
            Body body = Bodies.Get(fighter.Kind);
            Fix fall = fighter.FastFalling
                ? Fix.FromInt(-body.FastFallSpeed)
                : Fix.Max(
                    fighter.Vel.Y - (fighter.HitstunTicks > 0 ? BoxRules.HitstunGravity : body.Gravity),
                    Fix.Min(fighter.Vel.Y, Fix.FromInt(-body.FallSpeed)));
            fighter.Vel = fighter.Vel with { Y = fall };
        }

        FixVec2 old = fighter.Pos;
        FixVec2 way = fighter.Vel;
        if (fighter.Grounded && fighter.HitstunTicks == 0)
        {
            way = way with { X = way.X * Fix.Ratio(100 - Shots.SlowFor(state, slot), 100) };
            if (fighter.AttackTicks == 0 && fighter.Motion is (Motion.Walk or Motion.Dash or Motion.Run))
                way = way with { X = way.X * Fix.Ratio(Combat.SpeedOf(fighter), 100) };
        }
        fighter.Pos += way;
        if (fighter.Grounded)
        {
            StayOnSurface(state.Stage, ref fighter, old);
        }
        else if (!TryLand(state.Stage, ref fighter, old, state.Tick))
        {
            HitFloorFromOutside(state.Stage, ref fighter, old);
        }
    }

    /// <summary>Someone who is not going anywhere stops at the edge. Anyone else falls off.</summary>
    private static void StayOnSurface(Stage stage, ref BoxFighter fighter, FixVec2 old)
    {
        foreach (ref readonly Surface surface in stage.Surfaces.AsSpan())
        {
            if (Fix.FromInt(surface.Y) != old.Y || !surface.IsUnder(old.X)) continue;
            if (surface.IsUnder(fighter.Pos.X)) return;

            bool stops = fighter.HitstunTicks == 0 && !Combat.IsCharging(fighter)
                && (Knockdown.IsRecovering(fighter) || fighter.Motion is Motion.Stand or Motion.Crouch or Motion.Skid or Motion.JumpSquat
                    or Motion.Shield or Motion.ShieldDrop or Motion.Roll or Motion.SpotDodge or Motion.Broken
                    or Motion.Hold or Motion.Release);
            if (stops)
            {
                int side = fighter.Pos.X > Fix.FromInt(surface.X) ? 1 : -1;
                fighter.Pos = fighter.Pos with { X = Fix.FromInt(surface.X + side * surface.HalfWidth) };
                fighter.Vel = fighter.Vel with { X = default };
                return;
            }
            break;
        }

        LeaveGround(ref fighter);
    }

    private static bool TryLand(Stage stage, ref BoxFighter fighter, FixVec2 old, int tick)
    {
        if (fighter.Vel.Y > default(Fix)) return false;

        bool found = false;
        Fix highest = default;
        foreach (ref readonly Surface surface in stage.Surfaces.AsSpan())
        {
            Fix height = Fix.FromInt(surface.Y);
            if (old.Y < height || fighter.Pos.Y > height || !surface.IsUnder(fighter.Pos.X)) continue;
            if (!found || height > highest) highest = height;
            found = true;
        }
        if (!found) return false;

        bool isHeavy = fighter.Motion is Motion.AirDodge or Motion.Helpless;
        fighter.Pos = fighter.Pos with { Y = highest };
        fighter.Vel = fighter.Vel with { Y = default };
        fighter.Grounded = true;
        ResetAir(ref fighter);
        if (fighter.Motion == Motion.Tumble)
        {
            Knockdown.Land(ref fighter, tick);
            return true;
        }
        fighter.LandTick = tick;
        if (fighter.Motion == Motion.Broken) return true;

        Move move = Moves.Of(fighter);
        if (fighter.AttackTicks > 0 && move.Slam is { } slam)
        {
            fighter.AttackTicks = slam.Land;
            if (Array.IndexOf(move.Again, slam.Land) >= 0) fighter.HitMask = 0;
            fighter.Vel = default;
            SetMotion(ref fighter, Motion.Stand);
            return true;
        }
        fighter.LandingLag = fighter.AttackTicks > 0 ? move.Landing : 0;
        if (fighter.LandingLag > 0 && fighter.Move is >= MoveId.NeutralAir and <= MoveId.DownAir
            && fighter.ShieldAge <= MovementRules.CancelWindow)
        {
            fighter.LandingLag = Math.Max(1, fighter.LandingLag / 2);
            fighter.CancelTick = tick;
            fighter.ShieldBuffer = 0;
        }
        if (fighter.LandingLag > 0)
        {
            Combat.Stop(ref fighter);
            SetMotion(ref fighter, Motion.AttackLanding);
            return true;
        }
        SetMotion(ref fighter, isHeavy ? Motion.HeavyLanding : Motion.Landing);
        return true;
    }

    /// <summary>
    /// Keeps a fighter out of the floor. Their middle can never get in, and their sides are eased out, so that
    /// walking off the edge does not make them jump sideways.
    /// </summary>
    private static void HitFloorFromOutside(Stage stage, ref BoxFighter fighter, FixVec2 old)
    {
        Fix half = HalfWidth(fighter);
        Fix height = Fix.FromInt(Bodies.Get(fighter.Kind).Height);
        Fix bottom = Fix.FromInt(-Stage.FloorDepth);
        Fix reach = Fix.Abs(fighter.Pos.X);
        if (fighter.Pos.Y >= default(Fix) || fighter.Pos.Y + height <= bottom || reach >= stage.FloorEdge + half) return;

        if (old.Y + height <= bottom)
        {
            fighter.Pos = fighter.Pos with { Y = bottom - height };
            fighter.Vel = fighter.Vel with { Y = Fix.Min(fighter.Vel.Y, default) };
            return;
        }

        int side = Side(fighter);
        Fix eased = Fix.Min(Fix.Max(reach, stage.FloorEdge) + Fix.FromInt(4), stage.FloorEdge + half);
        fighter.Pos = fighter.Pos with { X = side < 0 ? -eased : eased };
        if (fighter.Vel.X != default && fighter.Vel.X < default(Fix) == side > 0)
            fighter.Vel = fighter.Vel with { X = default };
    }

    /// <summary>
    /// Grabs the edge of the floor while falling past it, unless the stick points away or down. Call it once
    /// everyone has moved, so that it does not matter who moves first when one lets go as another arrives.
    /// </summary>
    internal static void TryGrabLedge(MatchState state, int slot, int y)
    {
        ref BoxFighter fighter = ref state.Fighters[slot];
        if (!fighter.Active || fighter.Grounded || fighter.FreezeTicks > 0) return;

        Stage stage = state.Stage;
        int side = Side(fighter);
        Fix beside = Fix.Abs(fighter.Pos.X) - stage.FloorEdge;
        if (fighter.Motion is not (Motion.Air or Motion.Helpless or Motion.Tumble)
            || fighter.HitstunTicks > 0
            || fighter.AttackTicks > 0 && (!Combat.IsSlamming(fighter) || Combat.IsDiving(fighter))
            || fighter.LedgeCooldown > 0
            || fighter.Vel.Y > default(Fix)
            || Math.Sign(fighter.TiltX) == side
            || y <= -MovementRules.CrouchZone
            || beside < default(Fix)
            || beside > Fix.FromInt(MovementRules.LedgeReach)
            || fighter.Pos.Y > Fix.FromInt(MovementRules.LedgeFeetTop)
            || fighter.Pos.Y < Fix.FromInt(MovementRules.LedgeFeetBottom))
            return;

        for (int other = 0; other < state.PlayerCount; other++)
        {
            ref readonly BoxFighter holder = ref state.Fighters[other];
            if (other != slot && holder.Active && IsOnLedge(holder) && Side(holder) == side) return;
        }

        Fix x = stage.FloorEdge + HalfWidth(fighter);
        fighter.Pos = new FixVec2(side < 0 ? -x : x, Fix.FromInt(-MovementRules.HangDepth));
        fighter.Vel = default;
        Combat.Stop(ref fighter);
        fighter.Facing = (sbyte)-side;
        int grabs = fighter.LedgeGrabs;
        ResetAir(ref fighter);
        fighter.LedgeGrabs = Math.Min(grabs + 1, 2);
        fighter.LedgeTick = state.Tick;
        SetMotion(ref fighter, Motion.LedgeHang);
    }

    private static void ResetAir(ref BoxFighter fighter)
    {
        fighter.AirSpecials = 0;
        fighter.AirJumpsUsed = 0;
        fighter.FastFalling = false;
        fighter.LedgeGrabs = 0;
    }

    /// <summary>Puts a fighter in the air, whatever they were doing. Their speed is left as it is.</summary>
    internal static void LeaveGround(ref BoxFighter fighter)
    {
        fighter.Grounded = false;
        fighter.FastFalling = false;
        SetMotion(ref fighter, Motion.Air);
    }

    internal static void SetMotion(ref BoxFighter fighter, Motion motion)
    {
        fighter.Motion = motion;
        fighter.MotionTicks = 0;
    }

    private static void KeepMotion(ref BoxFighter fighter, Motion motion)
    {
        if (fighter.Motion != motion) SetMotion(ref fighter, motion);
    }

    internal static bool IsOnLedge(in BoxFighter fighter) =>
        fighter.Motion is Motion.LedgeHang or Motion.LedgeClimb or Motion.LedgeRoll or Motion.LedgeAttack;

    /// <summary>The half of the stage that the fighter is on: 1 for right, -1 for left.</summary>
    private static int Side(in BoxFighter fighter) => fighter.Pos.X > default(Fix) ? 1 : -1;

    internal static bool IsFlicked(int tilt, int stick) =>
        Math.Abs(stick) >= MovementRules.FullZone && Math.Abs(tilt) <= MovementRules.FlickTicks;

    /// <summary>Uses up a button press, if there is one.</summary>
    private static bool Take(ref int buffer)
    {
        bool wasPressed = buffer > 0;
        buffer = 0;
        return wasPressed;
    }

    private static void CountDown(ref int ticks)
    {
        if (ticks > 0) ticks--;
    }

    internal static void Slow(ref BoxFighter fighter, Fix friction) => Approach(ref fighter, default, friction);

    private static void Approach(ref BoxFighter fighter, Fix wanted, Fix step)
    {
        Fix change = Fix.Clamp(wanted - fighter.Vel.X, -step, step);
        fighter.Vel = fighter.Vel with { X = fighter.Vel.X + change };
    }
}
