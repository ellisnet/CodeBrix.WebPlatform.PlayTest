using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.RegularExpressions;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Contracts;

public class OptionsCopyConstructorTests
{
    private static readonly Type[] OptionsTypes = typeof(PlayTestException).Assembly.GetExportedTypes()
        .Where(t => t.IsClass && t.Name.EndsWith("Options", StringComparison.Ordinal))
        .ToArray();

    private static object SampleValue(Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        if (underlying == typeof(bool))
        {
            return true;
        }

        if (underlying == typeof(int))
        {
            return 7;
        }

        if (underlying == typeof(float))
        {
            return 7.5f;
        }

        if (underlying.IsEnum)
        {
            return Enum.GetValues(underlying).Cast<object>().Last();
        }

        if (underlying == typeof(string) || underlying == typeof(object))
        {
            return "sample";
        }

        if (underlying == typeof(byte[]))
        {
            return new byte[] { 1, 2, 3 };
        }

        if (underlying.IsGenericType && underlying.GetGenericTypeDefinition() == typeof(IEnumerable<>))
        {
            var element = underlying.GetGenericArguments()[0];
            return Array.CreateInstance(element, 1);
        }

        if (underlying == typeof(Regex))
        {
            return new Regex("sample");
        }

        if (typeof(Delegate).IsAssignableFrom(underlying))
        {
            // Any delegate type (Func<,>, Func<Task>, Action<T>, ...): a lambda of its own signature that returns the default.
            var invoke = underlying.GetMethod("Invoke");
            var parameters = invoke.GetParameters().Select(p => Expression.Parameter(p.ParameterType)).ToArray();
            return Expression.Lambda(underlying, Expression.Default(invoke.ReturnType), parameters).Compile();
        }

        if (underlying == typeof(Assembly))
        {
            return typeof(OptionsCopyConstructorTests).Assembly;
        }

        if (underlying.IsInterface)
        {
            return DispatchProxy.Create(underlying, typeof(StandInProxy));
        }

        return Activator.CreateInstance(underlying);
    }

    [Fact]
    public void every_options_class_has_an_empty_and_a_copy_constructor()
    {
        //Act
        var missing = OptionsTypes
            .Where(t => t.GetConstructor(Type.EmptyTypes) == null || t.GetConstructor(new[] { t }) == null)
            .Select(t => t.Name)
            .ToList();

        //Assert
        OptionsTypes.Should().NotBeEmpty();
        missing.Should().BeEmpty();
    }

    [Fact]
    public void every_copy_constructor_copies_every_property()
    {
        //Arrange
        var notCopied = new List<string>();

        foreach (var type in OptionsTypes)
        {
            var original = Activator.CreateInstance(type);
            var settable = type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite).ToList();
            foreach (var p in settable)
            {
                p.SetValue(original, SampleValue(p.PropertyType));
            }

            //Act
            var copy = Activator.CreateInstance(type, original);

            foreach (var p in settable)
            {
                if (!Equals(p.GetValue(original), p.GetValue(copy)))
                {
                    notCopied.Add(type.Name + "." + p.Name);
                }
            }
        }

        //Assert
        notCopied.Should().BeEmpty();
    }

    [Fact]
    public void Constructor_with_clone_copies_the_click_options()
    {
        //Arrange
        var original = new LocatorClickOptions
        {
            Button = MouseButton.Right,
            ClickCount = 2,
            Modifiers = new[] { KeyboardModifier.Shift },
            Position = new Position { X = 3, Y = 4 },
            Timeout = 1500,
        };

        //Act
        var copy = new LocatorClickOptions(original);

        //Assert
        copy.Button.Should().Be(MouseButton.Right);
        copy.ClickCount.Should().Be(2);
        copy.Modifiers.Should().BeSameAs(original.Modifiers);
        copy.Position.Should().BeSameAs(original.Position);
        copy.Timeout.Should().Be(1500);
        copy.Force.Should().BeNull();
    }

    [Fact]
    public void Constructor_with_null_clone_leaves_every_option_unset()
    {
        //Act
        var copy = new PageGotoOptions(null);

        //Assert
        copy.Timeout.Should().BeNull();
        copy.WaitUntil.Should().BeNull();
        copy.Referer.Should().BeNull();
    }

    /// <summary>A stand-in object for an interface-typed option; it is only copied, never called.</summary>
    public class StandInProxy : DispatchProxy
    {
        /// <inheritdoc />
        protected override object Invoke(MethodInfo targetMethod, object[] args) => throw new NotSupportedException();
    }
}
