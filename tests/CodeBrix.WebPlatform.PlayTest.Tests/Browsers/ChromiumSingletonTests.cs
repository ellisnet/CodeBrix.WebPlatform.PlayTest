using System;
using System.IO;
using CodeBrix.WebPlatform.PlayTest.Browsers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Browsers;

/// <summary>Works in a private test folder; never in the real /tmp, where other sessions' folders live.</summary>
public class ChromiumSingletonTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "codebrix-playtest-tests-" + Guid.NewGuid().ToString("N"));

    public ChromiumSingletonTests()
    {
        Directory.CreateDirectory(root);
    }

    public void Dispose() => LaunchFolder.DeleteDirectory(root, 10);

    [Fact]
    public void Read_follows_the_profile_links()
    {
        //Arrange
        Assert.SkipUnless(!OperatingSystem.IsWindows(), "Symbolic links as Chromium makes them on Linux.");
        var singleton = MakeSingleton("com.google.Chrome.Ab12Cd", "111");
        var profile = Path.Combine(root, "profile");
        Directory.CreateDirectory(profile);
        File.CreateSymbolicLink(Path.Combine(profile, "SingletonSocket"), Path.Combine(singleton, "SingletonSocket"));
        File.CreateSymbolicLink(Path.Combine(profile, "SingletonCookie"), "111");

        //Act
        var (directory, cookie) = ChromiumSingleton.Read(profile);

        //Assert
        directory.Should().Be(singleton);
        cookie.Should().Be("111");
    }

    [Fact]
    public void TryRemove_removes_the_folder_carrying_our_cookie()
    {
        //Arrange
        Assert.SkipUnless(!OperatingSystem.IsWindows(), "Symbolic links as Chromium makes them on Linux.");
        var singleton = MakeSingleton("com.microsoft.Edge.Xy34Zw", "222");

        //Act
        var removed = ChromiumSingleton.TryRemove(singleton, "222", DateTimeOffset.UtcNow.AddMinutes(-1), out var outcome);

        //Assert
        removed.Should().BeTrue();
        outcome.Should().StartWith("singleton folder left by the browser, removed");
        Directory.Exists(singleton).Should().BeFalse();
    }

    [Fact]
    public void TryRemove_never_touches_a_folder_with_another_cookie()
    {
        //Arrange
        Assert.SkipUnless(!OperatingSystem.IsWindows(), "Symbolic links as Chromium makes them on Linux.");
        var singleton = MakeSingleton("com.google.Chrome.Qq99Rr", "333");

        //Act
        var removed = ChromiumSingleton.TryRemove(singleton, "999", DateTimeOffset.UtcNow.AddMinutes(-1), out var outcome);

        //Assert
        removed.Should().BeFalse();
        outcome.Should().Contain("not touched");
        Directory.Exists(singleton).Should().BeTrue();
    }

    [Fact]
    public void TryRemove_never_touches_a_folder_with_another_name()
    {
        //Arrange
        var other = Path.Combine(root, "something-else");
        Directory.CreateDirectory(other);

        //Act
        var removed = ChromiumSingleton.TryRemove(other, "1", DateTimeOffset.UtcNow.AddMinutes(-1), out _);

        //Assert
        removed.Should().BeFalse();
        Directory.Exists(other).Should().BeTrue();
    }

    private string MakeSingleton(string name, string cookie)
    {
        var directory = Path.Combine(root, name);
        Directory.CreateDirectory(directory);
        File.CreateSymbolicLink(Path.Combine(directory, "SingletonCookie"), cookie);
        File.WriteAllText(Path.Combine(directory, "SingletonSocket"), "");
        return directory;
    }
}
