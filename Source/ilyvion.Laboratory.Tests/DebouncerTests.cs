// DebouncerTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class DebouncerTests
{
    // Nothing in the test runs the action, so this shows that the game does.
    [Test]
    public static IEnumerator TheGameRunsARequestedActionOnTheMainThread()
    {
        var ran = 0;
        var ranOnMainThread = false;
        Debouncer debouncer = new(
            () =>
            {
                ran++;
                ranOnMainThread = UnityData.IsInMainThread;
            },
            delaySeconds: 0.05f
        );

        Thread thread = new(debouncer.Request);
        thread.Start();
        thread.Join();
        Expect.AreEqual(0, ran);

        var deadline = Time.realtimeSinceStartup + 30f;
        while (ran == 0 && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }
        yield return null;
        yield return null;

        Expect.AreEqual(1, ran);
        Expect.IsTrue(ranOnMainThread);
        Expect.IsFalse(debouncer.IsWaiting);
    }

    [Test]
    public static void AWaitingActionOfAGameThatWasLeftIsDropped()
    {
        List<string> ran = [];
        LeavingGameCoroutinesTests.WithGame(_ =>
        {
            new Debouncer(() => ran.Add("game"), delaySeconds: 0f).Request();
            new Debouncer(() => ran.Add("any"), delaySeconds: 0f, runsInAnyGame: true).Request();
        });

        LeavingGameCoroutinesTests.WithGame(_ => Debouncer.UpdateAll());

        Expect.AreEqual("any", string.Join(", ", ran));
    }
}
