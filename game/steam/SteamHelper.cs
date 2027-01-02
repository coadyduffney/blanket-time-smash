using System.Diagnostics;
using Bts.Lobby;
using Godot;

namespace Bts.Game;

/// <summary>
/// Runs Steam in a second copy of the game that has no window. Steam gives the program that connects to it the
/// controller settings of its app ID, and ours belongs to Spacewar, whose settings swallow every button. Steam goes by
/// the window in front, so a helper without one takes those settings and the game keeps its controller.
/// </summary>
internal static class SteamHelper
{
    private const string Option = "--steam-helper=";

    public static ILobbyService CreateService() => new HelperLobbyService(Start);

    /// <summary>If this copy is the helper, does its work until the game is gone. Otherwise does nothing.</summary>
    /// <returns>Whether it was the helper.</returns>
    public static bool TryRun()
    {
        if (Array.Find(OS.GetCmdlineUserArgs(), argument => argument.StartsWith(Option, StringComparison.Ordinal))
            is not { } option)
        {
            return false;
        }

        // The library is with the code in a finished game, and in the repository while developing.
        var steam = new SteamLobbyService(
            BuildInfo.Compatibility, AppContext.BaseDirectory,
            ProjectSettings.GlobalizePath($"res://../lib/steam/{(OperatingSystem.IsWindows() ? "windows" : "linux")}"));
        HelperLoop.Run(steam, HelperLink.Connect(option[Option.Length..]));
        return true;
    }

    private static HelperProcess? Start(string name)
    {
        var start = new ProcessStartInfo(OS.GetExecutablePath()) { UseShellExecute = false, CreateNoWindow = true };

        // Its own log, because it would otherwise empty the one of the game.
        string[] arguments =
        [
            "--headless", "--audio-driver", "Dummy", "--log-file", $"{OS.GetUserDataDir()}/logs/steam-helper.log",
        ];
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        if (!OS.HasFeature("template"))
        {
            start.ArgumentList.Add("--path");
            start.ArgumentList.Add(ProjectSettings.GlobalizePath("res://"));
        }

        start.ArgumentList.Add("--");
        start.ArgumentList.Add(Option + name);
        try
        {
            return Process.Start(start) is { } process ? new HelperProcess(process) : null;
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or IOException)
        {
            GD.PushError($"The Steam helper did not start: {exception.Message}");
            return null;
        }
    }

    private sealed class HelperProcess(Process process) : IHelperProcess
    {
        public bool HasExited => process.HasExited;

        public void Stop()
        {
            try
            {
                process.Kill();
            }
            catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // It ended by itself just now.
            }
        }
    }
}
