using System.Diagnostics.CodeAnalysis;

namespace Bts.Lobby.Tests;

/// <summary>A lobby in memory. Members join in order, and the first one left is the host.</summary>
internal sealed class FakeLobby
{
    private readonly List<Member> _members = [];

    /// <summary>Loses every lobby message while this is set.</summary>
    public bool IsDeaf { get; set; }

    public bool IsPlaying { get; private set; }

    public Member Add(ulong id)
    {
        var member = new Member(this, id);
        _members.Add(member);
        return member;
    }

    public void Remove(Member member) => _members.Remove(member);

    internal sealed class Member(FakeLobby lobby, ulong id) : ILobbyService
    {
        private readonly Queue<(ulong From, byte[] Data)>[] _inbox = [new(), new()];

        public LobbyStatus Status => LobbyStatus.Open;
        public LobbyError Error => LobbyError.None;
        public ulong LocalId => id;
        public string Code => "ABCDE";
        public IReadOnlyList<ulong> Members => [.. lobby._members.Select(member => member.LocalId)];
        public ulong Owner => lobby._members[0].LocalId;

        public string NameOf(ulong member) => $"Player {member}";
        public ConnectionQuality ConnectionTo(ulong member) => default;
        public void Host() => throw new NotSupportedException();
        public void Join(string code) => throw new NotSupportedException();
        public void Leave() => throw new NotSupportedException();
        public void Update(long nowMs) { }
        public void Dispose() { }

        public void SetPlaying(bool isPlaying)
        {
            Assert.Equal(Owner, LocalId);
            lobby.IsPlaying = isPlaying;
        }

        public void Send(ulong member, Channel channel, ReadOnlySpan<byte> data, bool reliable)
        {
            if (!lobby.IsDeaf || channel != Channel.Lobby)
                lobby._members.Find(other => other.LocalId == member)?._inbox[(int)channel].Enqueue((id, data.ToArray()));
        }

        public bool TryReceive(Channel channel, out ulong member, [MaybeNullWhen(false)] out byte[] data)
        {
            var hasMessage = _inbox[(int)channel].TryDequeue(out var message);
            (member, data) = message;
            return hasMessage;
        }
    }
}
