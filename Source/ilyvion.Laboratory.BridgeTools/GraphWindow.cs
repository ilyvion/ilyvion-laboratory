// GraphWindow.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.BridgeTools;

/// <summary>A window with a <see cref="GraphRenderer"/> of sample data.</summary>
internal sealed class GraphWindow : Window
{
    private const int Entries = 400;

    private readonly GraphRenderer _renderer;
    private readonly int[][] _data;
    private readonly int[]?[] _targets;

    public GraphWindow(int highest, bool empty)
    {
        doCloseX = true;
        draggable = true;
        _renderer = new GraphRenderer([
            new GraphSeries { Label = "Rising", Color = Color.green },
            new GraphSeries { Label = "Falling", Color = Color.cyan },
        ]);
        var length = empty ? 0 : Entries;
        _data =
        [
            [.. Enumerable.Range(0, length).Select(i => highest * i / (Entries - 1))],
            [.. Enumerable.Range(0, length).Select(i => (highest / 2) - (highest * i / 1000))],
        ];
        // The first target changes on every entry in its middle part, which makes very short
        // stretches.
        _targets = empty
            ? [null, null]
            :
            [
                [.. Enumerable.Range(0, length).Select(i => Target(highest, i))],
                [.. Enumerable.Repeat(highest / 5, length)],
            ];
    }

    private static int Target(int highest, int index) =>
        index < 150 ? highest * 7 / 10
        : index < 250 ? highest * (index % 2 == 0 ? 8 : 9) / 10
        : highest * 6 / 10;

    public override Vector2 InitialSize => new(800f, 450f);

    public override void DoWindowContents(Rect inRect)
    {
        inRect.yMin += 30f;
        _renderer.DrawGraph(inRect, _data, _targets);
    }
}
