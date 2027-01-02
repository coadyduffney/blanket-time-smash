using System.Buffers.Binary;

namespace Bts.Sim.Tests;

public class StageTests
{
    public static TheoryData<StageId> Stages => new(Enum.GetValues<StageId>());

    private static Fix F(int value) => Fix.FromInt(value);

    /// <summary>Everyone gets everywhere with single jumps, and nobody needs more than one platform at a time.</summary>
    [Theory, MemberData(nameof(Stages))]
    public void EveryoneCanJumpToEveryPlatform(StageId id)
    {
        Surface[] surfaces = Stage.Get(id).Surfaces;
        foreach (FighterKind kind in Enum.GetValues<FighterKind>())
        {
            int height = JumpHeight(kind);
            foreach (Surface platform in surfaces.Skip(1))
            {
                Assert.Contains(surfaces, from =>
                    from.Y < platform.Y && from.Y + height > platform.Y
                    && Math.Abs(from.X - platform.X) - from.HalfWidth - platform.HalfWidth < 120);
            }
        }
    }

    [Theory, MemberData(nameof(Stages))]
    public void EverythingIsInsideTheBoundary(StageId id)
    {
        Stage stage = Stage.Get(id);
        Assert.Equal(new Surface(0, 0, stage.FloorHalfWidth), stage.Surfaces[0]);
        Assert.All(stage.Surfaces, surface =>
        {
            Assert.True(Math.Abs(surface.X) + surface.HalfWidth <= stage.FloorHalfWidth);
            Assert.True(surface.Y + BoxRules.BoxHeight < stage.ReturnHeight);
        });
        Assert.True(stage.ReturnHeight + 250 < stage.BoundaryTop);
    }

    [Theory, MemberData(nameof(Stages))]
    public void EveryoneStartsOnTheFloorOfTheirStage(StageId id)
    {
        var state = MatchState.Create(8, 1, default, default, id);
        for (int tick = 0; tick < 60; tick++) Simulation.Step(state, new InputFrame[8]);

        Assert.All(state.Fighters, fighter => Assert.True(fighter.Grounded && fighter.Pos.Y == F(0) && fighter.Falls == 0));
        Assert.Equal(-state.Fighters[0].Pos.X, state.Fighters[7].Pos.X);
        Assert.Equal(F(state.Stage.SpawnHalfWidth), state.Fighters[7].Pos.X);
    }

    [Theory, MemberData(nameof(Stages))]
    public void TheLedgeIsAtTheEndOfTheFloor(StageId id)
    {
        var state = MatchState.Create(1, 1, default, default, id);
        ref BoxFighter fighter = ref state.Fighters[0];
        fighter.Pos = new FixVec2(state.Stage.FloorEdge + F(30), F(20));
        Movement.LeaveGround(ref fighter);
        for (int tick = 0; tick < 30 && fighter.Motion != Motion.LedgeHang; tick++) Simulation.Step(state, new InputFrame[1]);

        Assert.Equal(Motion.LedgeHang, fighter.Motion);
        Assert.Equal(state.Stage.FloorEdge + F(BoxRules.BoxWidth / 2), fighter.Pos.X);
    }

    [Theory, MemberData(nameof(Stages))]
    public void TheBoundaryCostsALife(StageId id)
    {
        Assert.Equal(0, FallsAt(id, Stage.Get(id).BoundaryX - 5, 0));
        Assert.Equal(1, FallsAt(id, Stage.Get(id).BoundaryX + 5, 0));
        Assert.Equal(0, FallsAt(id, 0, Stage.Get(id).BoundaryTop - 5));
        Assert.Equal(1, FallsAt(id, 0, Stage.Get(id).BoundaryTop + 5));
    }

    /// <summary>The game puts these pictures where the floor is by their size alone.</summary>
    [Theory]
    [InlineData(StageId.Fort, "fort")]
    [InlineData(StageId.DriveThru, "drive-thru")]
    [InlineData(StageId.Bog, "bog")]
    [InlineData(StageId.Sauce, "sauce")]
    [InlineData(StageId.ThreeAm, "three-am")]
    [InlineData(StageId.Garage, "garage")]
    [InlineData(StageId.PowShed, "pow-shed")]
    [InlineData(StageId.Arena, "arena")]
    [InlineData(StageId.Colosseum, "colosseum")]
    [InlineData(StageId.RingOfLaw, "ring-of-law")]
    [InlineData(StageId.LumbyCastle, "lumby-castle")]
    [InlineData(StageId.Wildy, "wildy")]
    [InlineData(StageId.PartyRoom, "party-room")]
    public void ThePicturesFitTheStage(StageId id, string folder)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "BlanketTimeSmash.sln"))) root = root.Parent;
        string pictures = Path.Combine(root!.FullName, "game", "stages", folder);

        Assert.Equal((2880, 1650), SizeOf(Path.Combine(pictures, "background.png")));
        (int width, int height) = SizeOf(Path.Combine(pictures, "stage.png"));
        Assert.Equal(2 * 2 * (Stage.Get(id).FloorHalfWidth + 60), width); // Two pixels per unit.
        Assert.True(height >= 2 * (150 + Stage.Get(id).Surfaces.Max(surface => surface.Y)));
    }

    /// <summary>The first thing in a PNG file is how large it is.</summary>
    private static (int Width, int Height) SizeOf(string file)
    {
        ReadOnlySpan<byte> data = File.ReadAllBytes(file);
        return (BinaryPrimitives.ReadInt32BigEndian(data[16..]), BinaryPrimitives.ReadInt32BigEndian(data[20..]));
    }

    private static int FallsAt(StageId id, int x, int y)
    {
        var state = MatchState.Create(1, 1, default, default, id);
        state.Fighters[0].Pos = new FixVec2(F(x), F(y));
        Movement.LeaveGround(ref state.Fighters[0]);
        Simulation.Step(state, new InputFrame[1]);
        return state.Fighters[0].Falls;
    }

    private static int JumpHeight(FighterKind kind)
    {
        var state = MatchState.Create(1, 1, default, [kind], StageId.ThreeAm);
        int highest = 0;
        for (int tick = 0; tick < 60; tick++)
        {
            Simulation.Step(state, [new InputFrame(0, 0, Buttons.Jump)]);
            highest = Math.Max(highest, state.Fighters[0].Pos.Y.ToIntFloor());
        }
        return highest;
    }
}
