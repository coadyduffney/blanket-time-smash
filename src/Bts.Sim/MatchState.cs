namespace Bts.Sim;

/// <summary>The whole state of a match. Rollback saves, restores and compares it.</summary>
public sealed class MatchState
{
    public int Tick;

    /// <summary>Random number state. Nothing draws from it yet.</summary>
    public uint Rng;

    public int PlayerCount;

    public MatchRules Rules;

    public StageId StageId;

    /// <summary>The tick that decided the match. From then on nothing moves any more.</summary>
    public int EndTick;

    /// <summary>One slot per possible player. Slots from <see cref="PlayerCount"/> up are inactive.</summary>
    public readonly BoxFighter[] Fighters = new BoxFighter[BoxRules.MaxPlayers];

    /// <summary>What has been thrown or dropped: <see cref="Shots.PerPlayer"/> slots for each player in turn.</summary>
    public readonly Shot[] Shots = new Shot[BoxRules.MaxPlayers * Sim.Shots.PerPlayer];

    public Stage Stage => Stage.Get(StageId);

    public bool HasEnded => EndTick != BoxRules.Never;

    /// <summary>Whether the match has not started yet: fighters stand still until the countdown is over.</summary>
    public bool IsCountingDown => Tick < Rules.Countdown;

    private MatchState() { }

    /// <param name="kinds">Who everyone is. Players past its end are John.</param>
    public static MatchState Create(
        int playerCount, uint seed, MatchRules rules = default, ReadOnlySpan<FighterKind> kinds = default,
        StageId stage = default)
    {
        if (playerCount < 1 || playerCount > BoxRules.MaxPlayers)
            throw new ArgumentOutOfRangeException(nameof(playerCount));

        var state = new MatchState
        {
            PlayerCount = playerCount, Rng = seed, Rules = rules, StageId = stage, EndTick = BoxRules.Never,
        };
        foreach (ref BoxFighter slot in state.Fighters.AsSpan())
        {
            slot.SwingTick = slot.HitTick = slot.JumpTick = slot.LandTick = slot.FallTick = BoxRules.Never;
            slot.CancelTick = slot.TechTick = slot.DownTick = BoxRules.Never;
            slot.AirJumpTick = slot.DashTick = slot.DodgeTick = slot.LedgeTick = BoxRules.Never;
            slot.BlockTick = slot.BreakTick = slot.GrabTick = slot.OutTick = slot.BurstTick = BoxRules.Never;
            slot.AnswerTick = BoxRules.Never;
            slot.Partner = Grabs.None;
        }
        for (int i = 0; i < playerCount; i++)
        {
            ref BoxFighter fighter = ref state.Fighters[i];
            fighter.Active = true;
            if (i < kinds.Length) fighter.Kind = kinds[i];
            state.PlaceAtSpawn(i);
        }
        return state;
    }

    /// <summary>Puts a fighter on its spawn point, standing still and facing the centre.</summary>
    internal void PlaceAtSpawn(int slot)
    {
        // Dividing a value that is symmetric about zero keeps the two sides exact mirrors.
        Fix x = PlayerCount == 1
            ? default
            : Fix.Ratio(Stage.SpawnHalfWidth * (2 * slot - (PlayerCount - 1)), PlayerCount - 1);

        ref BoxFighter fighter = ref Fighters[slot];
        fighter.Pos = new FixVec2(x, default);
        fighter.Vel = default;
        fighter.Facing = (sbyte)(x <= default(Fix) ? 1 : -1);
        fighter.Grounded = true;
        fighter.AirJumpsUsed = 0;
        fighter.AirSpecials = 0;
        fighter.FastFalling = false;
        fighter.LedgeCooldown = 0;
        fighter.LedgeGrabs = 0;
        fighter.ShieldHealth = BoxRules.ShieldMax;
        fighter.ShieldStun = 0;
        fighter.Partner = Grabs.None;
        fighter.HeldTicks = 0;
        fighter.RepackTicks = 0;
        fighter.CounterTicks = 0;
        fighter.BoostTicks = 0;
        fighter.Bonus = 0;
        fighter.ShieldAge = MovementRules.ShieldAgeMax;
        fighter.TechTicks = 0;
        fighter.TechLockout = 0;
        fighter.MustGetUp = false;
        Movement.SetMotion(ref fighter, Motion.Stand);
    }

    /// <summary>Puts a fighter who lost a life on their platform above the stage.</summary>
    internal void PlaceForReturn(int slot)
    {
        PlaceAtSpawn(slot);
        ref BoxFighter fighter = ref Fighters[slot];
        fighter.Pos = new FixVec2(fighter.Pos.X / Fix.FromInt(2), Fix.FromInt(Stage.ReturnHeight));
        fighter.Grounded = false;
        Movement.SetMotion(ref fighter, Motion.Return);
    }

    /// <summary>Overwrites this state with another. Allocates nothing.</summary>
    public void CopyFrom(MatchState other)
    {
        Tick = other.Tick;
        Rng = other.Rng;
        PlayerCount = other.PlayerCount;
        Rules = other.Rules;
        StageId = other.StageId;
        EndTick = other.EndTick;
        Array.Copy(other.Fighters, Fighters, Fighters.Length);
        Array.Copy(other.Shots, Shots, Shots.Length);
    }

