using Aureole.Core.Devices;
using Xunit;

namespace Aureole.Tests;

public class EneControllerStateTests
{
    [Theory]
    [InlineData("E021=02 E051=01 E6F2=00 RGB=FF0700")] // BIOS breathing
    [InlineData("E021=02 E051=02 E6F2=00 RGB=FF0000")] // Vivid LED DJ breathing (observed 2026-12-11)
    public void AcceptsVerifiedBreathingBaselines(string state)
    {
        Assert.True(EneControllerState.IsReadyToStart(state));
    }

    [Theory]
    [InlineData("E021=01 E051=01 E6F2=00 RGB=FF0000")] // ARGB group static
    [InlineData("E021=03 E051=02 E6F2=00 RGB=FF0000")] // ARGB group strobe
    [InlineData("E021=02 E051=03 E6F2=00 RGB=FF0000")] // unknown second group mode
    [InlineData("E021=02 E051=01 E6F2=01 RGB=FF0000")] // owned by Dynamic Lighting
    [InlineData("E021=0D E051=00 E6F2=01 RGB=000000")] // software control left active
    [InlineData("")]
    [InlineData("unavailable")]
    public void RejectsOtherStates(string state)
    {
        Assert.False(EneControllerState.IsReadyToStart(state));
    }

    [Fact]
    public void FormatsRegisterBlocks()
    {
        var mode = new byte[64];
        var color = new byte[48];
        mode[1] = 0x02;
        mode[49] = 0x01;
        color[34] = 0x00;
        color[36] = 0xFF;
        color[37] = 0x07;

        Assert.Equal("E021=02 E051=01 E6F2=00 RGB=FF0700", EneControllerState.Format(mode, color));
    }
}
