using Godot;

namespace Bts.Game;

/// <summary>Plays the files in the sounds folder. Main adds the one instance; anything may ask it for a sound.</summary>
public sealed partial class Sounds : Node
{
    private const int MaxAtOnce = 24;

    /// <summary>Each play differs by up to this much in pitch, so that repeats do not sound mechanical.</summary>
    private const float PitchSpread = 0.06f;

    private const string SettingsFile = "user://settings.cfg";
    private const int DefaultVolume = 20;

    private static Sounds? _instance;
    private static int _volume;

    /// <summary>Set once the game is quitting: no sound starts after that.</summary>
    private static bool _isSilenced;

    private readonly Dictionary<string, AudioStream[]> _versions = [];
    private readonly Dictionary<string, int> _lastVersion = [];
    private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[MaxAtOnce];
    private int _next;

    public override void _Ready()
    {
        _instance = this;
        var settings = new ConfigFile();
        settings.Load(SettingsFile); // Without a file this leaves the settings empty, which gives the default.
        ApplyVolume(settings.GetValue("sound", "volume", DefaultVolume).AsInt32());
        AudioServer.AddBusEffect(0, new AudioEffectHardLimiter()); // Many hits at once must not distort.
        for (var i = 0; i < MaxAtOnce; i++)
            AddChild(_players[i] = new AudioStreamPlayer());
    }

    /// <summary>How loud everything is, from 0 to 100. Setting it also saves it for the next start.</summary>
    public static int Volume
    {
        get => _volume;
        set
        {
            ApplyVolume(value);
            var settings = new ConfigFile();
            settings.Load(SettingsFile);
            settings.SetValue("sound", "volume", _volume);
            if (settings.Save(SettingsFile) != Error.Ok)
                GD.PushWarning("The volume could not be saved.");
        }
    }

    /// <summary>Plays one of the versions of a sound, never the same one twice in a row if there are more.</summary>
    /// <returns>How many seconds it lasts, or 0 if nothing plays.</returns>
    public static double Play(string name, float volumeDb = 0, float pitch = 1) =>
        _isSilenced ? 0 : _instance?.PlayVersion(name, volumeDb, pitch) ?? 0;

    /// <summary>Stops every sound and lets go of it, and starts no more, for quitting.</summary>
    public static void Silence()
    {
        _isSilenced = true;
        if (_instance is null)
            return;
        foreach (var player in _instance._players)
        {
            player.Stop();
            player.Stream = null;
        }
    }

    private static void ApplyVolume(int volume)
    {
        _volume = Math.Clamp(volume, 0, 100);

        // Ears judge loudness by ratios, so squaring makes the steps sound more even.
        var part = _volume / 100f;
        AudioServer.SetBusVolumeLinear(0, part * part);
        AudioServer.SetBusMute(0, _volume == 0);
    }

    private double PlayVersion(string name, float volumeDb, float pitch)
    {
        if (!_versions.TryGetValue(name, out var versions))
            _versions[name] = versions = LoadVersions(name);
        if (versions.Length == 0)
            return 0;

        var version = GD.RandRange(0, versions.Length - 1);
        if (_lastVersion.TryGetValue(name, out var last) && version == last)
            version = (version + 1) % versions.Length;
        _lastVersion[name] = version;

        // Taking turns means that only the oldest sound can be cut off.
        var player = _players[_next++ % MaxAtOnce];
        player.Stream = versions[version];
        player.VolumeDb = volumeDb;
        player.PitchScale = pitch * (float)GD.RandRange(1 - PitchSpread, 1 + PitchSpread);
        player.Play();
        return player.Stream.GetLength() / player.PitchScale;
    }

    /// <summary>Loads name_1.wav, name_2.wav and so on, as many as there are.</summary>
    private static AudioStream[] LoadVersions(string name)
    {
        var versions = new List<AudioStream>();
        while (ResourceLoader.Exists($"res://sounds/{name}_{versions.Count + 1}.wav"))
            versions.Add(GD.Load<AudioStream>($"res://sounds/{name}_{versions.Count + 1}.wav"));
        if (versions.Count == 0)
            GD.PushError($"There is no sound called {name}.");
        return [.. versions];
    }
}