    /// <summary>64-bit FNV-1a over every field, for comparing states between PCs.</summary>
    public ulong Checksum()
    {
        ulong hash = 14695981039346656037;
        Add(ref hash, Tick);
        Add(ref hash, Rng);
        Add(ref hash, PlayerCount);
        Add(ref hash, Rules.Lives);
        Add(ref hash, Rules.Ticks);
        Add(ref hash, Rules.Countdown);
        Add(ref hash, (byte)StageId);
        Add(ref hash, EndTick);
        foreach (ref readonly BoxFighter fighter in Fighters.AsSpan())
        {
            Add(ref hash, fighter.Pos.X.Raw);
            Add(ref hash, fighter.Pos.Y.Raw);
            Add(ref hash, fighter.Vel.X.Raw);
            Add(ref hash, fighter.Vel.Y.Raw);
            Add(ref hash, fighter.Facing);
            Add(ref hash, fighter.Active ? 1 : 0);
            Add(ref hash, fighter.Grounded ? 1 : 0);
            Add(ref hash, fighter.JumpHeld ? 1 : 0);
            Add(ref hash, fighter.AttackHeld ? 1 : 0);
            Add(ref hash, fighter.AttackTicks);
            Add(ref hash, fighter.HitstunTicks);
            Add(ref hash, fighter.Damage);
            Add(ref hash, fighter.Falls);
            Add(ref hash, fighter.HitMask);
            Add(ref hash, fighter.FreezeTicks);
            Add(ref hash, fighter.SwingTick);
            Add(ref hash, fighter.HitTick);
            Add(ref hash, fighter.HitBy);
            Add(ref hash, fighter.JumpTick);
            Add(ref hash, fighter.LandTick);
            Add(ref hash, fighter.FallTick);
            Add(ref hash, fighter.ShieldHeld ? 1 : 0);
            Add(ref hash, fighter.JumpBuffer);
            Add(ref hash, fighter.AttackBuffer);
            Add(ref hash, fighter.ShieldBuffer);
            Add(ref hash, fighter.TiltX);
            Add(ref hash, fighter.TiltY);
            Add(ref hash, fighter.AirSide);
            Add(ref hash, (byte)fighter.Motion);
            Add(ref hash, fighter.MotionTicks);
            Add(ref hash, fighter.AirJumpsUsed);
            Add(ref hash, fighter.FastFalling ? 1 : 0);
            Add(ref hash, fighter.LedgeCooldown);
            Add(ref hash, fighter.LedgeGrabs);
            Add(ref hash, fighter.AirJumpTick);
            Add(ref hash, fighter.DashTick);
            Add(ref hash, fighter.DodgeTick);
            Add(ref hash, fighter.LedgeTick);
            Add(ref hash, fighter.SmashHeld ? 1 : 0);
            Add(ref hash, fighter.SmashBuffer);
            Add(ref hash, (byte)fighter.Move);
            Add(ref hash, fighter.ChargeTicks);
            Add(ref hash, fighter.LandingLag);
            Add(ref hash, fighter.HitPower);
            Add(ref hash, fighter.ShieldHealth);
            Add(ref hash, fighter.ShieldStun);
            Add(ref hash, fighter.BlockTick);
            Add(ref hash, fighter.BlockBy);
            Add(ref hash, fighter.BreakTick);
            Add(ref hash, fighter.GrabHeld ? 1 : 0);
            Add(ref hash, fighter.GrabBuffer);
            Add(ref hash, fighter.Partner);
            Add(ref hash, fighter.HeldTicks);
            Add(ref hash, fighter.GrabTick);
            Add(ref hash, fighter.OutTick);
            Add(ref hash, fighter.SafeTicks);
            Add(ref hash, fighter.SpecialHeld ? 1 : 0);
            Add(ref hash, fighter.SpecialBuffer);
            Add(ref hash, fighter.AirSpecials);
            Add(ref hash, fighter.BurstTick);
            Add(ref hash, (byte)fighter.Kind);
            Add(ref hash, fighter.RepackTicks);
            Add(ref hash, fighter.CounterTicks);
            Add(ref hash, fighter.BoostTicks);
            Add(ref hash, fighter.Bonus);
            Add(ref hash, fighter.VineAt.X.Raw);
            Add(ref hash, fighter.VineAt.Y.Raw);
            Add(ref hash, fighter.ShieldAge);
            Add(ref hash, fighter.CancelTick);
            Add(ref hash, fighter.TechTicks);
            Add(ref hash, fighter.TechLockout);
            Add(ref hash, fighter.TechTick);
            Add(ref hash, fighter.DownTick);
            Add(ref hash, fighter.MustGetUp ? 1 : 0);
            Add(ref hash, fighter.RecallAt.X.Raw);
            Add(ref hash, fighter.RecallAt.Y.Raw);
            Add(ref hash, fighter.RecallsToGround ? 1 : 0);
            Add(ref hash, fighter.HitDamage);
            Add(ref hash, fighter.AnswerTick);
        }
        foreach (ref readonly Shot shot in Shots.AsSpan())
        {
            Add(ref hash, (byte)shot.Move);
            Add(ref hash, shot.Pos.X.Raw);
            Add(ref hash, shot.Pos.Y.Raw);
            Add(ref hash, shot.Vel.X.Raw);
            Add(ref hash, shot.Vel.Y.Raw);
            Add(ref hash, shot.Facing);
            Add(ref hash, shot.Ticks);
            Add(ref hash, shot.HitMask);
            Add(ref hash, (byte)shot.Kind);
            Add(ref hash, shot.Spilled ? 1 : 0);
        }
        return hash;
    }

    /// <summary>Hashes a value as eight bytes, lowest first.</summary>
    private static void Add(ref ulong hash, long value)
    {
        for (int shift = 0; shift < 64; shift += 8)
        {
            hash ^= (byte)(value >> shift);
            hash *= 1099511628211;
        }
    }
}
