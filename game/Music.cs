using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>
/// Plays the looping tracks in the music folder, which tools/make_music.py writes. Main adds the one instance. A track
/// is several stems played in step; battle tracks hold back the synth stem until the match gets tense.
/// </summary>
public sealed partial class Music : Node
{
    public const string Menu = "menu";

    private static readonly string[] Battles = ["battle_1", "battle_2"];

    private static readonly Dictionary<string, string[]> Stems = new()
    {
        [Menu] = ["drums", "bass", "keys", "lead"],
        ["battle_1"] = ["drums", "bass", "guitar", "synth", "lead"],
        ["battle_2"] = ["drums", "bass", "guitar", "synth", "lead"],
    };

    /// <summary>The stem that joins in when a match gets tense.</summary>
    private const string TenseStem = "synth";

    /// <summary>Music sits under the sounds of the match.</summary>
    private const float BusDb = -7;
    private const float Silent = -60;
    private const double CrossfadeSeconds = 1.2;
    private const double LayerSeconds = 2.5;
    private const int TenseSeconds = 30;

    private const string BusName = "Music";
    private const string SettingsFile = "user://settings.cfg";

    private static Music? _instance;
    private static bool _isOn = true;

    /// <summary>Set once the game is quitting: no track starts after that.</summary>
    private static bool _isSilenced;

    private readonly Dictionary<string, AudioStreamSynchronized?> _tracks = [];
    private readonly List<AudioStreamWav> _wavs = [];
    private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[2];
    private int _current;
    private string? _track;
    private bool _isTense;
    private Tween? _fade;
    private Tween? _layer;
    private bool _hasWarned;

    /// <summary>Counts requests, so that a delayed one is dropped if another came after it.</summary>
    private int _request;

    public override void _Ready()
    {
        _instance = this;
        var bus = AudioServer.BusCount;
        AudioServer.AddBus();
        AudioServer.SetBusName(bus, BusName);
        AudioServer.SetBusSend(bus, "Master"); // So the volume setting applies to music too.
        AudioServer.SetBusVolumeDb(bus, BusDb);
        for (var i = 0; i < _players.Length; i++)
            AddChild(_players[i] = new AudioStreamPlayer { Bus = BusName });

        var settings = new ConfigFile();
        settings.Load(SettingsFile); // Without a file this leaves the settings empty, which gives the default.
        _isOn = settings.GetValue("sound", "music", true).AsBool();
        AudioServer.SetBusMute(bus, !_isOn);
    }

    /// <summary>
    /// Whether the music can be heard. It plays on silently while it is off, so that turning it on again always
    /// brings in the right track. Setting it also saves it for the next start.
    /// </summary>
    public static bool IsOn
    {
        get => _isOn;
        set
        {
            _isOn = value;
            AudioServer.SetBusMute(AudioServer.GetBusIndex(BusName), !value);
            var settings = new ConfigFile();
            settings.Load(SettingsFile);
            settings.SetValue("sound", "music", value);
            if (settings.Save(SettingsFile) != Error.Ok)
                GD.PushWarning("The choice of music could not be saved.");
        }
    }

    public override void _ExitTree()
    {
        Silence();
        // C# holds its own reference to each resource until it is disposed.
        foreach (var track in _tracks.Values)
            track?.Dispose();
        foreach (var wav in _wavs)
            wav.Dispose();
        _tracks.Clear();
        _wavs.Clear();
        _instance = null;
    }

    /// <summary>Fades over to a track from the start, unless it is already playing.</summary>
    /// <param name="afterSeconds">Waits this long first. Any change to the music in the meantime cancels it.</param>
    public static void Play(string track, double afterSeconds = 0)
    {
        var music = _instance;
        if (_isSilenced || music is null)
            return;
        var request = ++music._request;
        if (afterSeconds <= 0)
        {
            music.FadeTo(track);
            return;
        }
        music.GetTree().CreateTimer(afterSeconds).Timeout += () =>
        {
            if (request == music._request && !_isSilenced && _instance == music)
                music.FadeTo(track);
        };
    }

    /// <summary>One of the battle tracks, picked at random.</summary>
    public static string RandomBattle() => Battles[GD.RandRange(0, Battles.Length - 1)];

