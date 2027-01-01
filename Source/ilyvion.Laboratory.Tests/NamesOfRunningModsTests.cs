// NamesOfRunningModsTests.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// How <see cref="InvolvedPatches"/> finds the running mod that has an assembly.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class NamesOfRunningModsTests
{
    private static readonly Assembly _assemblyOfNoMod = typeof(object).Assembly;

    private static ModContentPack Laboratory => IlyvionsLaboratoryMod._mod.Content;

    private static StateRestorer PinStateAndNames()
    {
        var restorer = PinState();
        restorer.OnDispose(InvolvedPatches.ForgetNames);
        InvolvedPatches.ForgetNames();
        return restorer;
    }

    private static void GiveAssemblyToLaboratory(StateRestorer restorer)
    {
        var assemblies = Laboratory.assemblies.loadedAssemblies;
        restorer.OnDispose(() => assemblies.Remove(_assemblyOfNoMod));
        assemblies.Add(_assemblyOfNoMod);
    }

    [Test]
    public static void AnAssemblyHasTheNameOfItsMod()
    {
        using var restorer = PinStateAndNames();

        // The second time, the name that was kept.
        for (var i = 0; i < 2; i++)
        {
            Expect.AreEqual(
                Laboratory.Name,
                InvolvedPatches.NameOfMod(typeof(InvolvedPatches).Assembly)
            );
            Expect.IsNull(InvolvedPatches.NameOfMod(_assemblyOfNoMod));
        }
    }

    // Most methods in a stack trace are the game's, for which the whole mod list is searched.
    [Test]
    public static void ThatNoModHasAnAssemblyIsKeptUntilTheModsAreReloaded()
    {
        using var restorer = PinStateAndNames();
        Expect.IsNull(InvolvedPatches.NameOfMod(_assemblyOfNoMod));

        GiveAssemblyToLaboratory(restorer);
        Expect.IsNull(InvolvedPatches.NameOfMod(_assemblyOfNoMod), "Searched the mods again");

        PretendModsAreReloaded();
        Expect.AreEqual(Laboratory.Name, InvolvedPatches.NameOfMod(_assemblyOfNoMod));
    }

    [Test]
    public static void NothingIsKeptWhileTheGameLoadsTheMods()
    {
        using var restorer = PinStateAndNames();
        restorer.Set(() => PlayDataLoader.loadedInt, v => PlayDataLoader.loadedInt = v, false);
        Expect.IsNull(InvolvedPatches.NameOfMod(_assemblyOfNoMod));

        GiveAssemblyToLaboratory(restorer);

        Expect.AreEqual(Laboratory.Name, InvolvedPatches.NameOfMod(_assemblyOfNoMod));
    }
}
