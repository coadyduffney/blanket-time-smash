using Godot;

namespace Bts.Game;

/// <summary>What the fight listens to.</summary>
internal enum InputChoice
{
    /// <summary>Everything. The screens explain whatever was used last.</summary>
    Auto,
    Keyboard,
    Controller,
}

/// <summary>
/// Knows whether the player uses the keyboard or a controller, and says so when that changes. Main adds the one
/// instance. The player can also choose one of the two, and then the fight ignores the other. Menus always listen to
/// both, so that nobody can lock themselves out.
/// </summary>
internal sealed partial class InputDevices : CanvasLayer
{
    private const string SettingsFile = "user://settings.cfg";

    /// <summary>A worn stick is never quite still, and that does not count as using it.</summary>
    private const float UsedZone = 0.5f;
    private const double NoticeSeconds = 2;
    private const double FadeSeconds = 0.3;

    /// <summary>Everything that <see cref="LocalInput"/> reads.</summary>
    private static readonly StringName[] FightActions =
    [
        "move_left", "move_right", "move_up", "move_down", "walk", "jump", "attack", "special", "shield", "grab",
        "smash", "smash_left", "smash_right", "smash_up", "smash_down",
    ];

    private static InputDevices? _instance;
    private static InputChoice _choice;

    /// <summary>Whether a controller was used last, and which one.</summary>
    private static bool _wasPad;
    private static int _pad;

    private readonly Dictionary<StringName, Godot.Collections.Array<InputEvent>> _allEvents = [];
    private readonly Label _notice = Look.Label("", Look.PlainBold, 15, Look.Paper);
    private readonly CopyFilter _copies = new();
    private InputChoice _applied = InputChoice.Auto;
    private Tween? _noticeTween;

    /// <summary>The device in use, its name or the choice has changed.</summary>
    public static event Action? Changed;

    /// <summary>Whether to explain the controls of a controller instead of the keys.</summary>
    public static bool UsesPad => Effective == InputChoice.Controller || (Effective == InputChoice.Auto && _wasPad);

    /// <summary>
    /// Whether the last press came from a controller, whatever the fight listens to. Menus that differ go by this.
    /// </summary>
    public static bool WasPad => _wasPad;

    /// <summary>
    /// Whether the press that is being handled is one that came before, from the copy of a controller that Steam adds.
    /// Anything that counts presses has to skip those.
    /// </summary>
    public static bool IsCopy { get; private set; }

    /// <summary>The names of the buttons on the controller that is in use, or that would be.</summary>
    public static PadNames Pad => PadNames.For(PadName);

    /// <summary>What the system calls that controller. Empty if there is none.</summary>
    public static string PadName => Input.GetJoyName(CurrentPad);

    /// <summary>What to call the device in use in the middle of a sentence.</summary>
    public static string DeviceName => UsesPad ? Pad.Device : "keyboard";

    /// <summary>What the fight should listen to. Setting it also saves it for the next start.</summary>
    public static InputChoice Choice
    {
        get => _choice;
        set
        {
            _choice = value;
            _instance?.Apply();
            var settings = new ConfigFile();
            settings.Load(SettingsFile);
            settings.SetValue("input", "device", (int)value);
            if (settings.Save(SettingsFile) != Error.Ok)
                GD.PushWarning("The choice of controls could not be saved.");
            Changed?.Invoke();
        }
    }

    /// <summary>Without a controller, only listening to one would leave the player with nothing.</summary>
    private static InputChoice Effective =>
        _choice == InputChoice.Controller && !HasPad ? InputChoice.Auto : _choice;

    public static bool HasPad => Input.GetConnectedJoypads().Count > 0;

    private static int CurrentPad
    {
        get
        {
            var pads = Input.GetConnectedJoypads();
            return pads.Count == 0 || pads.Contains(_pad) ? _pad : pads[0];
        }
    }

