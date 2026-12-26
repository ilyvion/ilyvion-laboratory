// CustomBackCompatibilityTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;
using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class CustomBackCompatibilityTests : IDisposable
{
    private const string AlreadyRegistered = "is already registered; overwriting it";
    private const string ReplacementFailed = "Error in the custom type replacement";

    private sealed class OldType;

    private sealed class NewType;

    private sealed class NewerType;

    private StateRestorer restorer = null!;

    [SetUp]
    public void SetUp()
    {
        restorer = new StateRestorer();
        restorer.Set(
            () => CustomBackCompatibility.TypeReplacements,
            v => CustomBackCompatibility.TypeReplacements = v,
            []
        );
        restorer.Set(
            () => CustomBackCompatibility.ProvidedClassNameReplacements,
            v => CustomBackCompatibility.ProvidedClassNameReplacements = v,
            []
        );
        restorer.Set(
            () => CustomBackCompatibility.CustomReplacements,
            v => CustomBackCompatibility.CustomReplacements = v,
            []
        );
    }

    [TearDown]
    public void Dispose() => restorer.Dispose();

    private static int WarningCount(Action action, string subject) =>
        LogCapture
            .Run(action)
            .Count(m =>
                m.Type == LogType.Warning
                && m.Message.Contains(subject, StringComparison.Ordinal)
                && m.Message.Contains(AlreadyRegistered, StringComparison.Ordinal)
            );

    [Test]
    [WarningsAllowed(AlreadyRegistered)]
    public static void RegisteringABaseTypeAgainWarnsAndReplacesIt()
    {
        static void Register(Type newType)
        {
            CustomBackCompatibility.RegisterBaseTypeReplacement(typeof(OldType), newType);
        }
        var subject = typeof(OldType).ToString();

        Expect.AreEqual(0, WarningCount(() => Register(typeof(NewType)), subject));
        Expect.AreEqual(
            typeof(NewType),
            CustomBackCompatibility.TypeReplacements[typeof(OldType)].NewType
        );

        Expect.AreEqual(1, WarningCount(() => Register(typeof(NewerType)), subject));
        Expect.AreEqual(
            typeof(NewerType),
            CustomBackCompatibility.TypeReplacements[typeof(OldType)].NewType
        );
    }

    [Test]
    [WarningsAllowed(AlreadyRegistered)]
    public static void RegisteringAClassNameAgainWarnsAndReplacesIt()
    {
        const string className = "SomeMod.RemovedClass";
        static void Register(Type newType)
        {
            CustomBackCompatibility.RegisterProvidedClassNameReplacement(className, newType);
        }

        Expect.AreEqual(0, WarningCount(() => Register(typeof(NewType)), className));
        Expect.AreEqual(
            typeof(NewType),
            CustomBackCompatibility.ProvidedClassNameReplacements[className].NewType
        );

        Expect.AreEqual(1, WarningCount(() => Register(typeof(NewerType)), className));
        Expect.AreEqual(
            typeof(NewerType),
            CustomBackCompatibility.ProvidedClassNameReplacements[className].NewType
        );
    }

    [Test]
    public static void CustomReplacementsKeepTheirRegistrationOrder()
    {
        GetBackCompatibleType[] replacements =
        [
            (_, _, _) => typeof(NewType),
            (_, _, _) => typeof(NewerType),
        ];

        foreach (var replacement in replacements)
        {
            CustomBackCompatibility.RegisterCustomReplacement(replacement);
        }

        Expect.That(() => CustomBackCompatibility.CustomReplacements.SequenceEqual(replacements));
    }

    private static Type GetBackCompatibleType(Type baseType, string className) =>
        BackCompatibility.GetBackCompatibleType(
            baseType,
            className,
            new XmlDocument().CreateElement("thing")
        );

    [Test]
    public static void LookupsUseTheReplacementOfTheBaseType()
    {
        CustomBackCompatibility.RegisterBaseTypeReplacement(typeof(OldType), typeof(NewType));

        Expect.AreEqual(
            typeof(NewType),
            GetBackCompatibleType(typeof(OldType), "SomeMod.RemovedClass")
        );
        // Another base type is looked up as usual.
        Expect.AreEqual(typeof(Thing), GetBackCompatibleType(typeof(object), "Verse.Thing"));
    }

    [Test]
    public static void LookupsUseTheReplacementOfTheClassName()
    {
        const string className = "SomeMod.RemovedClass";
        CustomBackCompatibility.RegisterProvidedClassNameReplacement(className, typeof(NewType));

        Expect.AreEqual(typeof(NewType), GetBackCompatibleType(typeof(OldType), className));
        // Another class name is looked up as usual.
        Expect.AreEqual(typeof(Thing), GetBackCompatibleType(typeof(OldType), "Verse.Thing"));
    }

    [Test]
    public static void ABaseTypeReplacementWinsOverAClassNameOneAndBothOverACustomOne()
    {
        const string className = "SomeMod.RemovedClass";
        CustomBackCompatibility.RegisterCustomReplacement((_, _, _) => typeof(OldType));
        CustomBackCompatibility.RegisterProvidedClassNameReplacement(className, typeof(NewerType));
        CustomBackCompatibility.RegisterBaseTypeReplacement(typeof(OldType), typeof(NewType));

        Expect.AreEqual(typeof(NewType), GetBackCompatibleType(typeof(OldType), className));
        Expect.AreEqual(typeof(NewerType), GetBackCompatibleType(typeof(object), className));
    }

    // A throwing replacement used to abort the lookup for every mod's types.
    [Test]
    [ErrorsAllowed(ReplacementFailed)]
    public static void AThrowingCustomReplacementIsSkippedAndLoggedOnce()
    {
        // Capturing a local makes this a new delegate each run, so that it hasn't been logged yet.
        var message = $"Broken replacement {Guid.NewGuid()}";
        CustomBackCompatibility.RegisterCustomReplacement(
            (_, _, _) => throw new InvalidOperationException(message)
        );
        CustomBackCompatibility.RegisterCustomReplacement((_, _, _) => typeof(NewType));
        var node = new XmlDocument().CreateElement("thing");
        List<Type> results = [];

        var errors = LogCapture
            .Run(() =>
            {
                for (var i = 0; i < 2; i++)
                {
                    results.Add(
                        BackCompatibility.GetBackCompatibleType(
                            typeof(OldType),
                            "SomeMod.RemovedClass",
                            node
                        )
                    );
                }
            })
            .Where(m => m.Type == LogType.Error)
            .Select(m => m.Message)
            .ToList();

        Expect.AreEqual(2, results.Count);
        Expect.IsTrue(results.All(type => type == typeof(NewType)));
        Expect.AreEqual(1, errors.Count);
        Expect.IsTrue(errors[0].Contains(message, StringComparison.Ordinal), errors[0]);
        Expect.IsTrue(
            errors[0].Contains(nameof(CustomBackCompatibilityTests), StringComparison.Ordinal),
            errors[0]
        );
    }

    // Scribe passes the constructor arguments the removed class had, so a dummy takes any number.
    [Test]
    public static void DummiesCanBeLoadedWithUpToSevenConstructorArguments()
    {
        const string className = "SomeMod.RemovedClass";
        CustomBackCompatibility.RegisterBaseTypeDummy(typeof(OldType));
        CustomBackCompatibility.RegisterProvidedClassNameDummy(className);

        Type[] dummies =
        [
            CustomBackCompatibility.TypeReplacements[typeof(OldType)].NewType,
            CustomBackCompatibility.ProvidedClassNameReplacements[className].NewType,
        ];
        foreach (var dummy in dummies)
        {
            for (var count = 0; count <= 7; count++)
            {
                object[] arguments = [.. Enumerable.Repeat(new object(), count)];
                Expect.IsTrue(
                    Activator.CreateInstance(dummy, arguments) is IExposable,
                    $"Created with {count} arguments"
                );
            }
        }
    }
}
