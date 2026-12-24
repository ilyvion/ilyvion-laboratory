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
    private static readonly FieldInfo _field_ScribeSaver_SaveStream = AccessTools.Field(
        typeof(ScribeSaver),
        "saveStream"
    );
    private static readonly MethodInfo _method_XmlwriterSettings_setIndent =
        AccessTools.PropertySetter(typeof(XmlWriterSettings), nameof(XmlWriterSettings.Indent));

    [HarmonyReversePatch]
    [HarmonyPatch(typeof(ScribeSaver), nameof(ScribeSaver.InitSaving))]
    internal static void InitSavingWithCustomStream(
        ScribeSaver scribeLoader,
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
                                new(i => i.StoresField(_field_ScribeSaver_SaveStream)),
                            ]
                        )
                        .RemoveInstructions(createFileStream.Length)
                        .Insert([new(OpCodes.Ldarg_0), new(OpCodes.Ldarg_1)]);

                    // settings.Indent = useIndentation;
                    _ = codeMatcher
                        .ExpectMatchStartForward(
                            "assignment of XmlWriterSettings.Indent",
                            new CodeMatch(i => i.LoadsConstant()),
                            new CodeMatch(i => i.Calls(_method_XmlwriterSettings_setIndent))
                        )
                        .SetInstruction(new(OpCodes.Ldarg_3));

                    ScribeReversePatch.ReplaceExceptionLogging(codeMatcher, _method_LogException);
                }
            );
        }

        // Make compiler happy. This gets patched out anyway.
        _ = scribeLoader;
        _ = stream;
        _ = documentElementName;
        _ = useIndentation;
        _ = Transpiler(null!, null!);
    }
}

/*

/// <summary>
/// Adds the ability to use a different type of Stream than a FileStream to scribe.
/// See CustomStreamScribeSaver for usage.
/// </summary>
[HarmonyPatch(typeof(ScribeSaver), nameof(ScribeSaver.InitSaving))]
internal static class Verse_ScribeSaver_InitSaving
{
    private static bool UseAlternateStream()
    {
        return CustomStreamScribeSaver.customSaveStream != null;
    }
    private static Stream ProvideAlternateStream()
    {
        // Only called if the above method returns true; won't be null
        return CustomStreamScribeSaver.customSaveStream!;
    }

    private static readonly FieldInfo _fieldScribeMode = AccessTools.Field(typeof(Scribe), "mode");
    private static readonly FieldInfo _fieldSaveStream = AccessTools.Field(typeof(ScribeSaver), "saveStream");
    private static readonly MethodInfo _methodUseAlternateStream = SymbolExtensions.GetMethodInfo(() => UseAlternateStream());
    private static readonly MethodInfo _methodProvideAlternateStream = SymbolExtensions.GetMethodInfo(() => ProvideAlternateStream());
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var codeMatcher = new CodeMatcher(instructions, generator);

        // Locate where Scribe.mode is assigned.
        codeMatcher.SearchForward(i => i.opcode == OpCodes.Stsfld && i.operand is FieldInfo f && f == _fieldScribeMode);
        if (!codeMatcher.IsValid)
        {
            Logger.LogError("Could not patch ScribeSaver.InitSaving, IL does not match expectations: assignment of Scribe.mode not found.");
            return codeMatcher.Instructions();
        }
        var scribeModeAssignmentPosition = codeMatcher.Pos;

        // The next ldarg.0 indicates the start of the creation of the FileStream
        codeMatcher.SearchForward(i => i.opcode == OpCodes.Ldarg_0);
        if (!codeMatcher.IsValid)
        {
            Logger.LogError("Could not patch ScribeSaver.InitSaving, IL does not match expectations: ldarg.0 never used???");
            return codeMatcher.Instructions();
        }
        var fileStreamCreateStartPos = codeMatcher.Pos;
        // Let's save it in a label too, so we can jump to it when we're *not*
        // overriding the stream.
        codeMatcher.CreateLabel(out var createFileStreamLabel);

        // stfld indicates the end of the FileStream creation
        codeMatcher.SearchForward(i => i.opcode == OpCodes.Stfld && i.operand is FieldInfo f && f == _fieldSaveStream);
        if (!codeMatcher.IsValid)
        {
            Logger.LogError("Could not patch ScribeSaver.InitSaving, IL does not match expectations: stfld never used???");
            return codeMatcher.Instructions();
        }
        var fileStreamCreateEndPos = codeMatcher.Pos;

        // We want to make a label at the instantiation of the XmlWriterSettings, as it's where
        // we'll jump to if we are going to override the stream. (i.e. over the creation of the
        // FileStream.)
        codeMatcher.Advance(1);
        if (codeMatcher.Opcode != OpCodes.Newobj || codeMatcher.Operand is not ConstructorInfo c || c.DeclaringType != typeof(XmlWriterSettings))
        {
            Logger.LogError("Could not patch ScribeSaver.InitSaving, IL does not match expectations: XmlWriterSettings never instantiated.");
            return codeMatcher.Instructions();
        }
        codeMatcher.CreateLabel(out var postFileStreamLabel);

        // With the prep-work out of the way, let's do some manipulation.
        // First, we add a check for whether we should do anything differently, and then
        // if we should, we store our custom stream instead of the file stream.
        codeMatcher.Start();
        codeMatcher.Advance(fileStreamCreateStartPos);
        codeMatcher.Insert([
            // if (UseAlternateStream()) {
            new(OpCodes.Call, _methodUseAlternateStream),
            new(OpCodes.Brfalse_S, createFileStreamLabel),
            //     saveStream = ProvideAlternateStream()
            new(OpCodes.Ldarg_0),
            new(OpCodes.Call, _methodProvideAlternateStream),
            new(OpCodes.Stfld, _fieldSaveStream),
            new(OpCodes.Br_S, postFileStreamLabel),
            // }
        ]);

        return codeMatcher.Instructions();
    }
}

*/
