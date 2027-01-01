namespace Bts.Game;

/// <summary>
/// What is printed on a controller. Godot tells buttons apart by where they are, so a button does the same on every
/// controller and only its name differs.
/// </summary>
/// <param name="Device">What to call the controller as a whole.</param>
/// <param name="Bottom">The lowest of the four buttons on the right, and so on around them.</param>
public sealed record PadNames(
    string Device, string Bottom, string Right, string Left, string Top,
    string LeftBumper, string RightBumper, string LeftTrigger, string RightTrigger, string Menu, string View)
{
    private static readonly PadNames Xbox = new("Xbox controller", "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "Menu", "View");

    private static readonly PadNames PlayStation = new(
        "PlayStation controller", "Cross", "Circle", "Square", "Triangle", "L1", "R1", "L2", "R2", "Options", "Create");

    private static readonly PadNames Nintendo = new(
        "Nintendo controller", "B", "A", "Y", "X", "L", "R", "ZL", "ZR", "+", "-");

    /// <param name="name">What the system calls the controller. Most that it does not know copy the Xbox layout.</param>
    public static PadNames For(string name)
    {
        bool Has(params string[] parts) => parts.Any(part => name.Contains(part, StringComparison.OrdinalIgnoreCase));

        if (Has("PS4", "DualShock"))
            return PlayStation with { View = "Share" };
        if (Has("PS3", "PS5", "DualSense", "PlayStation", "Sony"))
            return PlayStation;
        if (Has("Nintendo", "Joy-Con", "Switch Pro"))
            return Nintendo;
        return Has("Xbox", "X-Box", "XInput") ? Xbox : Xbox with { Device = "controller" };
    }
}
