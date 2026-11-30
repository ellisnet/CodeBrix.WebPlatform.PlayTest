using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Contracts;

/// <summary>
/// The PARITY RECORD section of MAINTAINER-README.txt (every familiar type and member: built, future or never; plus
/// the PlayTest additions) must agree with the built assembly. A change to the contracts without the matching change
/// to the record fails here.
/// </summary>
public class ParityRecordTests
{
    private const string Begin = "[parity-record]";
    private const string End = "[end of parity-record]";
    private const string Namespace = "CodeBrix.WebPlatform.PlayTest.";

    private static readonly Assembly Library = typeof(PlayTestException).Assembly;

    internal sealed class Entry
    {
        public string Name { get; init; }

        public string Status { get; init; }

        public Dictionary<string, List<string>> Lists { get; } = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        public IEnumerable<string> Present => Lists.Where(l => l.Key == "built" || l.Key == "addition").SelectMany(l => l.Value);

        public IEnumerable<string> Absent => Lists.Where(l => l.Key == "future" || l.Key == "never").SelectMany(l => l.Value);
    }

    internal static IReadOnlyList<Entry> ReadRecord()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "MAINTAINER-README.txt")))
        {
            directory = directory.Parent;
        }
        directory.Should().NotBeNull("MAINTAINER-README.txt is at the repository root");
        var lines = File.ReadAllLines(Path.Combine(directory.FullName, "MAINTAINER-README.txt"));
        int start = Array.IndexOf(lines, Begin);
        int end = Array.IndexOf(lines, End);
        start.Should().BeGreaterThan(0, "the README holds the parity record between " + Begin + " and " + End);
        var entries = new List<Entry>();
        List<string> current = null;
        foreach (var line in lines.Skip(start + 1).Take(end - start - 1))
        {
            if (line.Trim().Length == 0)
            {
                continue;
            }
            if (!line.StartsWith(' '))
            {
                var parts = line.Split(':', 2);
                entries.Add(new Entry { Name = parts[0].Trim(), Status = parts[1].Trim() });
                current = null;
            }
            else if (line.StartsWith("      ", StringComparison.Ordinal))
            {
                current.AddRange(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            }
            else
            {
                var parts = line.Trim().Split(':', 2);
                current = new List<string>(parts[1].Split(' ', StringSplitOptions.RemoveEmptyEntries));
                entries[^1].Lists[parts[0]] = current;
            }
        }
        return entries;
    }

    private static Type Exported(string name) => Library.GetType(Namespace + name) is { IsPublic: true } type ? type : null;

    private static IEnumerable<string> DeclaredMemberNames(Type type)
        => type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => !(m is MethodBase method && (method.IsSpecialName || method is ConstructorInfo)))
            .Select(m => m.Name)
            .Distinct();

    [Fact]
    public void Record_lists_every_public_type_of_the_assembly()
    {
        //Arrange
        var listed = ReadRecord().Where(e => e.Status == "present" || e.Status == "addition").Select(e => e.Name).ToHashSet(StringComparer.Ordinal);

        //Act
        var unlisted = Library.GetExportedTypes().Where(t => !t.IsNested).Select(t => t.Name).Where(n => !listed.Contains(n)).ToList();

        //Assert
        unlisted.Should().BeEmpty();
    }

    [Fact]
    public void Present_types_exist_and_absent_types_do_not()
    {
        //Act
        var wrong = new List<string>();
        foreach (var entry in ReadRecord())
        {
            bool exists = Exported(entry.Name) != null;
            bool shouldExist = entry.Status == "present" || entry.Status == "addition";
            if (exists != shouldExist)
            {
                wrong.Add(entry.Name + " is " + entry.Status + " in the record but " + (exists ? "exists" : "is absent"));
            }
        }

        //Assert
        wrong.Should().BeEmpty();
    }

    [Fact]
    public void Interface_members_match_the_record()
    {
        //Act
        var wrong = new List<string>();
        foreach (var entry in ReadRecord().Where(e => e.Status == "present"))
        {
            var type = Exported(entry.Name);
            if (type == null || !type.IsInterface)
            {
                continue;
            }
            var declared = DeclaredMemberNames(type).ToHashSet(StringComparer.Ordinal);
            var listed = entry.Present.ToHashSet(StringComparer.Ordinal);
            wrong.AddRange(declared.Except(listed).Select(n => entry.Name + "." + n + " exists but is not listed as built"));
            wrong.AddRange(listed.Except(declared).Select(n => entry.Name + "." + n + " is listed as built but does not exist"));
            wrong.AddRange(entry.Absent.Where(declared.Contains).Select(n => entry.Name + "." + n + " is listed as future or never but exists"));
        }

        //Assert
        wrong.Should().BeEmpty();
    }

    [Fact]
    public void Built_members_belong_to_implemented_interfaces()
    {
        //Act
        var wrong = new List<string>();
        var classes = Library.GetTypes().Where(t => t.IsClass && !t.IsAbstract).ToList();
        foreach (var entry in ReadRecord().Where(e => e.Status == "present"))
        {
            var contract = Exported(entry.Name);
            if (contract == null || !contract.IsInterface || classes.Any(contract.IsAssignableFrom))
            {
                continue;
            }
            wrong.AddRange((entry.Lists.TryGetValue("built", out var built) ? built : new List<string>())
                .Select(n => entry.Name + "." + n + " is listed as built but nothing implements " + entry.Name));
        }

        //Assert
        wrong.Should().BeEmpty();
    }

    [Fact]
    public void Record_uses_only_the_known_statuses()
    {
        //Arrange
        var typeStatuses = new[] { "present", "future", "never", "addition" };
        var memberStatuses = new[] { "built", "future", "never", "addition" };

        //Act
        var wrong = ReadRecord().Where(e => !typeStatuses.Contains(e.Status)).Select(e => e.Name + ": " + e.Status)
            .Concat(ReadRecord().SelectMany(e => e.Lists.Keys.Where(k => !memberStatuses.Contains(k)).Select(k => e.Name + " " + k)))
            .ToList();

        //Assert
        wrong.Should().BeEmpty();
    }

    [Fact]
    public void Absent_and_present_properties_of_classes_match_the_record()
    {
        //Act
        var wrong = new List<string>();
        foreach (var entry in ReadRecord().Where(e => e.Status == "present"))
        {
            var type = Exported(entry.Name);
            if (type == null || type.IsInterface)
            {
                continue;
            }
            var declared = DeclaredMemberNames(type).ToHashSet(StringComparer.Ordinal);
            wrong.AddRange(entry.Absent.Where(declared.Contains).Select(n => entry.Name + "." + n + " is listed as future or never but exists"));
            wrong.AddRange(entry.Present.Where(n => !declared.Contains(n)).Select(n => entry.Name + "." + n + " is listed but does not exist"));
        }

        //Assert
        wrong.Should().BeEmpty();
    }

    [Fact]
    public void Record_does_not_name_the_upstream_project()
        => ReadRecord().SelectMany(e => e.Lists.Values.SelectMany(v => v).Append(e.Name))
            .Where(n => n.Contains("playwright", StringComparison.OrdinalIgnoreCase)).Should().BeEmpty();
}
