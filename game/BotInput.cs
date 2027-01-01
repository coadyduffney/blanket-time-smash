using Bts.Sim;

namespace Bts.Game;

/// <summary>
/// Random inputs, each held for a while. Near the edges of the floor the bot heads back to the centre, and when
/// it is off the stage it jumps and leaps its way back.
/// </summary>
internal sealed class BotInput(int seed)
{
    /// <summary>This close to the edge of the floor it turns back.</summary>
    private const int EdgeMargin = 100;

    private readonly Random _random = new(seed);
    private InputFrame _held;
    private int _ticksLeft;
    private bool _wasTumbling;
    private bool _techs;

    /// <param name="self">The bot's own box, as its session sees it.</param>
    public InputFrame Next(in BoxFighter self, Stage stage)
    {
        var input = Choose(self, stage);
        var isTumbling = self.Motion == Motion.Tumble;
        if (isTumbling && !_wasTumbling)
            _techs = _random.Next(3) == 0;
        _wasTumbling = isTumbling;
        if (!isTumbling)
            return input;

        // Whoever presses shield at random would never get a tech.
        var presses = _techs && Landing.TicksUntil(self, stage, Knockdown.TechWindow / 2) > 0;
        return input with { Buttons = input.Buttons & ~Buttons.Shield | (presses ? Buttons.Shield : Buttons.None) };
    }

    private InputFrame Choose(in BoxFighter self, Stage stage)
    {
        if (_ticksLeft == 0)
        {
            _ticksLeft = _random.Next(6, 25);
            _held = RandomInput();
        }

        _ticksLeft--;
        var x = self.Pos.X.ToIntFloor();
        if (Math.Abs(x) <= stage.FloorHalfWidth - EdgeMargin)
            return _held;

        var home = (sbyte)(-Math.Sign(x) * BoxRules.StickRange);
        return Math.Abs(x) > stage.FloorHalfWidth
            ? Recover(self, home)
            : _held with { StickX = home, StickY = 0, Buttons = _held.Buttons & ~Buttons.Shield };
    }

    private InputFrame Recover(in BoxFighter self, sbyte home)
    {
        // Presses only count when they are new, so these come and go.
        var presses = _ticksLeft % 6 < 3;
        if (self.Motion == Motion.LedgeHang)
            return new InputFrame(0, (sbyte)(presses ? BoxRules.StickRange : 0), Buttons.None);

        var isLow = self.Pos.Y.ToIntFloor() < -40 && self.Vel.Y.ToIntFloor() < 0;
        if (!isLow || !presses)
            return new InputFrame(home, 0, Buttons.None);

        if (self.AirJumpsUsed < MovementRules.AirJumps)
            return new InputFrame(home, 0, Buttons.Jump);
        return new InputFrame(
            home, BoxRules.StickRange,
            Combat.IsUsedUp(self, MoveId.UpSpecial) ? Buttons.Shield : Buttons.Special);
    }

    private InputFrame RandomInput()
    {
        var buttons = Buttons.None;
        if (_random.Next(4) == 0)
            buttons |= Buttons.Jump;
        if (_random.Next(3) == 0)
            buttons |= Buttons.Attack;
        if (_random.Next(8) == 0)
            buttons |= Buttons.Smash;
        if (_random.Next(20) == 0)
            buttons |= Buttons.Shield;
        if (_random.Next(12) == 0)
            buttons |= Buttons.Grab;
        if (_random.Next(7) == 0)
            buttons |= Buttons.Special;

        var x = (sbyte)(_random.Next(-1, 2) * (_random.Next(3) == 0 ? 50 : BoxRules.StickRange));
        var y = (sbyte)(_random.Next(8) switch { 0 => -BoxRules.StickRange, 1 => BoxRules.StickRange, _ => 0 });
        return new InputFrame(x, y, buttons);
    }
}
