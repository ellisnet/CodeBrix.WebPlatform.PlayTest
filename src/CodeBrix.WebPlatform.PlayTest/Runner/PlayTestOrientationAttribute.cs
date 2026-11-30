using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// Requires an orientation for a test: the viewport the test's page is given. It can sit on a test method, a
/// test class or the assembly; the nearest level wins, and a theory row can override it with the trait
/// <see cref="CaseTraitName"/>. With no requirement anywhere, the test inherits the run's preferred
/// orientation (<see cref="PlayTestPreferences.Orientation"/>).
/// </summary>
/// <remarks>
/// For a <c>[PlayTestFact]</c> or <c>[PlayTestTheory]</c> case the runner adapter resolves the requirement before
/// the test class is constructed and publishes it as <see cref="PlayTestRun.CurrentOrientation"/>. Any other code
/// can resolve it with <see cref="Resolve(MethodInfo, Type, IEnumerable{string})"/>.
/// </remarks>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class | AttributeTargets.Assembly, AllowMultiple = false, Inherited = true)]
public sealed class PlayTestOrientationAttribute : Attribute
{
    /// <summary>
    /// The trait key with which an individual theory row requires an orientation (value Landscape or Portrait,
    /// any case); it takes precedence over every attribute level.
    /// </summary>
    public const string CaseTraitName = "PlayTestOrientation";

    /// <summary>
    /// Declares the orientation a test requires.
    /// </summary>
    /// <param name="orientation">The required orientation.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="orientation"/> is not a defined value.</exception>
    public PlayTestOrientationAttribute(ScreenOrientation orientation)
    {
        if (!Enum.IsDefined(orientation))
        {
            throw new ArgumentOutOfRangeException(nameof(orientation));
        }

        Orientation = orientation;
    }

    /// <summary>
    /// Gets the orientation the decorated test, class or assembly requires.
    /// </summary>
    public ScreenOrientation Orientation { get; }

    /// <summary>
    /// Resolves a test's orientation requirement, with the method's reflected type as the test class.
    /// </summary>
    /// <param name="method">The executing test method.</param>
    /// <param name="caseOrientations">The executing row's <see cref="CaseTraitName"/> trait values, if any.</param>
    /// <returns>The requirement, or null to inherit the run's preferred orientation.</returns>
    /// <exception cref="ArgumentException">The row requires both orientations, or names an unknown one.</exception>
    public static ScreenOrientation? Resolve(MethodInfo method, IEnumerable<string> caseOrientations = null)
    {
        ArgumentNullException.ThrowIfNull(method);
        return Resolve(method, method.ReflectedType ?? method.DeclaringType, caseOrientations);
    }

    /// <summary>
    /// Resolves a test's orientation requirement: the row's trait, else the nearest attribute (method, then the
    /// test class and its base classes, then the assembly), else null.
    /// </summary>
    /// <param name="method">The executing test method.</param>
    /// <param name="testClass">The concrete test class (the method may be declared on a base class).</param>
    /// <param name="caseOrientations">The executing row's <see cref="CaseTraitName"/> trait values, if any.</param>
    /// <returns>The requirement, or null to inherit the run's preferred orientation.</returns>
    /// <exception cref="ArgumentException">The row requires both orientations, or names an unknown one.</exception>
    public static ScreenOrientation? Resolve(MethodInfo method, Type testClass, IEnumerable<string> caseOrientations)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (caseOrientations != null)
        {
            var rows = caseOrientations.Select(value => PreferenceResolver.ParseChoice<ScreenOrientation>(value, CaseTraitName)).Distinct().ToArray();
            if (rows.Length > 1)
            {
                throw new ArgumentException("A test case cannot require both Landscape and Portrait.", nameof(caseOrientations));
            }

            if (rows.Length == 1)
            {
                return rows[0];
            }
        }

        var attribute = method.GetCustomAttribute<PlayTestOrientationAttribute>(inherit: true);
        for (var type = testClass; attribute == null && type != null; type = type.BaseType)
        {
            attribute = type.GetCustomAttribute<PlayTestOrientationAttribute>(inherit: false);
        }

        attribute ??= (testClass ?? method.DeclaringType)?.Assembly.GetCustomAttribute<PlayTestOrientationAttribute>();
        return attribute?.Orientation;
    }
}
