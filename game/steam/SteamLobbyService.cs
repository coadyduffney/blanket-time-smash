using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.InteropServices;
using Bts.Lobby;
using Steamworks;
using Channel = Bts.Lobby.Channel;

namespace Bts.Game;

/// <summary>
/// Lobbies and connections through Steam, which finds a way through everyone's router. Steam is only started
/// when someone first wants to play online, and can also be opened later than the game.
/// </summary>
/// <param name="version">Only copies with the same one can play together.</param>
/// <param name="libraryFolders">Where Steam's own library may be.</param>
internal sealed class SteamLobbyService(string version, params string[] libraryFolders) : ILobbyService
{
    /// <summary>Valve's public ID for trying things out. Steam shows it as the game Spacewar.</summary>
    private const string AppId = "480";

    private const int MaxMembers = 8;

    /// <summary>
    /// Steam's search leaves out lobbies without room. With more room than we use, whoever finds a lobby full
    /// can be told so.
    /// </summary>
    private const int SteamMembers = MaxMembers + 2;

    private const string MarkKey = "bts";
    private const string MarkValue = "1";
    private const string VersionKey = "bts_ver";
    private const string CodeKey = "bts_code";
    private const string PlayingKey = "bts_playing";

    private const int QualityEveryMs = 500;

    /// <summary>Steam sometimes never answers, and the player must not wait forever.</summary>
    private const int AnswerMs = 10000;

    /// <summary>Short breaks heal by themselves. After a longer one Steam has closed the lobby.</summary>
    private const int OfflineMs = 30000;

    /// <summary>Takes one message at a time. Its length must be exactly the number asked for.</summary>
    private readonly IntPtr[] _pointer = new IntPtr[1];
    private readonly Dictionary<ulong, (ConnectionQuality Quality, long AtMs)> _qualities = [];

    /// <summary>Steam only keeps weak hold of these.</summary>
    private readonly List<IDisposable> _callbacks = [];
    private readonly HashSet<object> _requests = [];

    private bool _hasResolver;
    private bool _isStarted;
    private bool _hasSteamQuit;
    private CSteamID _lobby;
    private ulong[] _members = [];
    private long _nowMs;
    private long? _offlineSinceMs;

    /// <summary>When the first update after asking for a lobby was.</summary>
    private long? _askedMs;

    /// <summary>Counts what was asked for, so that a late answer to something given up on is recognised.</summary>
    private int _attempt;

    public LobbyStatus Status { get; private set; }
    public LobbyError Error { get; private set; }
    public ulong LocalId { get; private set; }
    public string Code { get; private set; } = "";
    public IReadOnlyList<ulong> Members => _members;
    public ulong Owner { get; private set; }

    public string NameOf(ulong member)
    {
        if (!_isStarted)
            return "Player";

        var name = member == LocalId
            ? SteamFriends.GetPersonaName()
            : SteamFriends.GetFriendPersonaName(new CSteamID(member));
        name = string.Concat(name.Where(c => !char.IsControl(c))).Trim();
        return name is "" or "[unknown]" ? "Player" : name; // Steam takes a moment to learn a stranger's name.
    }

    public ConnectionQuality ConnectionTo(ulong member)
    {
        if (!_isStarted || member == LocalId)
            return default;
        if (_qualities.TryGetValue(member, out var known) && _nowMs - known.AtMs < QualityEveryMs)
            return known.Quality;

        var identity = IdentityOf(member);
        var state = SteamNetworkingMessages.GetSessionConnectionInfo(ref identity, out var info, out var status);
        var quality = state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected && status.m_nPing >= 0
            ? new ConnectionQuality(
                status.m_nPing, (info.m_nFlags & Constants.k_nSteamNetworkConnectionInfoFlags_Relayed) != 0)
            : default;
        _qualities[member] = (quality, _nowMs);
        return quality;
    }

