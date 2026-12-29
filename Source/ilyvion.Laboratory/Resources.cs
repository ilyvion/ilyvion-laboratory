// Resources.cs
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

#pragma warning disable CS8618 // Set from mod assembly

[StaticConstructorOnStartup]
internal static class Resources
{
    static Resources()
    {
        // This is here to silence the warning about the graphic below being loaded elsewhere.
    }

    // Assigned from StaticConstructorOnStartup in ilyvion.LaboratoryMod project.
    // Can't find a way to disable the stupid warning for this type, though.
    public static Texture2D GraphDot { get; set; }

    /// <summary>
    /// Draws the texture of <see cref="Widgets.DrawLine"/> the way <see cref="GUI"/> draws textures,
    /// which includes clipping by GUI groups. Only available on the main thread.
    /// </summary>
    public static Material PlotLineMaterial
    {
        get
        {
            // Unity's null check, which also catches a destroyed material.
            if (field == null)
            {
                field = new Material(GUI.blendMaterial) { mainTexture = Widgets.LineTexAA };
            }
            return field;
        }
    }

    public static Texture2D? UpdateMarkAsRead { get; set; }
    public static Texture2D? UpdateHyperlink { get; set; }

    public static Texture2D? AdmonitionNote { get; set; }
    public static Texture2D? AdmonitionTip { get; set; }
    public static Texture2D? AdmonitionImportant { get; set; }
    public static Texture2D? AdmonitionWarning { get; set; }
    public static Texture2D? AdmonitionCaution { get; set; }
}
