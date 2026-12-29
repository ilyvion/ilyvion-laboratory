// HarmonyInfixTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace ilyvion.Laboratory.UnitTests;

/// <summary>
/// Harmony 3 applies these patches itself on RimWorld 1.7, and <c>InfixShim</c> on earlier versions,
/// so each test shows that both do the same.
/// </summary>
public sealed class HarmonyInfixTests : IDisposable
{
    private static readonly List<string> log = [];

    private readonly List<Harmony> _harmonies = [];

    static HarmonyInfixTests()
    {
#if !v1_7_OR_GREATER
        InfixShim.Install();
#endif
    }

    public HarmonyInfixTests()
    {
        log.Clear();
    }

    public void Dispose()
    {
        foreach (var harmony in _harmonies)
        {
            Unpatch(harmony);
        }
    }

    private Harmony Apply(params Type[] patchClasses) => ApplyAs("infix-tests", patchClasses);

    private Harmony ApplyAs(string id, params Type[] patchClasses)
    {
        Harmony harmony = new($"{id}.{Guid.NewGuid():N}");
        _harmonies.Add(harmony);
        foreach (var patchClass in patchClasses)
        {
            _ = harmony.CreateClassProcessor(patchClass).Patch();
        }
        return harmony;
    }

    private static void Unpatch(Harmony harmony)
    {
        foreach (var method in harmony.GetPatchedMethods().ToList())
        {
            harmony.Unpatch(method, HarmonyPatchType.All, harmony.Id);
        }
    }

    /// <summary>The messages of what applying a patch class throws.</summary>
    private string FailureOf(Type patchClass)
    {
        var exception = Assert.ThrowsAny<Exception>(() => Apply(patchClass));
        List<string> messages = [];
        for (var e = exception; e != null; e = e.InnerException)
        {
            messages.Add(e.Message);
        }
        return string.Join("\n", messages);
    }

    internal class Animal(string name)
    {
        public string Name { get; set; } = name;
        public int Age = 3;
        private readonly string _secret = "secret of " + name;
        public static int Count = 10;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public string Greet(string greeting, int times) => $"{Name}:{greeting}{times}";

        [MethodImpl(MethodImplOptions.NoInlining)]
        public virtual string Sound() => "?" + _secret.Length;
    }