    public void Host()
    {
        if (!TryBegin())
            return;

        var attempt = _attempt;
        Request<LobbyCreated_t>(
            SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, SteamMembers),
            (result, hasFailed) =>
            {
                var lobby = new CSteamID(result.m_ulSteamIDLobby);
                var isCreated = !hasFailed && result.m_eResult == EResult.k_EResultOK;
                if (attempt != _attempt)
                {
                    if (isCreated)
                        SteamMatchmaking.LeaveLobby(lobby);
                    return;
                }

                if (!isCreated)
                {
                    Close(LobbyError.Offline);
                    return;
                }

                var code = JoinCode.Create(Random.Shared);
                SteamMatchmaking.SetLobbyData(lobby, VersionKey, version);
                SteamMatchmaking.SetLobbyData(lobby, CodeKey, code);
                SteamMatchmaking.SetLobbyData(lobby, MarkKey, MarkValue);
                Enter(lobby, code);
            });
    }

    public void Join(string code)
    {
        if (!TryBegin())
            return;

        // Many others use the same test ID, hence the mark.
        SteamMatchmaking.AddRequestLobbyListStringFilter(MarkKey, MarkValue, ELobbyComparison.k_ELobbyComparisonEqual);
        SteamMatchmaking.AddRequestLobbyListStringFilter(CodeKey, code, ELobbyComparison.k_ELobbyComparisonEqual);
        SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
        var attempt = _attempt;
        Request<LobbyMatchList_t>(SteamMatchmaking.RequestLobbyList(), (result, hasFailed) =>
        {
            if (attempt != _attempt)
                return;

            if (hasFailed)
            {
                Close(LobbyError.Offline);
                return;
            }

            if (result.m_nLobbiesMatching == 0)
            {
                Close(LobbyError.NotFound);
                return;
            }

            var lobby = SteamMatchmaking.GetLobbyByIndex(0);
            if (SteamMatchmaking.GetLobbyData(lobby, VersionKey) != version)
                Close(LobbyError.WrongVersion);
            else if (SteamMatchmaking.GetNumLobbyMembers(lobby) >= MaxMembers)
                Close(LobbyError.Full);
            else if (SteamMatchmaking.GetLobbyData(lobby, PlayingKey) == MarkValue)
                Close(LobbyError.Playing);
            else
                JoinFound(lobby, code);
        });
    }

    public void Leave() => Close(LobbyError.None);

    public void SetPlaying(bool isPlaying)
    {
        if (Status == LobbyStatus.Open)
            SteamMatchmaking.SetLobbyData(_lobby, PlayingKey, isPlaying ? MarkValue : "0");
    }

    public void Update(long nowMs)
    {
        _nowMs = nowMs;
        if (!_isStarted)
            return;

        SteamAPI.RunCallbacks();
        if (_hasSteamQuit)
        {
            Stop(Status == LobbyStatus.Closed ? Error : LobbyError.Lost);
            return;
        }

        if (Status == LobbyStatus.Opening)
        {
            _askedMs ??= nowMs;
            if (nowMs - _askedMs > AnswerMs)
                Close(LobbyError.Offline);
        }

        if (Status != LobbyStatus.Open)
            return;

        _offlineSinceMs = SteamUser.BLoggedOn() ? null : _offlineSinceMs ?? nowMs;
        ReadMembers();
        if (!_members.Contains(LocalId) || nowMs - _offlineSinceMs > OfflineMs)
            Close(LobbyError.Lost);
    }

    public void Send(ulong member, Channel channel, ReadOnlySpan<byte> data, bool reliable)
    {
        if (!_isStarted || member == LocalId || !_members.Contains(member))
            return;

        // No Nagle: these messages are small, and each is already as full as it gets.
        var flags = (reliable ? Constants.k_nSteamNetworkingSend_ReliableNoNagle : Constants.k_nSteamNetworkingSend_UnreliableNoNagle)
            | Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession;
        var identity = IdentityOf(member);
        var copy = GCHandle.Alloc(data.ToArray(), GCHandleType.Pinned);
        try
        {
            SteamNetworkingMessages.SendMessageToUser(
                ref identity, copy.AddrOfPinnedObject(), (uint)data.Length, flags, (int)channel);
        }
        finally
        {
            copy.Free();
        }
    }

    public bool TryReceive(Channel channel, out ulong member, [MaybeNullWhen(false)] out byte[] data)
    {
        while (_isStarted && SteamNetworkingMessages.ReceiveMessagesOnChannel((int)channel, _pointer, _pointer.Length) == 1)
        {
            try
            {
                var message = Marshal.PtrToStructure<SteamNetworkingMessage_t>(_pointer[0]);
                member = message.m_identityPeer.GetSteamID64();
                if (!_members.Contains(member))
                    continue;

                data = new byte[message.m_cbSize];
                Marshal.Copy(message.m_pData, data, 0, data.Length);
                return true;
            }
            finally
            {
                SteamNetworkingMessage_t.Release(_pointer[0]);
            }
        }

        member = 0;
        data = null;
        return false;
    }

    public void Dispose() => Stop(LobbyError.None);

    private static SteamNetworkingIdentity IdentityOf(ulong member)
    {
        var identity = new SteamNetworkingIdentity();
        identity.SetSteamID64(member);
        return identity;
    }

    /// <summary>Leaves the old lobby and makes sure that Steam is there for a new one.</summary>
    private bool TryBegin()
    {
        Leave();
        if (!_isStarted && !TryStart())
        {
            Error = LobbyError.Unavailable;
            return false;
        }

        if (!SteamUser.BLoggedOn())
        {
            Error = LobbyError.Offline;
            return false;
        }

        Status = LobbyStatus.Opening;
        _askedMs = null;
        return true;
    }

    private bool TryStart()
    {
        // Instead of a steam_appid.txt, which would have to be in whatever folder the game is started from.
        SetAppId();
        if (!_hasResolver)
        {
            // Godot keeps no note of which folder the game's code came from, so the system would not look there.
            NativeLibrary.SetDllImportResolver(typeof(SteamAPI).Assembly, FindLibrary);
            _hasResolver = true;
        }

        try
        {
            if (SteamAPI.InitEx(out var problem) != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
            {
                Console.WriteLine($"Steam did not start: {problem}");
                return false;
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException or BadImageFormatException)
        {
            Console.WriteLine($"Steam's library did not load: {exception.Message}");
            return false;
        }

        _isStarted = true;
        _hasSteamQuit = false;
        LocalId = SteamUser.GetSteamID().m_SteamID;
        SteamNetworkingUtils.InitRelayNetworkAccess(); // Takes a few seconds, so it starts before anyone joins.
        _callbacks.Add(Callback<SteamNetworkingMessagesSessionRequest_t>.Create(AcceptMember));
        _callbacks.Add(Callback<SteamShutdown_t>.Create(_ => _hasSteamQuit = true));
        return true;
    }

    private static void SetAppId()
    {
        const string name = "SteamAppId";
        if (OperatingSystem.IsWindows())
            Environment.SetEnvironmentVariable(name, AppId);
        else
            SetNativeVariable(name, AppId, overwrite: 1); // .NET would keep it to itself there.
    }

    [DllImport("libc", EntryPoint = "setenv")]
    private static extern int SetNativeVariable(string name, string value, int overwrite);

    private IntPtr FindLibrary(string name, Assembly assembly, DllImportSearchPath? searchPath)
    {
        var file = OperatingSystem.IsWindows() ? $"{name}.dll" : $"lib{name}.so";
        foreach (var folder in libraryFolders)
        {
            if (NativeLibrary.TryLoad(Path.Combine(folder, file), out var library))
                return library;
        }

        return IntPtr.Zero; // Leaves it to the normal search.
    }

    private void Stop(LobbyError error)
    {
        if (!_isStarted)
            return;

        Close(error);
        _callbacks.ForEach(callback => callback.Dispose());
        _callbacks.Clear();
        _requests.Clear();
        SteamAPI.Shutdown();
        _isStarted = false;
    }

    /// <summary>Only those in the lobby may send us anything.</summary>
    private void AcceptMember(SteamNetworkingMessagesSessionRequest_t request)
    {
        if (Status != LobbyStatus.Open)
            return;

        ReadMembers(); // They may have joined just now.
        var identity = request.m_identityRemote;
        if (_members.Contains(identity.GetSteamID64()))
            SteamNetworkingMessages.AcceptSessionWithUser(ref identity);
    }

    private void JoinFound(CSteamID lobby, string code)
    {
        var attempt = _attempt;
        Request<LobbyEnter_t>(SteamMatchmaking.JoinLobby(lobby), (result, hasFailed) =>
        {
            var response = (EChatRoomEnterResponse)result.m_EChatRoomEnterResponse;
            var hasEntered = !hasFailed && response == EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
            if (attempt != _attempt)
            {
                if (hasEntered)
                    SteamMatchmaking.LeaveLobby(lobby);
                return;
            }

            if (!hasEntered)
            {
                Close(hasFailed ? LobbyError.Offline
                    : response == EChatRoomEnterResponse.k_EChatRoomEnterResponseFull ? LobbyError.Full
                    : LobbyError.NotFound); // It closed in the meantime.
                return;
            }

            Enter(lobby, code);
            if (_members.Length > MaxMembers)
                Close(LobbyError.Full); // Someone else was quicker.
        });
    }

    private void Enter(CSteamID lobby, string code)
    {
        _lobby = lobby;
        Code = code;
        Status = LobbyStatus.Open;
        Error = LobbyError.None;
        _offlineSinceMs = null;
        ReadMembers();
    }

    private void Close(LobbyError error)
    {
        _attempt++;
        if (Status == LobbyStatus.Open)
            SteamMatchmaking.LeaveLobby(_lobby);
        _members = [];
        _qualities.Clear();
        Owner = 0;
        Code = "";
        Status = LobbyStatus.Closed;
        Error = error;
    }

    private void ReadMembers()
    {
        var count = SteamMatchmaking.GetNumLobbyMembers(_lobby);
        if (_members.Length != count)
            _members = new ulong[count];
        for (var i = 0; i < count; i++)
            _members[i] = SteamMatchmaking.GetLobbyMemberByIndex(_lobby, i).m_SteamID;
        Owner = SteamMatchmaking.GetLobbyOwner(_lobby).m_SteamID;
    }

    /// <summary>Waits for Steam's answer, which comes during an <see cref="Update"/>.</summary>
    private void Request<T>(SteamAPICall_t call, CallResult<T>.APIDispatchDelegate answer)
    {
        CallResult<T>? request = null;
        request = CallResult<T>.Create((result, hasFailed) =>
        {
            _requests.Remove(request!);
            answer(result, hasFailed);
        });
        _requests.Add(request);
        request.Set(call);
    }
}
