using Shouldly;

namespace FtDSharp.Sdk.Tests;

public class ColorTests
{
    [Test]
    [Arguments("#FF8000", 255, 128, 0, 255)] // Intellisense gives nice color picker for them :)
    [Arguments("ff8000", 255, 128, 0, 255)]
    [Arguments("#F80", 255, 136, 0, 255)]
    [Arguments("#FF800040", 255, 128, 0, 64)]
    [Arguments("#F804", 255, 136, 0, 68)]
    [Arguments("  #00ff00 ", 0, 255, 0, 255)]
    public async Task Hex_reads_every_CSS_form(string hex, int r, int g, int b, int a)
    {
        Color.FromHex(hex).ShouldBe(Color.FromRgb255((byte)r, (byte)g, (byte)b, (byte)a));
        await Task.CompletedTask;
    }

    [Test]
    [Arguments("")]
    [Arguments("#")]
    [Arguments("#12345")]
    [Arguments("#GG0000")]
    [Arguments("#-12345")]
    [Arguments("#123456789")]
    public async Task Text_in_no_hex_form_is_refused(string hex)
    {
        Color.TryFromHex(hex, out _).ShouldBeFalse();
        Should.Throw<FormatException>(() => Color.FromHex(hex));
        await Task.CompletedTask;
    }

    [Test]
    public async Task A_standard_colour_converts_with_its_channels()
    {
        Color orange = System.Drawing.Color.Orange;
        orange.ShouldBe(Color.Orange);
        await Task.CompletedTask;
    }
}
