namespace Bts.Lobby;

/// <summary>What the helper does: it runs the real service, and does for the game what it asks.</summary>
public static class HelperLoop
{
    /// <summary>In a lobby, every wait makes the others seem further away.</summary>
    private const int OnlineWaitMs = 1;
    private const int IdleWaitMs = 50;

    /// <summary>Names and pings have to be asked for, which is not worth doing all the time.</summary>
    private const int DetailsEveryMs = 250;

    /// <summary>Returns when the game says goodbye or is gone, and then the service is closed.</summary>
    public static void Run(ILobbyService service, HelperLink link)
    {
        var answers = 0;
        var isDone = false;
        var detailsMs = long.MinValue / 2;
        (LobbyStatus, LobbyError, ulong, int) shown = default;
        ulong[] shownMembers = [];
        byte[] shownState = [];
        while (!isDone && !link.IsClosed)
        {
            link.WaitForNews(service.Status == LobbyStatus.Closed ? IdleWaitMs : OnlineWaitMs);
            while (!isDone && link.TryTake(out var message))
                isDone = Follow(service, message, ref answers);
            if (isDone)
                break;

            var nowMs = Environment.TickCount64;
            service.Update(nowMs);
            var now = (service.Status, service.Error, service.Owner, answers);
            if (now != shown || nowMs - detailsMs >= DetailsEveryMs || !service.Members.SequenceEqual(shownMembers))
            {
                (shown, shownMembers, detailsMs) = (now, [.. service.Members], nowMs);
                var state = Describe(service, answers).Write();
                if (!state.AsSpan().SequenceEqual(shownState))
                    link.Send(shownState = state);
            }

            // After the state, so that the game already knows whoever they are from.
            if (service.Status == LobbyStatus.Open)
                PassOn(service, link);
        }

        service.Dispose();
        link.Abort();
    }

    /// <returns>Whether that was all.</returns>
    private static bool Follow(ILobbyService service, byte[] message, ref int answers)
    {
        using var reader = HelperWriter.Open(message, out var type);
        switch (type)
        {
            case HelperMessage.Host:
                answers = reader.ReadInt32();
                service.Host();
                break;
            case HelperMessage.Join:
                answers = reader.ReadInt32();
                service.Join(reader.ReadString());
                break;
            case HelperMessage.Leave:
                answers = reader.ReadInt32();
                service.Leave();
                break;
            case HelperMessage.SetPlaying:
                service.SetPlaying(reader.ReadBoolean());
                break;
            case HelperMessage.Send:
                var (member, channel, isReliable) = (reader.ReadUInt64(), (Channel)reader.ReadByte(), reader.ReadBoolean());
                service.Send(member, channel, reader.ReadRest(), isReliable);
                break;
            case HelperMessage.Goodbye:
                return true;
        }

        return false;
    }

    private static HelperState Describe(ILobbyService service, int answers) => new(
        answers, service.Status, service.Error, service.LocalId, service.Code, service.Owner,
        [.. service.Members.Select(id => new HelperMember(id, service.NameOf(id), service.ConnectionTo(id)))]);

    private static void PassOn(ILobbyService service, HelperLink link)
    {
        foreach (var channel in Enum.GetValues<Channel>())
        {
            while (service.TryReceive(channel, out var from, out var data))
            {
                link.Send(HelperWriter.Write(HelperMessage.Received, writer =>
                {
                    writer.Write(from);
                    writer.Write((byte)channel);
                    writer.Write(data);
                }));
            }
        }
    }
}