    public override void _Ready()
    {
        _instance = this;
        Layer = 10; // Above every screen.
        var ground = new StyleBoxFlat
        {
            BgColor = new Color(Look.Soot, 0.92f),
            ContentMarginLeft = 14, ContentMarginTop = 6, ContentMarginRight = 14, ContentMarginBottom = 7,
        };
        ground.SetCornerRadiusAll(4);
        _notice.AddThemeStyleboxOverride("normal", ground);
        _notice.Visible = false;
        AddChild(_notice);

        foreach (var action in FightActions)
            _allEvents[action] = InputMap.ActionGetEvents(action);
        var settings = new ConfigFile();
        settings.Load(SettingsFile); // Without a file this leaves the settings empty, which gives the default.
        var saved = (InputChoice)settings.GetValue("input", "device", (int)InputChoice.Auto).AsInt32();
        _choice = Enum.IsDefined(saved) ? saved : InputChoice.Auto;
        Input.JoyConnectionChanged += OnConnectionChanged;
        Apply();
    }

    public override void _ExitTree() => Input.JoyConnectionChanged -= OnConnectionChanged;

    /// <summary>Notes what is being used. Moving the mouse does not count, because a knock on the desk does that.</summary>
    public override void _Input(InputEvent @event)
    {
        IsCopy = @event is InputEventJoypadButton { Pressed: true } button
            && _copies.IsCopy((int)button.ButtonIndex, button.Device, (long)Time.GetTicksMsec());
        switch (@event)
        {
            case InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true }:
                Use(isPad: false, _pad);
                break;
            case InputEventJoypadButton { Pressed: true }:
                Use(isPad: true, @event.Device);
                break;
            case InputEventJoypadMotion motion when Math.Abs(motion.AxisValue) > UsedZone:
                Use(isPad: true, @event.Device);
                break;
        }
    }

    private void Use(bool isPad, int pad)
    {
        if (_wasPad == isPad && _pad == pad)
            return;

        var (usedPad, before) = (UsesPad, DeviceName);
        (_wasPad, _pad) = (isPad, pad);
        if (before == DeviceName)
            return;

        Changed?.Invoke();

        // Steam can add a copy of a controller. Every press then comes from both, which is not worth a notice.
        if (usedPad != UsesPad)
            ShowNotice($"Using {DeviceName}");
    }

    private void OnConnectionChanged(long device, bool isConnected)
    {
        if (!isConnected && device == _pad)
            _wasPad = false;
        Apply();
        Changed?.Invoke();
        var name = isConnected ? PadNames.For(Input.GetJoyName((int)device)).Device : "controller";
        ShowNotice($"{Capitalise(name)} {(isConnected ? "connected" : "disconnected")}");
    }

    /// <summary>Takes the keys or the buttons that the fight must ignore out of the input map, or puts them back.</summary>
    private void Apply()
    {
        if (_applied == Effective)
            return;

        _applied = Effective;
        foreach (var (action, events) in _allEvents)
        {
            // Godot remembers what is held by its place in the list, which is about to change.
            Input.ActionRelease(action);
            InputMap.ActionEraseEvents(action);
            foreach (var input in events)
            {
                var isKey = input is InputEventKey;
                if (_applied == InputChoice.Auto || isKey == (_applied == InputChoice.Keyboard))
                    InputMap.ActionAddEvent(action, input);
            }
        }
    }

    private void ShowNotice(string text)
    {
        _notice.Text = text;
        _notice.ResetSize();
        _notice.Position = new Vector2(1264, 712) - _notice.Size; // No screen has anything to read in this corner.
        _notice.Modulate = Colors.White;
        _notice.Visible = true;
        _noticeTween?.Kill();
        _noticeTween = CreateTween();
        _noticeTween.TweenInterval(NoticeSeconds);
        _noticeTween.TweenProperty(_notice, "modulate:a", 0f, FadeSeconds);
        _noticeTween.TweenCallback(Callable.From(_notice.Hide));
    }

    /// <summary>For a name at the start of a sentence.</summary>
    public static string Capitalise(string name) => char.ToUpperInvariant(name[0]) + name[1..];
}
