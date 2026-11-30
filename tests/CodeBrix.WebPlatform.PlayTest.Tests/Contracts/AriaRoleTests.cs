using System;
using System.Linq;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Contracts;

public class AriaRoleTests
{
    [Fact]
    public void AriaRole_has_every_role_in_the_familiar_order()
    {
        //Act
        var names = Enum.GetNames<AriaRole>();

        //Assert
        names.Length.Should().Be(82);
        names.First().Should().Be("Alert");
        names.Last().Should().Be("Treeitem");
        ((int)AriaRole.Button).Should().Be(6);
        ((int)AriaRole.Math).Should().Be(38);
        ((int)AriaRole.Meter).Should().Be(39);
        ((int)AriaRole.Menu).Should().Be(40);
        ((int)AriaRole.Textbox).Should().Be(74);
    }

    [Fact]
    public void WaitUntilState_keeps_the_familiar_order()
        => Enum.GetNames<WaitUntilState>().Should().Equal("Load", "DOMContentLoaded", "NetworkIdle", "Commit");
}
