// Verse_ScribeSaver_InitSaving_Reverse.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

using System.Reflection.Emit;
using System.Xml;
using ilyvion.Laboratory;
using Logger = ilyvion.Laboratory.Logger;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch]
internal static class Verse_ScribeSaver_InitSaving_Reverse
{
    private static void LogException(Exception ex) =>
        Logger.LogError($"Exception while init saving using custom Stream:\n{ex}");

#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.
    private static readonly MethodInfo _method_LogException = SymbolExtensions.GetMethodInfo(() =>
        LogException(default)
    );
#pragma warning restore CS8625 // Cannot convert null literal to non-nullable reference type.

    // If one of these isn't found, its instruction isn't either, which is logged as a mismatch.
    private static readonly FieldInfo? _field_ScribeSaver_SaveStream = AccessTools.Field(
        typeof(ScribeSaver),
        "saveStream"
    );
    private static readonly MethodInfo? _method_XmlwriterSettings_setIndent =
        AccessTools.PropertySetter(typeof(XmlWriterSettings), nameof(XmlWriterSettings.Indent));

    [HarmonyReversePatch]
    [HarmonyPatch(typeof(ScribeSaver), nameof(ScribeSaver.InitSaving))]
    internal static void InitSavingWithCustomStream(
        ScribeSaver scribeSaver,
        Stream stream,
        string documentElementName,
        bool useIndentation
    )
    {
        IEnumerable<CodeInstruction> Transpiler(
            IEnumerable<CodeInstruction> instructions,
            ILGenerator generator
        )
        {
            return ScribeReversePatch.PatchOrThrowingBody(
                instructions,
                generator,
                "ScribeSaver.InitSaving",
                nameof(CustomStreamScribeSaver),
                codeMatcher =>
                {
                    // The first argument is the stream itself, not the file path to create one
                    // from: saveStream = stream;
                    CodeMatch[] createFileStream =
                    [
                        new(i => i.IsLdarg(1)),
                        new(i => i.IsStloc()),
                        new(i => i.IsLdarg(0)),
                        new(i => i.IsLdloc()),
                        new(i => i.LoadsConstant()),
                        new(i => i.LoadsConstant()),
                        new(i => i.LoadsConstant()),
                        new(i => i.CallsConstructorOf(typeof(FileStream))),
                    ];
                    _ = codeMatcher
                        .ExpectMatchStartForward(
                            "instantiation of FileStream",
                            [
                                .. createFileStream,
                                new(i =>
                                    _field_ScribeSaver_SaveStream != null
                                    && i.StoresField(_field_ScribeSaver_SaveStream)
                                ),
                            ]
                        )
                        .RemoveInstructions(createFileStream.Length)
                        .Insert([new(OpCodes.Ldarg_0), new(OpCodes.Ldarg_1)]);

                    // settings.Indent = useIndentation;
                    _ = codeMatcher
                        .ExpectMatchStartForward(
                            "assignment of XmlWriterSettings.Indent",
                            new CodeMatch(i => i.LoadsConstant()),
                            new CodeMatch(i =>
                                _method_XmlwriterSettings_setIndent != null
                                && i.Calls(_method_XmlwriterSettings_setIndent)
                            )
                        )
                        .SetInstruction(new(OpCodes.Ldarg_3));

                    ScribeReversePatch.ReplaceExceptionLogging(codeMatcher, _method_LogException);
                }
            );
        }

        // Make compiler happy. This gets patched out anyway.
        _ = scribeSaver;
        _ = stream;
        _ = documentElementName;
        _ = useIndentation;
        _ = Transpiler(null!, null!);
    }
}
