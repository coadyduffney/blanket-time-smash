namespace Bts.Sim;

/// <summary>
/// Everything about one box. It holds only values, so copying the struct copies the fighter.
/// A new field must also be added to <see cref="MatchState.Checksum"/>.
/// </summary>
public struct BoxFighter
{
    /// <summary>Which character this is. It decides the body and the moves.</summary>
    public FighterKind Kind;

    /// <summary>The centre of the feet.</summary>
    public FixVec2 Pos;
    public FixVec2 Vel;

    /// <summary>1 faces right, -1 faces left.</summary>
    public sbyte Facing;

    public bool Active;
    public bool Grounded;

    /// <summary>Whether the button was down last tick, so that only a new press counts.</summary>
    public bool JumpHeld;
    public bool AttackHeld;
    public bool ShieldHeld;
    public bool SmashHeld;
    public bool GrabHeld;
    public bool SpecialHeld;

    /// <summary>Ticks for which the latest press still counts, if nothing has used it yet.</summary>
    public int JumpBuffer;
    public int AttackBuffer;
    public int ShieldBuffer;
    public int SmashBuffer;
    public int GrabBuffer;
    public int SpecialBuffer;

    /// <summary>Ticks since the latest new press of shield. It stops counting at <see cref="MovementRules.ShieldAgeMax"/>.</summary>
    public int ShieldAge;

    /// <summary>Ticks for which landing from a tumble is a tech.</summary>
    public int TechTicks;

    /// <summary>Ticks during which another press of shield is no tech.</summary>
    public int TechLockout;

    /// <summary>Whether a weak hit on the floor has taken away the choice of how to get up.</summary>
    public bool MustGetUp;

    /// <summary>Specials that rushed through the air since the last landing or hit, one bit for each.</summary>
    public byte AirSpecials;

    /// <summary>How long the stick has been held to one side, as a negative number for left and down.</summary>
    public int TiltX;
    public int TiltY;

    /// <summary>The side the stick was last pushed to in this jump, which is where a special goes. Zero for none.</summary>
    public sbyte AirSide;

    public Motion Motion;

    /// <summary>Ticks since the motion started.</summary>
    public int MotionTicks;

    public int AirJumpsUsed;
    public bool FastFalling;

    /// <summary>Ticks until a ledge can be grabbed again.</summary>
    public int LedgeCooldown;

    /// <summary>Ledge grabs since last touching the ground. It stops counting at two.</summary>
    public int LedgeGrabs;

    public MoveId Move;

    /// <summary>The current tick of the attack, counting from 1. Zero when not attacking.</summary>
    public int AttackTicks;

    /// <summary>How long the attack has been charged, or how long the fighter has rested. 1 once a <see cref="Guard"/> worked.</summary>
    public int ChargeTicks;

    /// <summary>How long the current landing from an attack takes.</summary>
    public int LandingLag;

    /// <summary>Ticks of lost control still to come.</summary>
    public int HitstunTicks;

    /// <summary>What is left of the shield, out of <see cref="BoxRules.ShieldMax"/>.</summary>
    public int ShieldHealth;

    /// <summary>Ticks of being stuck in the shield after a block, still to come.</summary>
    public int ShieldStun;

    /// <summary>Who this fighter holds or is held by, or <see cref="Grabs.None"/>.</summary>
    public sbyte Partner;

    /// <summary>Ticks until someone who is held gets free, if nothing else happens.</summary>
    public int HeldTicks;

    public int Damage;
    public int Falls;

    /// <summary>When this fighter lost their last life or left.</summary>
    public int OutTick;

    /// <summary>What a <see cref="Vine"/> last took hold of: an edge of the floor, or a place on a platform.</summary>
    public FixVec2 VineAt;

    /// <summary>Where a move with a <see cref="Recall"/> started, and whether that was on the ground.</summary>
    public FixVec2 RecallAt;
    public bool RecallsToGround;

    /// <summary>
    /// Ticks until a <see cref="Smack"/> can heal, a <see cref="Boost"/> can work or a <see cref="Counter"/> can be cast again.
    /// </summary>
    public int RepackTicks;

    /// <summary>Ticks during which a <see cref="Counter"/> still waits for a hit.</summary>
    public int CounterTicks;

    /// <summary>Ticks during which a <see cref="Boost"/> still changes the speed, including the slow ones at the end.</summary>
    public int BoostTicks;

    /// <summary>How much stronger a <see cref="Measure"/> or a <see cref="Guard"/> makes the next attack that uses it, in percent.</summary>
    public int Bonus;

    /// <summary>Ticks during which nothing can hit this fighter, after coming back.</summary>
    public int SafeTicks;

    /// <summary>One bit per player already hit by the current attack.</summary>
    public byte HitMask;

    /// <summary>Ticks of standing still after a hit, for the one who hit as well, still to come.</summary>
    public int FreezeTicks;

    // When each thing last happened. The rules never read these: they are for sounds and effects.
    public int SwingTick;
    public int HitTick;

    /// <summary>Who landed the hit at <see cref="HitTick"/>.</summary>
    public sbyte HitBy;

    /// <summary>The damage of that hit.</summary>
    public int HitDamage;

    /// <summary>The speed of that hit's launch, in whole units per tick.</summary>
    public int HitPower;

    public int JumpTick;
    public int AirJumpTick;
    public int DashTick;
    public int DodgeTick;
    public int LedgeTick;
    public int LandTick;

    /// <summary>When shield last cut the landing from an attack short.</summary>
    public int CancelTick;

    /// <summary>When this fighter last teched a landing.</summary>
    public int TechTick;

    /// <summary>When this fighter was last knocked down.</summary>
    public int DownTick;
    public int FallTick;
    public int BlockTick;

    /// <summary>Whose hit was blocked at <see cref="BlockTick"/>.</summary>
    public sbyte BlockBy;

    public int BreakTick;

    /// <summary>When something this fighter threw or dropped last went off or spilled.</summary>
    public int BurstTick;

    /// <summary>When this fighter last gave a hit back with a <see cref="Counter"/>.</summary>
    public int AnswerTick;

    /// <summary>When this fighter last caught someone.</summary>
    public int GrabTick;
}
