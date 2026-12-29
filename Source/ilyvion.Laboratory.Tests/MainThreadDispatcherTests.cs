// MainThreadDispatcherTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class MainThreadDispatcherTests
{
    private const int FramesToWait = 10;

    // Counts frames, not seconds, so that a slow computer can't make a test fail. Queued actions
    // don't run during loading, so those frames don't count.
    private static IEnumerator WaitUntil(Func<bool> condition)
    {
        var framesLeft = FramesToWait;
        while (!condition() && framesLeft > 0)
        {
            if (!LongEventHandler.AnyEventNowOrWaiting)
            {
                framesLeft--;
            }
            yield return null;
        }
        Expect.IsTrue(condition());
    }

    [Test]
    public static IEnumerator ActionsQueuedOnAnotherThreadRunOnTheMainThread()
    {
        var ran = 0;
        var ranOnMainThread = true;
        void Action()
        {
            ran++;
            ranOnMainThread &= UnityData.IsInMainThread;
        }

        Thread thread = new(() =>
        {
            MainThreadDispatcher.Enqueue(Action);
            MainThreadDispatcher.EnqueueAlways(Action);
        });
        thread.Start();
        thread.Join();
        Expect.AreEqual(0, ran);

        yield return WaitUntil(() => ran == 2);
        Expect.IsTrue(ranOnMainThread);
    }

    // The game changes its state on another thread during a loading screen like this one.
    [Test]
    public static IEnumerator ActionsWaitUntilTheLoadingScreenIsGone()
    {
        var ran = false;
        var ranWhileLoading = false;
        var loaded = false;
        LongEventHandler.QueueLongEvent(
            () =>
            {
                MainThreadDispatcher.EnqueueAlways(() => ran = true);
                // Long enough for several frames.
                Thread.Sleep(500);
                ranWhileLoading = Volatile.Read(ref ran);
                Volatile.Write(ref loaded, true);
            },
            "LoadingLongEvent",
            doAsynchronously: true,
            exceptionHandler: null
        );

        yield return WaitUntil(() => ran);
        Expect.IsTrue(loaded);
        Expect.IsFalse(ranWhileLoading);
    }

    [Test]
    public static IEnumerator AnotherThreadCanWaitForResultsFromTheMainThread()
    {
        var waiting = Task.Run(() =>
            MainThreadDispatcher.RunAndWait(() => UnityData.IsInMainThread)
            && MainThreadDispatcher.RunAndWait(() => UnityData.IsInMainThread, Current.Game)
            && MainThreadDispatcher.RunAndWaitAlways(() => UnityData.IsInMainThread)
        );

        yield return WaitUntil(() => waiting.IsCompleted);
        Expect.IsTrue(waiting.Result);
    }

    [Test]
    public static IEnumerator AnotherThreadCanWaitForActionsOnTheMainThread()
    {
        var ran = 0;
        var ranOnMainThread = true;
        void Action()
        {
            ran++;
            ranOnMainThread &= UnityData.IsInMainThread;
        }

        var waiting = Task.Run(() =>
        {
            MainThreadDispatcher.RunAndWait(Action);
            MainThreadDispatcher.RunAndWait(Action, Current.Game);
            MainThreadDispatcher.RunAndWaitAlways(Action);
            return ran;
        });

        yield return WaitUntil(() => waiting.IsCompleted);
        Expect.AreEqual(3, waiting.Result);
        Expect.IsTrue(ranOnMainThread);
    }

    // The wait would never end, since the queue isn't run while this thread is blocked.
    [Test]
    public static void WaitingOnTheMainThreadThrows()
    {
        var ran = false;
        bool Function()
        {
            ran = true;
            return ran;
        }

        _ = Expect.Throws<InvalidOperationException>(() =>
            MainThreadDispatcher.RunAndWait(Function)
        );
        _ = Expect.Throws<InvalidOperationException>(() =>
            MainThreadDispatcher.RunAndWait(Function, null)
        );
        _ = Expect.Throws<InvalidOperationException>(() =>
            MainThreadDispatcher.RunAndWaitAlways(Function)
        );
        MainThreadDispatcher.Drain();
        Expect.IsFalse(ran);
    }

    // The loading screen would never end, since the queue isn't run before the event is done.
    [Test]
    public static IEnumerator WaitingInAnAsynchronousLongEventThrows()
    {
        Exception? thrown = null;
        var isDone = false;
        LongEventHandler.QueueLongEvent(
            () =>
            {
                // Lets the test fail, not hang, if the call waits.
                using CancellationTokenSource source = new(TimeSpan.FromSeconds(5));
                try
                {
                    _ = MainThreadDispatcher.RunAndWaitAlways(() => true, source.Token);
                }
                catch (Exception e)
                {
                    thrown = e;
                }
                Volatile.Write(ref isDone, true);
            },
            "LoadingLongEvent",
            doAsynchronously: true,
            exceptionHandler: null
        );

        yield return WaitUntil(() => Volatile.Read(ref isDone));
        Expect.IsTrue(thrown is InvalidOperationException);
    }

    [Test]
    public static void ActionsOfAGameThatWasLeftAreDropped()
    {
        List<string> ran = [];
        Game? leftGame = null;
        LeavingGameCoroutinesTests.WithGame(_ =>
        {
            leftGame = Current.Game;
            MainThreadDispatcher.Enqueue(() => ran.Add("queued before leaving"));
            MainThreadDispatcher.EnqueueAlways(() => ran.Add("always"));
        });

        LeavingGameCoroutinesTests.WithGame(_ =>
        {
            MainThreadDispatcher.Enqueue(() => ran.Add("finished after leaving"), leftGame);
            MainThreadDispatcher.Enqueue(() => ran.Add("current"));
            MainThreadDispatcher.Drain();
        });

        Expect.AreEqual("always, current", string.Join(", ", ran));
    }

    // Unity throws when a GUI function is called outside a GUI event.
    [Test]
    public static IEnumerator ActionsQueuedForTheGUICanUseGUIFunctions()
    {
        var ran = 0;
        var hadEvent = true;
        void Action()
        {
            hadEvent &= Event.current != null;
            _ = GUI.GetNameOfFocusedControl();
            _ = GUILayoutUtility.GetRect(0f, 0f);
            ran++;
        }

        MainThreadDispatcher.EnqueueOnGUI(Action);
        MainThreadDispatcher.EnqueueOnGUIAlways(Action);
        MainThreadDispatcher.Drain();
        Expect.AreEqual(0, ran);

        yield return WaitUntil(() => ran >= 2);
        Expect.IsTrue(hadEvent);

        yield return null;
        yield return null;
        Expect.AreEqual(2, ran);
    }

    [Test]
    public static void ActionsQueuedForTheGUIOfAGameThatWasLeftAreDropped()
    {
        List<string> ran = [];
        LeavingGameCoroutinesTests.WithGame(_ =>
        {
            MainThreadDispatcher.EnqueueOnGUI(() => ran.Add("queued before leaving"));
            MainThreadDispatcher.EnqueueOnGUIAlways(() => ran.Add("always"));
        });

        LeavingGameCoroutinesTests.WithGame(_ =>
        {
            MainThreadDispatcher.EnqueueOnGUI(() => ran.Add("current"));
            MainThreadDispatcher.DrainOnGUI();
        });

        Expect.AreEqual("always, current", string.Join(", ", ran));
    }

    [Test]
    public static void QueuingNullThrowsRightAway()
    {
        _ = Expect.Throws<ArgumentNullException>(() => MainThreadDispatcher.EnqueueOnGUI(null!));
        _ = Expect.Throws<ArgumentNullException>(() =>
            MainThreadDispatcher.EnqueueOnGUI(null!, null)
        );
        _ = Expect.Throws<ArgumentNullException>(() =>
            MainThreadDispatcher.EnqueueOnGUIAlways(null!)
        );
        _ = Expect.Throws<ArgumentNullException>(() => MainThreadDispatcher.Enqueue(null!));
        _ = Expect.Throws<ArgumentNullException>(() => MainThreadDispatcher.Enqueue(null!, null));
        _ = Expect.Throws<ArgumentNullException>(() => MainThreadDispatcher.EnqueueAlways(null!));
        _ = Expect.Throws<ArgumentNullException>(() =>
            MainThreadDispatcher.RunAndWait((Func<int>)null!)
        );
        _ = Expect.Throws<ArgumentNullException>(() =>
            MainThreadDispatcher.RunAndWait((Func<int>)null!, null)
        );
        _ = Expect.Throws<ArgumentNullException>(() =>
            MainThreadDispatcher.RunAndWaitAlways((Func<int>)null!)
        );
        _ = Expect.Throws<ArgumentNullException>(() => MainThreadDispatcher.RunAndWait(null!));
        _ = Expect.Throws<ArgumentNullException>(() =>
            MainThreadDispatcher.RunAndWait(null!, null)
        );
        _ = Expect.Throws<ArgumentNullException>(() =>
            MainThreadDispatcher.RunAndWaitAlways(null!)
        );
    }
}
