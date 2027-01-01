using Godot;

namespace Bts.Game;

/// <summary>Plays the files in the sounds folder. Main adds the one instance; anything may ask it for a sound.</summary>
public sealed partial class Sounds : Node
{
    private const int MaxAtOnce = 24;

    /// <summary>Each play differs by up to this much in pitch, so that repeats do not sound mechanical.</summary>
    private const float PitchSpread = 0.06f;

    private static Sounds? _instance;

    private readonly Dictionary<string, AudioStream[]> _versions = [];
    private readonly Dictionary<string, int> _lastVersion = [];
    private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[MaxAtOnce];
    private int _next;

    public override void _Ready()
    {
        _instance = this;
        AudioServer.AddBusEffect(0, new AudioEffectHardLimiter()); // Many hits at once must not distort.
        for (var i = 0; i < MaxAtOnce; i++)
            AddChild(_players[i] = new AudioStreamPlayer());
    }

    /// <summary>Plays one of the versions of a sound, never the same one twice in a row if there are more.</summary>
    public static void Play(string name, float volumeDb = 0, float pitch = 1) =>
        _instance?.PlayVersion(name, volumeDb, pitch);

    private void PlayVersion(string name, float volumeDb, float pitch)
    {
        if (!_versions.TryGetValue(name, out var versions))
            _versions[name] = versions = LoadVersions(name);
        if (versions.Length == 0)
            return;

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
