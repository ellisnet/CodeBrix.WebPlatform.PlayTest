using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Contracts;

public class PublicSurfaceTests
{
    private const string UpstreamName = "playwright";

    private static readonly Assembly Library = typeof(PlayTestException).Assembly;

    private static readonly BindingFlags Visible =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static bool IsPublicOrProtected(MemberInfo member) => member switch
    {
        MethodBase m => m.IsPublic || m.IsFamily || m.IsFamilyOrAssembly,
        FieldInfo f => f.IsPublic || f.IsFamily || f.IsFamilyOrAssembly,
        PropertyInfo p => p.GetAccessors(true).Any(IsPublicOrProtected),
        EventInfo e => e.AddMethod != null && IsPublicOrProtected(e.AddMethod),
        Type t => t.IsPublic || t.IsNestedPublic || t.IsNestedFamily || t.IsNestedFamORAssem,
        _ => false,
    };

    private static IEnumerable<string> VisibleNames()
    {
        foreach (var type in Library.GetExportedTypes())
        {
            yield return type.FullName;
            foreach (var g in type.GetGenericArguments())
            {
                yield return g.Name;
            }

            foreach (var member in type.GetMembers(Visible).Where(IsPublicOrProtected))
            {
                yield return type.FullName + "." + member.Name;
                if (member is MethodBase method)
                {
                    foreach (var p in method.GetParameters())
                    {
                        yield return type.FullName + "." + member.Name + "(" + p.Name + ")";
                    }

                    if (method.IsGenericMethodDefinition)
                    {
                        foreach (var g in method.GetGenericArguments())
                        {
                            yield return type.FullName + "." + member.Name + "<" + g.Name + ">";
                        }
                    }
                }
                else if (member is PropertyInfo property)
                {
                    foreach (var p in property.GetIndexParameters())
                    {
                        yield return type.FullName + "." + member.Name + "[" + p.Name + "]";
                    }
                }
            }
        }
    }

    [Fact]
    public void no_public_or_protected_name_contains_the_upstream_name()
    {
        //Act
        var offending = VisibleNames().Where(n => n.Contains(UpstreamName, StringComparison.OrdinalIgnoreCase)).ToList();

        //Assert
        offending.Should().BeEmpty();
    }

    [Fact]
    public void every_public_type_is_in_the_root_namespace()
    {
        //Act
        var elsewhere = Library.GetExportedTypes()
            .Where(t => t.Namespace != "CodeBrix.WebPlatform.PlayTest")
            .Select(t => t.FullName)
            .ToList();

        //Assert
        elsewhere.Should().BeEmpty();
    }

    [Fact]
    public void the_surface_is_large_enough_to_be_the_contracts()
        => Library.GetExportedTypes().Length.Should().BeGreaterThan(150);

    [Fact]
    public void no_member_offers_webkit()
    {
        //Act
        var webkit = VisibleNames().Where(n => n.Contains("webkit", StringComparison.OrdinalIgnoreCase)).ToList();

        //Assert
        webkit.Should().BeEmpty();
    }

    /// <summary>Every string the library's code holds: the user-string heap (string literals) and string constants.</summary>
    private static IEnumerable<string> StringLiterals()
    {
        using var stream = File.OpenRead(Library.Location);
        using var pe = new PEReader(stream);
        var reader = pe.GetMetadataReader();
        var handle = MetadataTokens.UserStringHandle(1);
        while (!handle.IsNil)
        {
            yield return reader.GetUserString(handle);
            handle = reader.GetNextHandle(handle);
        }
        foreach (var constantHandle in Enumerable.Range(1, reader.GetTableRowCount(TableIndex.Constant)).Select(MetadataTokens.ConstantHandle))
        {
            var constant = reader.GetConstant(constantHandle);
            if (constant.TypeCode == ConstantTypeCode.String)
            {
                var blob = reader.GetBlobReader(constant.Value);
                yield return blob.ReadUTF16(blob.Length);
            }
        }
    }

    [Fact]
    public void no_string_literal_in_the_library_contains_the_upstream_name()
    {
        //Act
        var literals = StringLiterals().ToList();
        var offending = literals.Where(s => s.Contains(UpstreamName, StringComparison.OrdinalIgnoreCase)).ToList();

        //Assert
        literals.Should().Contain("Target page, context or browser has been closed");
        offending.Should().BeEmpty();
    }
}
