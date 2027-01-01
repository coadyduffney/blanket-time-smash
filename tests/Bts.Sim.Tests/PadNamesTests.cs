using Bts.Game;

namespace Bts.Sim.Tests;

public class PadNamesTests
{
    [Theory]
    [InlineData("Xbox 360 Controller", "Xbox controller", "A", "RB", "Menu")]
    [InlineData("Microsoft X-Box 360 pad 0", "Xbox controller", "A", "RB", "Menu")]
    [InlineData("PS4 Controller", "PlayStation controller", "Cross", "R1", "Options")]
    [InlineData("DualSense Wireless Controller", "PlayStation controller", "Cross", "R1", "Options")]
    [InlineData("Nintendo Switch Pro Controller", "Nintendo controller", "B", "R", "+")]
    [InlineData("Steam Virtual Gamepad", "controller", "A", "RB", "Menu")]
    [InlineData("", "controller", "A", "RB", "Menu")]
    public void A_controller_gets_the_names_that_are_printed_on_it(
        string name, string device, string bottom, string rightBumper, string menu)
    {
        var pad = PadNames.For(name);

        Assert.Equal((device, bottom, rightBumper, menu), (pad.Device, pad.Bottom, pad.RightBumper, pad.Menu));
    }
}
