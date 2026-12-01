using Talk2Tia.Core;
using Xunit;

namespace Talk2Tia.Tests;

public sealed class DoctorTests
{
    [Fact]
    public void Group_hint_says_an_administrator_is_needed_and_gives_the_command()
    {
        var hint = Doctor.GroupHint(@"CONTOSO\jdoe");
        Assert.Contains("administrator", hint);
        Assert.Contains(@"net localgroup ""Siemens TIA Openness"" ""CONTOSO\jdoe"" /add", hint);
        Assert.Contains("sign out and in again", hint);
    }
}