    internal sealed class Dog(string name) : Animal(name)
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public override string Sound() => "woof";
    }

    internal struct Point(int x, int y)
    {
        public int X = x;
        public int Y = y;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public readonly int Sum(int more) => X + Y + more;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Move(int by)
        {
            X += by;
            Y += by;
        }

        public override readonly string ToString() => $"({X},{Y})";
    }

    internal static class Box<T>
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string Show(T value) => $"{typeof(T).Name}={value}";
    }

    /// <summary>The methods to patch.</summary>
    internal static class Code
    {
        private static readonly int[] numbers = [1, 2, 3];

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Add(int a, int b) => a + b;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Write(string text) => log.Add("wrote " + text);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Overloaded(int value) => value;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Overloaded(string value) => value.Length;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool TryDouble(ref int value, out int old)
        {
            old = value;
            value *= 2;
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static ref int Find(int index) => ref numbers[index];

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Fail(int value) =>
            value < 0 ? throw new InvalidOperationException("negative") : value;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static T Same<T>(T value) => value;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int ThreeAdds(int x) => (Add(x, 1) * 100) + (Add(x, 2) * 10) + Add(x, 3);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string CallGreet(Animal animal, string text) => animal.Greet(text, 2) + "!";

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string CallSound(Animal animal) => animal.Sound();

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void CallWrite(string text) => Write(text);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int CallOverloads() => Overloaded(5) + Overloaded("abc");

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string CallTryDouble(int value)
        {
            var result = TryDouble(ref value, out var old);
            return $"{result} {value} {old}";
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int CallFind(int index) => Find(index);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string UseName(Animal animal, string name)
        {
            animal.Name = name;
            return animal.Name;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int UseFields(Animal animal, int age)
        {
            animal.Age = age;
            return animal.Age + Animal.Count;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string Create(string name) => new Animal(name).Name;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string Constants(int x) =>
            string.Concat("text", (x + 5).ToString(CultureInfo.InvariantCulture)) + (1000 + x);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static double Numbers(double x, float y, long z) =>
            (x * 0.5) + (y * 0.25f) + (z * 5000000000L);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string UsePoint(int x)
        {
            Point point = new(x, 1);
            point.Move(1);
            return point.Sum(100) + point.ToString();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string Boxes() => Box<int>.Show(1) + Box<string>.Show("a");

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string Generics() => Same(1) + Same("a");

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string CallFail(int value, int other) => "result " + (other + Fail(value));

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string FailInTry(int value)
        {
            try
            {
                return "ok " + Fail(value);
            }
            catch (InvalidOperationException e)
            {
                return "caught " + e.Message;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Loop(int count)
        {
            var total = 0;
            for (var i = 0; i < count; i++)
            {
                // Branches to the call itself, with its first argument on the evaluation stack.
                total = Add(total, i % 2 == 0 ? i : 100);
                total = Add(total, 1000);
            }
            return total;
        }

        public static IEnumerable<int> Iterate(int count)
        {
            for (var i = 0; i < count; i++)
            {
                yield return Add(i, 1);
            }
        }

        public static async Task<int> AddLater(int x)
        {
            await Task.Yield();
            return Add(x, 1);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Untouched(int x) => x + 1;
    }

    internal sealed class Owner(int bonus)
    {
        private readonly int _bonus = bonus;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public int Work(int x)
        {
            var result = Code.Add(x, _bonus);
            return result + _bonus;
        }
    }

    [HarmonyPatch(typeof(Code), nameof(Code.ThreeAdds))]
    private static class AddTenToAllResults
    {
        [HarmonyPostfix]
        [HarmonyInfix(typeof(Code), nameof(Code.Add))]
        private static void AddTen(ref int __result) => __result += 10;
    }

    [Fact]
    public void PatchesEveryCallInsideTheMethodAndNothingElse()
    {
        _ = Apply(typeof(AddTenToAllResults));

        Assert.Equal((11 * 100) + (12 * 10) + 13, Code.ThreeAdds(0));
        Assert.Equal(3, Code.Add(1, 2));
    }

    [HarmonyPatch(typeof(Code), nameof(Code.ThreeAdds))]
    private static class SomePositions
    {
        [HarmonyPostfix]
        [HarmonyInfix(typeof(Code), nameof(Code.Add), Positions = [1, -1])]
        private static void AddTen(ref int __result) => __result += 10;
    }

    [HarmonyPatch(typeof(Code), nameof(Code.ThreeAdds))]
    private static class PositionTooHigh
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Add), Positions = [4])]
        private static void Prefix() { }
    }

    [HarmonyPatch(typeof(Code), nameof(Code.ThreeAdds))]
    private static class PositionZero
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Add), Positions = [0])]
        private static void Prefix() { }
    }

    [HarmonyPatch(typeof(Code), nameof(Code.ThreeAdds))]
    private static class NoSuchCall
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Write))]
        private static void Prefix() { }
    }

    [Fact]
    public void PatchesOnlyTheChosenPositions()
    {
        _ = Apply(typeof(SomePositions));

        Assert.Equal((11 * 100) + (2 * 10) + 13, Code.ThreeAdds(0));
    }

    [Theory]
    [InlineData(typeof(PositionTooHigh), "4")]
    [InlineData(typeof(PositionZero), "osition")]
    [InlineData(typeof(NoSuchCall), "Write")]
    public void RejectsAnOperationThatTheMethodDoesNotHave(Type patchClass, string mention)
    {
        Assert.Contains(mention, FailureOf(patchClass), StringComparison.Ordinal);

        Assert.Equal(123, Code.ThreeAdds(0));
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallGreet))]
    private static class SeesTheCall
    {
        [HarmonyInfix(typeof(Animal), nameof(Animal.Greet))]
        private static void Prefix(
            Animal __instance,
            string greeting,
            int __1,
            object[] __args,
            MethodBase __originalMethod,
            string ____secret
        ) =>
            log.Add(
                $"{__instance.Name} {greeting} {__1} {__args.Length} {__originalMethod.Name} {____secret}"
            );

        [HarmonyInfix(typeof(Animal), nameof(Animal.Greet))]
        private static void Postfix(string __result, object __instance) =>
            log.Add($"{__result} {__instance is Animal}");
    }

    [Fact]
    public void PatchParametersReferToTheCall()
    {
        _ = Apply(typeof(SeesTheCall));

        Assert.Equal("Rex:hi2!", Code.CallGreet(new("Rex"), "hi"));
        Assert.Equal(["Rex hi 2 2 Greet secret of Rex", "Rex:hi2 True"], log);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallGreet))]
    private static class ChangesArguments
    {
        [HarmonyInfix(typeof(Animal), nameof(Animal.Greet))]
        private static void Prefix(ref Animal __instance, ref string greeting, ref object __1)
        {
            __instance = new("Other");
            greeting += "ya";
            __1 = (int)__1 + 5;
        }
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallGreet))]
    private static class ChangesArgumentArray
    {
        [HarmonyInfix(typeof(Animal), nameof(Animal.Greet))]
        private static void Prefix(object[] __args)
        {
            __args[0] = "bye";
            __args[1] = 9;
        }
    }

    [Fact]
    public void PrefixesCanChangeArguments()
    {
        var harmony = Apply(typeof(ChangesArguments));
        Assert.Equal("Other:hiya7!", Code.CallGreet(new("Rex"), "hi"));

        Unpatch(harmony);
        _ = Apply(typeof(ChangesArgumentArray));
        Assert.Equal("Rex:bye9!", Code.CallGreet(new("Rex"), "hi"));
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallGreet))]
    private static class RenamesArguments
    {
        [HarmonyInfix(typeof(Animal), nameof(Animal.Greet))]
        [HarmonyArgument("count", "times")]
        private static void Prefix([HarmonyArgument("greeting")] ref string text, int count) =>
            text = $"<{text}{count}>";
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallGreet))]
    private static class RenamesArgumentByIndex
    {
        [HarmonyInfix(typeof(Animal), nameof(Animal.Greet))]
        private static void Prefix([HarmonyArgument(1)] ref int number) => number = 6;
    }

    [Fact]
    public void ParametersCanBeChosenByIndexWithHarmonyArgument()
    {
        _ = Apply(typeof(RenamesArgumentByIndex));

        Assert.Equal("Rex:hi6!", Code.CallGreet(new("Rex"), "hi"));
    }

    [Fact]
    public void ParametersCanHaveOtherNamesWithHarmonyArgument()
    {
        _ = Apply(typeof(RenamesArguments));

        Assert.Equal("Rex:<hi2>2!", Code.CallGreet(new("Rex"), "hi"));
    }

    [HarmonyPatch(typeof(Code), nameof(Code.ThreeAdds))]
    private static class SkipsSecondArgumentTwo
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Add))]
        private static bool Prefix(int b, ref int __result)
        {
            __result = 7;
            return b != 2;
        }

        [HarmonyInfix(typeof(Code), nameof(Code.Add))]
        private static void Postfix(bool __runOriginal, int __result) =>
            log.Add($"{__runOriginal} {__result}");
    }

    [Fact]
    public void APrefixCanSkipTheCallAndSetItsResult()
    {
        _ = Apply(typeof(SkipsSecondArgumentTwo));

        Assert.Equal((1 * 100) + (7 * 10) + 3, Code.ThreeAdds(0));
        Assert.Equal(["True 1", "False 7", "True 3"], log);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallWrite))]
    private static class SkipsFirst
    {
        [HarmonyPriority(Priority.High)]
        [HarmonyInfix(typeof(Code), nameof(Code.Write))]
        private static bool Prefix() => false;
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallWrite))]
    private static class RunsAfterSkip
    {
        [HarmonyPrefix]
        [HarmonyInfix(typeof(Code), nameof(Code.Write))]
        private static void Changing(ref string text) => log.Add("changing " + text);

        [HarmonyPrefix]
        [HarmonyInfix(typeof(Code), nameof(Code.Write))]
        private static void Watching(bool __runOriginal) => log.Add($"watching {__runOriginal}");
    }

    [Fact]
    public void PrefixesThatCouldChangeASkippedCallDoNotRun()
    {
        _ = Apply(typeof(RunsAfterSkip), typeof(SkipsFirst));

        Code.CallWrite("a");

        Assert.Equal(["watching False"], log);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.ThreeAdds))]
    private static class PassesResultThrough
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Add), Positions = [2])]
        private static int Postfix(int result, int b) => result + (b * 1000);
    }

    [Fact]
    public void APostfixCanReturnANewResult()
    {
        _ = Apply(typeof(PassesResultThrough));

        Assert.Equal((1 * 100) + (2002 * 10) + 3, Code.ThreeAdds(0));
    }

    [HarmonyPatch(typeof(Code), nameof(Code.ThreeAdds))]
    private static class KeepsState
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Add))]
        private static void Prefix(int b, ref List<int>? __state)
        {
            log.Add($"{__state == null}");
            __state = [b];
        }

        [HarmonyInfix(typeof(Code), nameof(Code.Add))]
        private static void Postfix(List<int> __state) => log.Add($"{__state[0]}");
    }

    [Fact]
    public void StateGoesFromPrefixToPostfixOfTheSameCall()
    {
        _ = Apply(typeof(KeepsState));

        _ = Code.ThreeAdds(0);

        Assert.Equal(["True", "1", "True", "2", "True", "3"], log);
    }

    [HarmonyPatch(typeof(Owner), nameof(Owner.Work))]
    private static class UsesOuter
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Add))]
        private static void Prefix(
            ref int a,
            [HarmonyOuter] Owner __instance,
            [HarmonyOuter] ref int x,
            [HarmonyOuter] ref int ____bonus,
            [HarmonyOuter] MethodBase __originalMethod,
            [HarmonyOuter] object[] __args
        )
        {
            log.Add($"{__instance.GetType().Name} {x} {__originalMethod.Name} {__args.Length}");
            a += 1000;
            ____bonus = 5;
        }
    }

    [HarmonyPatch(typeof(Owner), nameof(Owner.Work))]
    private static class UsesOuterValues
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Add))]
        private static void Prefix(
            ref int a,
            [HarmonyOuter] Owner __instance,
            [HarmonyOuter] int x,
            [HarmonyOuter] ref int ____bonus,
            [HarmonyOuter] MethodBase __originalMethod
        )
        {
            log.Add($"{__instance.GetType().Name} {x} {__originalMethod.Name}");
            a += 1000;
            ____bonus = 5;
        }
    }

    [Fact]
    public void OuterParametersReferToThePatchedMethod()
    {
        _ = Apply(typeof(UsesOuterValues));

        Assert.Equal(1003 + 2 + 5, new Owner(2).Work(3));
        Assert.Equal(["Owner 3 Work"], log);
    }

    [Fact]
    public void RejectsTwoWaysToChangeTheSameArgument()
    {
        Assert.Contains("Prefix", FailureOf(typeof(UsesOuter)), StringComparison.Ordinal);

        Assert.Equal(3 + 2 + 2, new Owner(2).Work(3));
    }

    [HarmonyPatch(typeof(Code), nameof(Code.Loop))]
    private static class SharesVariables
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Add), Positions = [1])]
        private static void Prefix([HarmonyOuter] ref int __var_calls) => __var_calls++;

        [HarmonyInfix(typeof(Code), nameof(Code.Add), Positions = [-1])]
        private static void Postfix(
            [HarmonyOuter] int __var_calls,
            [HarmonyOuter] int __var_0,
            ref int __result
        )
        {
            log.Add($"{__var_calls} {__var_0}");
            __result += 5;
        }
    }

    [Fact]
    public void PatchesOfAClassCanShareVariablesDuringACall()
    {
        _ = Apply(typeof(SharesVariables));

        Assert.Equal(1005 + 100 + 1005, Code.Loop(2));
        // A new call starts over.
        _ = Code.Loop(1);

        Assert.Equal(["1 0", "2 1105", "1 0"], log);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallTryDouble))]
    private static class ChangesReferences
    {
        [HarmonyInfix(typeof(Code), nameof(Code.TryDouble))]
        private static void Prefix(ref int value) => value += 1;

        [HarmonyInfix(typeof(Code), nameof(Code.TryDouble))]
        private static void Postfix(int value, ref int old, ref bool __result)
        {
            log.Add($"{value}");
            old = -1;
            __result = false;
        }
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallTryDouble))]
    private static class ChangesReferencesInArray
    {
        [HarmonyInfix(typeof(Code), nameof(Code.TryDouble))]
        private static void Postfix(object[] __args)
        {
            log.Add(string.Join(" ", __args));
            __args[0] = 50;
        }
    }

    [Fact]
    public void ArgumentsPassedByReferenceCanBeReadAndChanged()
    {
        var harmony = Apply(typeof(ChangesReferences));
        Assert.Equal("False 8 -1", Code.CallTryDouble(3));

        Unpatch(harmony);
        _ = Apply(typeof(ChangesReferencesInArray));
        Assert.Equal("True 50 3", Code.CallTryDouble(3));
        Assert.Equal(["8", "6 3"], log);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallFind))]
    private static class WatchesReferenceResult
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Find))]
        private static void Postfix(int index, ref int __result) => log.Add($"{index} {__result}");
    }

    [Fact]
    public void AResultReturnedByReferenceCanBeRead()
    {
        _ = Apply(typeof(WatchesReferenceResult));

        Assert.Equal(3, Code.CallFind(2));
        Assert.Equal(["2 3"], log);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallOverloads))]
    private static class OneOverload
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Overloaded), typeof(string))]
        private static void Postfix(ref int __result) => __result = 100;
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallOverloads))]
    private static class UnclearOverload
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Overloaded))]
        private static void Prefix() { }
    }

    [Fact]
    public void ArgumentTypesChooseAnOverload()
    {
        Assert.Contains(
            nameof(Code.Overloaded),
            FailureOf(typeof(UnclearOverload)),
            StringComparison.Ordinal
        );

        _ = Apply(typeof(OneOverload));

        Assert.Equal(105, Code.CallOverloads());
    }

    [HarmonyPatch(typeof(Code), nameof(Code.UseName))]
    private static class PatchesProperty
    {
        [HarmonyInfix(typeof(Animal), nameof(Animal.Name), InnerTargetKind.Setter)]
        private static void Prefix(ref string value) => value += "+set";

        [HarmonyInfix(typeof(Animal), nameof(Animal.Name), InnerTargetKind.Getter)]
        private static void Postfix(ref string __result) => __result += "+get";
    }

    [Fact]
    public void PatchesPropertyReadsAndWrites()
    {
        _ = Apply(typeof(PatchesProperty));
        Animal animal = new("a");

        Assert.Equal("b+set+get", Code.UseName(animal, "b"));
        Assert.Equal("b+set", animal.Name);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.UseFields))]
    private static class PatchesFields
    {
        [HarmonyPrefix]
        [HarmonyInfix(typeof(Animal), nameof(Animal.Age), InnerTargetKind.FieldWrite)]
        private static bool Write(Animal __instance, ref int value, FieldInfo __originalMember)
        {
            log.Add($"{__instance.Name} {value} {__originalMember.Name}");
            value *= 2;
            return value < 100;
        }

        [HarmonyPostfix]
        [HarmonyInfix(typeof(Animal), nameof(Animal.Age), InnerTargetKind.FieldRead)]
        private static void Read(ref int __result) => __result += 1;

        [HarmonyPostfix]
        [HarmonyInfix(typeof(Animal), nameof(Animal.Count), InnerTargetKind.FieldRead)]
        private static void ReadStatic(ref int __result) => __result = 0;
    }

    [Fact]
    public void PatchesFieldReadsAndWrites()
    {
        _ = Apply(typeof(PatchesFields));

        Assert.Equal(11, Code.UseFields(new("a"), 5));
        Assert.Equal(4, Code.UseFields(new("b"), 50));
        Assert.Equal(["a 5 Age", "b 50 Age"], log);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.Create))]
    private static class PatchesConstructor
    {
        [HarmonyInfix(typeof(Animal), InnerTargetKind.Constructor, typeof(string))]
        private static void Prefix(ref string name) => name = "new " + name;

        [HarmonyInfix(typeof(Animal), InnerTargetKind.Constructor, typeof(string))]
        private static void Postfix(Animal __result) => __result.Name += "!";
    }

    [Fact]
    public void PatchesTheCreationOfObjects()
    {
        _ = Apply(typeof(PatchesConstructor));

        Assert.Equal("new a!", Code.Create("a"));
        Assert.Equal("a", new Animal("a").Name);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.Constants))]
    private static class PatchesConstants
    {
        [HarmonyPostfix]
        [HarmonyInfix("text")]
        private static void Text(ref string __result) => __result = "changed";

        [HarmonyPostfix]
        [HarmonyInfix(5)]
        private static void Five(ref int __result, [HarmonyOuter] int x) => __result = x * 10;

        [HarmonyPostfix]
        [HarmonyInfix(1000)]
        private static void Thousand(ref int __result) => __result = 2000;
    }

    [HarmonyPatch(typeof(Code), nameof(Code.Numbers))]
    private static class PatchesNumbers
    {
        [HarmonyPostfix]
        [HarmonyInfix(0.5)]
        private static void Double(ref double __result) => __result = 1;

        [HarmonyPostfix]
        [HarmonyInfix(0.25f)]
        private static void Float(ref float __result) => __result = 2;

        [HarmonyPostfix]
        [HarmonyInfix(5000000000L)]
        private static void Long(ref long __result) => __result = 3;
    }

    [Fact]
    public void PatchesConstantsOfEachType()
    {
        _ = Apply(typeof(PatchesConstants), typeof(PatchesNumbers));

        Assert.Equal("changed222002", Code.Constants(2));
        Assert.Equal(1 + 2 + 3, Code.Numbers(1, 1, 1));
    }

    [HarmonyPatch(typeof(Code), nameof(Code.UsePoint))]
    private static class PatchesStruct
    {
        [HarmonyPrefix]
        [HarmonyInfix(typeof(Point), nameof(Point.Move))]
        private static void BeforeMove(ref Point __instance) => __instance.X = 50;

        [HarmonyPrefix]
        [HarmonyInfix(typeof(Point), nameof(Point.Sum))]
        private static void BeforeSum(Point __instance, ref int more)
        {
            log.Add(__instance.ToString());
            more = 0;
        }

        // The compiler calls this through object, with a 'constrained.' prefix.
        [HarmonyPostfix]
        [HarmonyInfix(typeof(object), nameof(ToString))]
        private static void AfterToString(ref string __result, Point __instance) =>
            __result += __instance.X;
    }

    [Fact]
    public void PatchesCallsOnStructs()
    {
        _ = Apply(typeof(PatchesStruct));

        Assert.Equal("53(51,2)51", Code.UsePoint(1));
        Assert.Equal(["(51,2)"], log);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallSound))]
    private static class PatchesVirtualCall
    {
        [HarmonyInfix(typeof(Animal), nameof(Animal.Sound))]
        private static void Postfix(ref string __result) => __result += "!";
    }

    [Fact]
    public void PatchesVirtualCallsWhateverTheOverride()
    {
        _ = Apply(typeof(PatchesVirtualCall));

        Assert.Equal("woof!", Code.CallSound(new Dog("Rex")));
        Assert.Equal("?11!", Code.CallSound(new("A")));
    }

    [HarmonyPatch(typeof(Code), nameof(Code.Boxes))]
    private static class PatchesOneGenericType
    {
        [HarmonyInfix(typeof(Box<int>), nameof(Box<>.Show))]
        private static void Postfix(ref string __result) => __result += "#";
    }

    [HarmonyPatch(typeof(Code), nameof(Code.Boxes))]
    private static class PatchesAllGenericTypes
    {
        [HarmonyInfix(typeof(Box<>), nameof(Box<>.Show))]
        private static void Postfix(ref string __result) => __result += "*";
    }

    [HarmonyPatch(typeof(Code), nameof(Code.Generics))]
    private static class PatchesGenericMethod
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Same))]
        private static void Prefix(object value) => log.Add($"{value}");
    }

    [Fact]
    public void PatchesCallsOfGenericTypesAndMethods()
    {
        _ = Apply(
            typeof(PatchesOneGenericType),
            typeof(PatchesAllGenericTypes),
            typeof(PatchesGenericMethod)
        );

        Assert.Equal("Int32=1#*String=a*", Code.Boxes());
        Assert.Equal("1a", Code.Generics());
        Assert.Equal(["1", "a"], log);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallFail))]
    private static class Swallows
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Fail))]
        private static Exception? Finalizer(
            Exception? __exception,
            int value,
            ref int __result,
            [HarmonyOuter] ref int other,
            [HarmonyOuter] ref int __var_failures
        )
        {
            __var_failures++;
            log.Add($"{__exception?.Message} {value} {other} {__var_failures}");
            __result = __exception == null ? __result : 40;
            return null;
        }
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallFail))]
    private static class Replaces
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Fail))]
        private static FormatException? Finalizer(Exception? __exception) =>
            __exception == null ? null : new FormatException("replaced", __exception);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.FailInTry))]
    private static class Watches
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Fail))]
        private static void Prefix(ref string? __state) => __state = "state";

        [HarmonyInfix(typeof(Code), nameof(Code.Fail))]
        private static int Postfix(int __0) => __0 + 1;

        [HarmonyInfix(typeof(Code), nameof(Code.Fail))]
        private static void Finalizer(Exception? __exception, string? __state) =>
            log.Add($"{__exception?.Message} {__state}");
    }

    [Fact]
    public void AFinalizerCanSwallowAnException()
    {
        _ = Apply(typeof(Swallows));

        // There is a value on the evaluation stack during the call.
        Assert.Equal("result 42", Code.CallFail(-1, 2));
        Assert.Equal("result 7", Code.CallFail(5, 2));
        Assert.Equal(["negative -1 2 1", " 5 2 1"], log);
    }

    [Fact]
    public void AFinalizerCanReplaceAnException()
    {
        _ = Apply(typeof(Replaces));

        var exception = Assert.Throws<FormatException>(() => Code.CallFail(-1, 0));
        _ = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Equal("result 1", Code.CallFail(1, 0));
    }

    [Fact]
    public void AFinalizerThatReturnsNothingLeavesTheExceptionAlone()
    {
        _ = Apply(typeof(Watches));

        Assert.Equal("caught negative", Code.FailInTry(-1));
        Assert.Equal("ok 6", Code.FailInTry(5));
        Assert.Equal(["negative state", " state"], log);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallWrite))]
    private static class Low
    {
        [HarmonyPriority(Priority.Low)]
        [HarmonyInfix(typeof(Code), nameof(Code.Write))]
        private static void Prefix() => log.Add("low");
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallWrite))]
    private static class High
    {
        [HarmonyPriority(Priority.High)]
        [HarmonyInfix(typeof(Code), nameof(Code.Write))]
        private static void Prefix() => log.Add("high");
    }

    [Fact]
    public void PrioritiesOrderPatchesAndEachModCanRemoveItsOwn()
    {
        var low = ApplyAs("low", typeof(Low));
        var high = ApplyAs("high", typeof(High));
        Code.CallWrite("a");
        Assert.Equal(["high", "low", "wrote a"], log);

        log.Clear();
        Unpatch(high);
        Code.CallWrite("b");
        Assert.Equal(["low", "wrote b"], log);

        log.Clear();
        low.UnpatchAll(low.Id);
        Code.CallWrite("c");
        Assert.Equal(["wrote c"], log);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.ThreeAdds))]
    private static class WithTranspilerAndPrefix
    {
        private static void Prefix(ref int x) => x = 1;

        // Adds an operation, which the infix patch has to find.
        private static IEnumerable<CodeInstruction> Transpiler(
            IEnumerable<CodeInstruction> instructions
        )
        {
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ret)
                {
                    yield return new(OpCodes.Ldc_I4, 1000);
                    yield return new(OpCodes.Call, ((Func<int, int, int>)Code.Add).Method);
                }
                yield return instruction;
            }
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.First)]
        [HarmonyInfix(typeof(Code), nameof(Code.Add), Positions = [-1])]
        private static void Last(int b, ref int __result)
        {
            log.Add($"{b}");
            __result++;
        }
    }

    [Fact]
    public void WorksTogetherWithOtherPatchesAndSeesWhatTranspilersAdd()
    {
        _ = Apply(typeof(WithTranspilerAndPrefix));

        Assert.Equal(234 + 1000 + 1, Code.ThreeAdds(9));
        Assert.Equal(["1000"], log);
    }

    [Fact]
    public void ReadingTheMethodsInstructionsLeavesInfixPatchesOut()
    {
        var method = ((Func<int, int>)Code.ThreeAdds).Method;
        var before = PatchProcessor.GetCurrentInstructions(method).Count;

        _ = Apply(typeof(AddTenToAllResults));

        Assert.Equal(before, PatchProcessor.GetCurrentInstructions(method).Count);
        Assert.Equal((11 * 100) + (12 * 10) + 13, Code.ThreeAdds(0));
    }

    [HarmonyPatch(typeof(Code), nameof(Code.Iterate))]
    private static class PatchesIterator
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Add), OuterBody = InfixOuterBody.Auto)]
        private static void Postfix(ref int __result) => __result *= 10;
    }

    [HarmonyPatch(typeof(Code), nameof(Code.Iterate))]
    private static class PatchesIteratorItself
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Add))]
        private static void Prefix() { }
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallWrite))]
    private static class AutoWithoutStateMachine
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Write), OuterBody = InfixOuterBody.Auto)]
        private static void Prefix(ref string text) => text += "!";
    }

    [Fact]
    public void FindsTheCodeOfAnIteratorOnlyWhenAskedTo()
    {
        _ = FailureOf(typeof(PatchesIteratorItself));

        _ = Apply(typeof(PatchesIterator), typeof(AutoWithoutStateMachine));

        Assert.Equal([10, 20, 30], Code.Iterate(3));
        Code.CallWrite("a");
        Assert.Equal(["wrote a!"], log);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.AddLater))]
    private static class PatchesAsync
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Add), OuterBody = InfixOuterBody.Auto)]
        private static void Postfix(ref int __result) => __result *= 10;
    }

    [Fact]
    public async Task FindsTheCodeOfAnAsyncMethod()
    {
        _ = Apply(typeof(PatchesAsync));

        Assert.Equal(30, await Code.AddLater(2));
    }

    [HarmonyPatch]
    private static class FindsTargets
    {
        private static IEnumerable<MethodBase> TargetMethods() =>
            [((Func<int, int>)Code.ThreeAdds).Method, ((Func<int, int>)Code.Loop).Method];

        [HarmonyInfix(typeof(Code), nameof(Code.Add), Positions = [1])]
        private static void Prefix(ref int a) => a += 1;
    }

    [Fact]
    public void WorksWithTargetMethods()
    {
        _ = Apply(typeof(FindsTargets));

        Assert.Equal(223, Code.ThreeAdds(0));
        Assert.Equal(1001, Code.Loop(1));
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallWrite))]
    private static class NotPrepared
    {
        private static bool Prepare() => false;

        [HarmonyInfix(typeof(Code), "Missing")]
        private static void Prefix() { }
    }

    [Fact]
    public void APatchThatPrepareTurnsOffMayHaveAMissingTarget()
    {
        _ = Apply(typeof(NotPrepared));

        Code.CallWrite("a");
        Assert.Equal(["wrote a"], log);
    }

    [HarmonyPatch(typeof(Code), nameof(Code.Untouched))]
    private static class NoRole
    {
        [HarmonyInfix(5)]
        private static void Something() { }
    }

    [HarmonyPatch(typeof(Code), nameof(Code.Untouched))]
    private static class TwoRoles
    {
        [HarmonyPostfix]
        [HarmonyInfix(1)]
        private static void Prefix() { }
    }

    [HarmonyPatch(typeof(Code))]
    private static class OwnPatchAttribute
    {
        [HarmonyPatch(nameof(Code.Untouched))]
        [HarmonyInfix(1)]
        private static void Prefix() { }
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallWrite))]
    private static class ResultOfVoid
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Write))]
        private static void Postfix(object __result) => _ = __result;
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallWrite))]
    private static class UnknownParameter
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Write))]
        private static void Prefix(string unknown) => _ = unknown;
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallWrite))]
    private static class WrongParameterType
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Write))]
        private static void Prefix(int text) => _ = text;
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallWrite))]
    private static class WrongReferenceType
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Write))]
        private static void Prefix(ref object text) => text = 1;
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallWrite))]
    private static class InnerVariable
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Write))]
        private static void Prefix(ref int __var_name) => __var_name = 1;
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallWrite))]
    private static class OuterResult
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Write))]
        private static void Prefix([HarmonyOuter] bool __runOriginal) => _ = __runOriginal;
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallWrite))]
    private static class OuterInOrdinaryPatch
    {
        private static void Prefix([HarmonyOuter] string text) => _ = text;
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallWrite))]
    private static class ExceptionInPrefix
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Write))]
        private static void Prefix(Exception __exception) => _ = __exception;
    }

    [Theory]
    [InlineData(typeof(NoRole))]
    [InlineData(typeof(TwoRoles))]
    [InlineData(typeof(OwnPatchAttribute))]
    [InlineData(typeof(ResultOfVoid))]
    [InlineData(typeof(UnknownParameter))]
    [InlineData(typeof(WrongParameterType))]
    [InlineData(typeof(WrongReferenceType))]
    [InlineData(typeof(InnerVariable))]
    [InlineData(typeof(OuterResult))]
    [InlineData(typeof(OuterInOrdinaryPatch))]
    [InlineData(typeof(ExceptionInPrefix))]
    public void RejectsInvalidPatchesAndLeavesTheMethodAlone(Type patchClass)
    {
        _ = FailureOf(patchClass);

        Assert.Equal(6, Code.Untouched(5));
        Code.CallWrite("a");
        Assert.Equal(["wrote a"], log);
    }

    [Fact]
    public void RejectsUnknownOuterBody() =>
        _ = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new HarmonyInfix(1) { OuterBody = (InfixOuterBody)5 }
        );

    [Fact]
    public void InfixPatchesAreListedByTheirRole()
    {
        _ = Apply(typeof(WithTranspilerAndPrefix));

        var kinds = Assert
            .Single(AppliedPatches.GetPatchesOn(((Func<int, int>)Code.ThreeAdds).Method))
            .Kinds.Split([", "], StringSplitOptions.None);

        Assert.Equal(
            ["inner postfix", "prefix", "transpiler"],
            kinds.OrderBy(kind => kind, StringComparer.Ordinal)
        );
    }