    /// <summary>Stops the music at once, lets go of it, and starts no more, for quitting.</summary>
    public static void Silence()
    {
        _isSilenced = true;
        if (_instance is null)
            return;
        _instance._fade?.Kill();
        _instance._layer?.Kill();
        _instance._track = null;
        foreach (var player in _instance._players)
        {
            player.Stop();
            player.Stream = null;
        }
    }

    /// <summary>Fades the music out, for the moment a match ends.</summary>
    public static void Stop()
    {
        if (_instance is null)
            return;
        _instance._request++;
        _instance.FadeTo(null);
    }

    /// <summary>Brings in the tense layer while the match is close to its end. Call it every tick.</summary>
    public static void Follow(MatchState state) => _instance?.SetTense(IsTense(state));

    /// <summary>Someone is on their last life, or little time is left.</summary>
    private static bool IsTense(MatchState state)
    {
        if (state.HasEnded)
            return false;
        if (state.Rules.Ticks > 0 && state.Rules.Ticks + state.Rules.Countdown - state.Tick <= TenseSeconds * 60)
            return true;
        if (state.Rules.Lives == 0)
            return false;
        for (var i = 0; i < state.PlayerCount; i++)
        {
            ref readonly var fighter = ref state.Fighters[i];
            if (fighter.Active && state.Rules.Lives - fighter.Falls <= 1)
                return true;
        }
        return false;
    }

    private void FadeTo(string? track)
    {
        if (track == _track)
            return;
        _track = track;
        _fade?.Kill();
        _layer?.Kill();
        _fade = CreateTween().SetParallel();
        _players[1 - _current].Stop(); // Still fading out if the last change was cut short.

        var old = _players[_current];
        if (old.Playing)
            _fade.TweenProperty(old, "volume_db", Silent, CrossfadeSeconds);

        var stream = track is null ? null : Load(track);
        if (stream is not null)
        {
            _isTense = false;
            for (var i = 0; i < stream.StreamCount; i++)
                stream.SetSyncStreamVolume(i, Stems[track!][i] == TenseStem ? Silent : 0);
            _current = 1 - _current;
            var next = _players[_current];
            next.Stream = stream;
            next.VolumeDb = Silent;
            next.Play();
            _fade.TweenProperty(next, "volume_db", 0f, CrossfadeSeconds);
        }
        _fade.Chain().TweenCallback(Callable.From(old.Stop));
    }

    private void SetTense(bool isTense)
    {
        if (isTense == _isTense || _track is null || !Stems.TryGetValue(_track, out var stems)
            || _players[_current].Stream is not AudioStreamSynchronized stream)
            return;
        var index = Array.IndexOf(stems, TenseStem);
        if (index < 0)
            return;
        _isTense = isTense;
        _layer?.Kill();
        _layer = CreateTween();
        _layer.TweenMethod(
            Callable.From<float>(db => stream.SetSyncStreamVolume(index, db)),
            stream.GetSyncStreamVolume(index), isTense ? 0f : Silent, LayerSeconds);
    }

    /// <summary>The stems of a track played in step, each looping over its whole length; null if any is missing.</summary>
    private AudioStreamSynchronized? Load(string track)
    {
        if (_tracks.TryGetValue(track, out var loaded))
            return loaded;

        var stems = Stems[track];
        var stream = new AudioStreamSynchronized { StreamCount = stems.Length };
        for (var i = 0; i < stems.Length; i++)
        {
            var path = $"res://music/{track}_{stems[i]}.wav";
            if (!ResourceLoader.Exists(path))
            {
                if (!_hasWarned)
                    GD.PushWarning($"There is no {path}, so there is no music. Run: python tools/make_music.py");
                _hasWarned = true;
                return _tracks[track] = null;
            }

            var wav = GD.Load<AudioStreamWav>(path);
            _wavs.Add(wav);
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wav.LoopBegin = 0;
            wav.LoopEnd = (int)Math.Round(wav.GetLength() * wav.MixRate);
            stream.SetSyncStream(i, wav);
        }
        return _tracks[track] = stream;
    }
}
