using System.Text.Json;
using Bts.Game;

namespace Bts.Sim.Tests;

public class FighterAnimationTests
{
    public static TheoryData<string> Ids => [.. Roster.All.Select(character => character.Id)];

    private static string Json(string id) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fighters", id, "frames.json"));

    private static Dictionary<string, SpriteAnimation> Load(string id) => FighterAnimation.Parse(Json(id), out _);

    [Theory, MemberData(nameof(Ids))]
    public void EveryStateHasAnAnimation(string id)
    {
        var animations = Load(id);
        var fighter = new BoxFighter { HitTick = BoxRules.Never, AirJumpTick = BoxRules.Never };
        foreach (var motion in Enum.GetValues<Motion>())
        {
            fighter.Motion = motion;
            foreach (var ticks in new[] { 0, 5, 500 })
            {
                fighter.Grounded = ticks != 5;
                fighter.MotionTicks = ticks;
                var (name, tick) = FighterAnimation.Choose(fighter, 1000);
                Assert.True(animations.ContainsKey(name), name);
                Assert.True(animations[name].At(tick).Width > 0);
            }
        }

        foreach (var (power, since) in new[] { (5, 0), (5, 30), (30, 0), (30, 30) })
        {
            var hurt = new BoxFighter { HitstunTicks = 9, HitPower = power, HitTick = 1000 - since };
            Assert.Contains(FighterAnimation.Choose(hurt, 1000).Name, animations.Keys);
        }
    }

    /// <summary>When a move hits, catches someone or lets go of them.</summary>
    private static IEnumerable<(int From, int To)> ActiveTicks(Move move) =>
        move.Grab is { } grab ? [(grab.From, grab.To)]
        : move.Pummel is { } pummel ? [(pummel.At, pummel.At)]
        : move.Throw is { } thrown ? [(thrown.At, thrown.At)]
        : move.Hits.Select(hit => (hit.From, hit.To)).Concat(move.Shot is { } shot ? [(shot.At, shot.At)] : []);

    [Theory, MemberData(nameof(Ids))]
    public void AttacksWereRenderedWithTheTimingOfTheMoves(string character)
    {
        var kind = Roster.All.Single(c => c.Id == character).Kind;
        using var document = JsonDocument.Parse(Json(character));
        foreach (var id in Enum.GetValues<MoveId>().Where(id => id != MoveId.None))
        {
            var fighter = new BoxFighter { Move = id, AttackTicks = 1 };
            Assert.Equal(Moves.NameOf(id), FighterAnimation.Choose(fighter, 10).Name);

            var move = Moves.Get(id, kind);
            if ((move.Charge is { Ends: false } charge ? charge.From : move.Rest?.From) is { } waits)
            {
                fighter = fighter with { Kind = kind, AttackTicks = waits, Grounded = true, SpecialHeld = true };
                Assert.Contains(FighterAnimation.Choose(fighter, 10).Name, Load(character).Keys);
                Assert.EndsWith("Hold", FighterAnimation.Choose(fighter, 10).Name);
            }

            var rendered = document.RootElement.GetProperty("animations").GetProperty(Moves.NameOf(id));
            var times = rendered.GetProperty("hits").EnumerateArray().Select(hit => (hit[0].GetInt32(), hit[1].GetInt32()));
            var isCurrent = rendered.GetProperty("length").GetInt32() == move.Ticks
                && rendered.GetProperty("chargeAt").GetInt32() == move.ChargeAt
                && times.SequenceEqual(ActiveTicks(move));
            Assert.True(isCurrent, $"The timing of {id} has changed. Run: python tools/render_sprites.py {character}");
        }
    }

    [Fact]
    public void TheSmokeRisesFromInsideThePicture()
    {
        foreach (var frame in Load("base").Values.SelectMany(animation => animation.Frames))
        {
            var (x, y) = frame.Spot!.Value;
            Assert.InRange(x, frame.OffsetX, frame.OffsetX + frame.Width);
            Assert.InRange(y, frame.OffsetY, frame.OffsetY + frame.Height);
        }
    }
}
