using Bts.Sim;

namespace Bts.Game;

/// <summary>Random inputs, each held for a while. Near the edges of the floor the bot heads back to the centre.</summary>
internal sealed class BotInput(int seed)
{
    private const int SafeHalfWidth = 300;

    private readonly Random _random = new(seed);
    private InputFrame _held;
    private int _ticksLeft;

    /// <param name="self">The bot's own box, as its session sees it.</param>
    public InputFrame Next(in BoxFighter self)
    {
        if (_ticksLeft == 0)
        {
            _ticksLeft = _random.Next(6, 25);
            _held = new InputFrame((sbyte)(_random.Next(-1, 2) * BoxRules.StickRange), 0, RandomButtons());
        }

        _ticksLeft--;
        var x = self.Pos.X.ToIntFloor();
        return Math.Abs(x) <= SafeHalfWidth
            ? _held
            : _held with { StickX = (sbyte)(-Math.Sign(x) * BoxRules.StickRange) };
    }

    private Buttons RandomButtons()
    {
        var buttons = Buttons.None;
        if (_random.Next(4) == 0)
            buttons |= Buttons.Jump;
        if (_random.Next(3) == 0)
            buttons |= Buttons.Attack;
        return buttons;
    }
}
