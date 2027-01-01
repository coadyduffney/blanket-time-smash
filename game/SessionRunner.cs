using Bts.Rollback;
using Bts.Sim;

namespace Bts.Game;

/// <summary>Updates a session until a second after its end, so that the others surely learn of it.</summary>
internal sealed class SessionRunner(RollbackSession session)
{
    private int _ticksToGo = 60;

    public RollbackSession Session => session;

    public bool HasStopped => _ticksToGo == 0;

    public StepResult Update(InputFrame input, long nowMs)
    {
        if (HasStopped)
            return StepResult.Ended;

        // The update that finds the end comes before that last second.
        var hadEnded = session.EndReason != EndReason.None;
        var result = session.Update(input, nowMs);
        if (hadEnded)
            _ticksToGo--;
        return result;
    }
}
