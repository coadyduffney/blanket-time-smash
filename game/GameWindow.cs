using Godot;

namespace Bts.Game;

/// <summary>How the game sits on the monitor.</summary>
internal enum WindowChoice
{
    Fullscreen,
    Maximized,
    Windowed,
}

/// <summary>Remembers how the player wants the window, and makes it so.</summary>
internal static class GameWindow
{
    private const string SettingsFile = "user://settings.cfg";

    /// <summary>What the game opens with, as set in project.godot. The two have to agree.</summary>
    private const WindowChoice Default = WindowChoice.Fullscreen;

    private static readonly Vector2I WindowedSize = new(1280, 720);

    private static Window? _window;
    private static WindowChoice _choice = Default;

    /// <summary>How the window should be. Setting it also saves it for the next start.</summary>
    public static WindowChoice Choice
    {
        get => _choice;
        set
        {
            _choice = value;
            Apply();
            var settings = new ConfigFile();
            settings.Load(SettingsFile);
            settings.SetValue("display", "window", (int)value);
            if (settings.Save(SettingsFile) != Error.Ok)
                GD.PushWarning("The choice of window could not be saved.");
        }
    }

    /// <summary>Gives the window the form that was saved. Main calls it once, at the start.</summary>
    public static void Start(Window window)
    {
        _window = window;
        var settings = new ConfigFile();
        settings.Load(SettingsFile); // Without a file this leaves the settings empty, which gives the default.
        var saved = (WindowChoice)settings.GetValue("display", "window", (int)Default).AsInt32();
        _choice = Enum.IsDefined(saved) ? saved : Default;
        if (_choice != Default)
            Apply();
    }

    private static void Apply()
    {
        if (_window is null)
            return;

        if (_choice == WindowChoice.Fullscreen)
        {
            _window.Mode = Window.ModeEnum.Fullscreen;
            return;
        }

        // Also before maximizing, so that the window has a sensible size to go back to.
        _window.Mode = Window.ModeEnum.Windowed;
        _window.Size = WindowedSize;
        _window.MoveToCenter();
        if (_choice == WindowChoice.Maximized)
            _window.Mode = Window.ModeEnum.Maximized;
    }
}
