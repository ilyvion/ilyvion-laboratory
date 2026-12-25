// DrawingWindow.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// Runs code while the game draws its UI, which is the only time GUI styles can be made.
/// </summary>
internal sealed class DrawingWindow : Window
{
    private readonly Action draw;
    private bool done;

    private DrawingWindow(Action draw)
    {
        this.draw = draw;
    }

    public override void DoWindowContents(Rect inRect)
    {
        if (done)
        {
            return;
        }
        done = true;
        draw();
    }

    /// <summary>Runs <paramref name="draw"/> once, in a window that is closed afterwards.</summary>
    public static IEnumerator RunOnce(Action draw)
    {
        var window = new DrawingWindow(draw);
        Find.WindowStack.Add(window);
        try
        {
            for (var frame = 0; frame < 300 && !window.done; frame++)
            {
                yield return null;
            }
        }
        finally
        {
            _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
        }

        Expect.IsTrue(window.done, "The window was drawn");
    }
}