#if !v1_7_OR_GREATER
    [HarmonyPatch]
    private static class AutoWithTargetMethod
    {
        private static MethodInfo TargetMethod() =>
            ((Func<int, IEnumerable<int>>)Code.Iterate).Method;

        [HarmonyInfix(typeof(Code), nameof(Code.Add), OuterBody = InfixOuterBody.Auto)]
        private static void Prefix() { }
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallFind))]
    private static class SkipsReferenceResult
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Find))]
        private static bool Prefix() => false;
    }

    [HarmonyPatch(typeof(Code), nameof(Code.CallFind))]
    private static class FinalizesReferenceResult
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Find))]
        private static void Finalizer() { }
    }

    [HarmonyPatch(typeof(Code), nameof(Code.ThreeAdds))]
    private static class OuterState
    {
        [HarmonyInfix(typeof(Code), nameof(Code.Add))]
        private static void Prefix([HarmonyOuter] int __state) => _ = __state;
    }

    [Theory]
    [InlineData(typeof(AutoWithTargetMethod))]
    [InlineData(typeof(SkipsReferenceResult))]
    [InlineData(typeof(FinalizesReferenceResult))]
    [InlineData(typeof(OuterState))]
    public void SaysWhatOnlyWorksOnRimWorld17(Type patchClass)
    {
        var exception = Assert.ThrowsAny<Exception>(() => Apply(patchClass));
        while (exception is not NotSupportedException)
        {
            exception = exception!.InnerException;
            Assert.NotNull(exception);
        }
    }
#endif
}
