// ScribeFileUtilityTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class ScribeFileUtilityTests
{
    private static string NewTempPath() =>
        Path.Combine(Path.GetTempPath(), $"ilyvion-scribe-{Guid.NewGuid():N}.xml");

    [Test]
    public static void RoundTripsValuesThroughFile()
    {
        var path = NewTempPath();
        try
        {
            var values = new List<int> { 3, 1, 4, 1, 5 };
            ScribeFileUtility.Save(
                path,
                "TestRoot",
                () => Scribe_Collections.Look(ref values, "values", LookMode.Value)
            );

            List<int> loaded = [];
            ScribeFileUtility.Load(
                path,
                () => Scribe_Collections.Look(ref loaded, "values", LookMode.Value)
            );

            Expect.AreEqual(5, loaded.Count);
            Expect.AreEqual(4, loaded[2]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public static void SaveWritesGivenRootNode()
    {
        var path = NewTempPath();
        try
        {
            ScribeFileUtility.Save(path, "TestRoot", () => { });

            Expect.IsTrue(File.ReadAllText(path).Contains("<TestRoot>", StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public static void SaveReplacesExistingFile()
    {
        var directory = Directory.CreateDirectory(NewTempPath());
        try
        {
            var path = Path.Combine(directory.FullName, "data.xml");
            ScribeFileUtility.Save(path, "OldRoot", () => { });
            ScribeFileUtility.Save(path, "NewRoot", () => { });

            var contents = File.ReadAllText(path);
            Expect.IsTrue(contents.Contains("<NewRoot>", StringComparison.Ordinal));
            Expect.IsFalse(contents.Contains("OldRoot", StringComparison.Ordinal));
            Expect.AreEqual(1, directory.GetFiles().Length);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    // A failed save used to replace the existing file with a truncated one.
    [Test]
    public static void FailedSaveKeepsExistingFileUnchanged()
    {
        var directory = Directory.CreateDirectory(NewTempPath());
        try
        {
            var path = Path.Combine(directory.FullName, "data.xml");
            ScribeFileUtility.Save(path, "TestRoot", () => { });
            var before = File.ReadAllText(path);

            SavePartiallyAndThrow(path);

            Expect.AreEqual(before, File.ReadAllText(path));
            Expect.AreEqual(1, directory.GetFiles().Length);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    // A failed save used to leave a truncated file behind.
    [Test]
    public static void FailedSaveLeavesNoFileWhenThereWasNone()
    {
        var directory = Directory.CreateDirectory(NewTempPath());
        try
        {
            SavePartiallyAndThrow(Path.Combine(directory.FullName, "data.xml"));

            Expect.AreEqual(0, directory.GetFiles().Length);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    // Only the game's own error is allowed: a warning about the temporary file, which was never
    // created, fails the test.
    [Test]
    [ErrorsAllowed("Exception while init saving file")]
    public static void SaveToMissingFolderPropagatesWithoutWarning()
    {
        var threw = false;
        try
        {
            ScribeFileUtility.Save(Path.Combine(NewTempPath(), "data.xml"), "TestRoot", () => { });
        }
        catch (DirectoryNotFoundException)
        {
            threw = true;
        }

        Expect.IsTrue(threw);
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    private static void SavePartiallyAndThrow(string path)
    {
        try
        {
            ScribeFileUtility.Save(
                path,
                "TestRoot",
                () =>
                {
                    var value = 42;
                    Scribe_Values.Look(ref value, "value");
                    throw new InvalidOperationException("boom");
                }
            );
        }
        catch (InvalidOperationException)
        {
            return;
        }

        Test.Fail("Save did not propagate the exception.");
    }

    [Test]
    public static void SaveStopsScribeAndPropagatesWhenLookThrows()
    {
        var path = NewTempPath();
        try
        {
            var threw = false;
            try
            {
                ScribeFileUtility.Save(
                    path,
                    "TestRoot",
                    () => throw new InvalidOperationException("boom")
                );
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }

            Expect.IsTrue(threw);
            Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
            // Scribe is idle again, so a following save succeeds.
            ScribeFileUtility.Save(path, "TestRoot", () => { });
            Expect.IsTrue(File.Exists(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public static void LoadStopsScribeAndPropagatesWhenLookThrows()
    {
        var path = NewTempPath();
        try
        {
            ScribeFileUtility.Save(path, "TestRoot", () => { });

            var threw = false;
            try
            {
                ScribeFileUtility.Load(path, () => throw new InvalidOperationException("boom"));
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }

            Expect.IsTrue(threw);
            Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string SaveValue(string? value, bool useIndentation = true) =>
        ScribeFileUtility.SaveToString(
            "TestRoot",
            () => Scribe_Values.Look(ref value, "value"),
            useIndentation
        );

    private static string? LoadValue(string text)
    {
        string? value = null;
        ScribeFileUtility.LoadFromString(text, () => Scribe_Values.Look(ref value, "value"));
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
        return value;
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void RoundTripsTextThroughString(bool useIndentation)
    {
        const string Value = "Krivács <&> 日本語 😀";

        var text = SaveValue(Value, useIndentation);

        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
        Expect.IsTrue(text.StartsWith("<?xml", StringComparison.Ordinal));
        Expect.IsTrue(text.Contains("<meta>", StringComparison.Ordinal));
        Expect.AreEqual(useIndentation, text.Contains("\n\t<value>", StringComparison.Ordinal));
        Expect.AreEqual(Value, LoadValue(text));
    }

    private sealed class ExposableWithArgument(int argument) : IExposable
    {
        public int Argument { get; } = argument;
        public string? name;
        public bool postLoadInitRan;

        public void ExposeData()
        {
            Scribe_Values.Look(ref name, "name");
            postLoadInitRan |= Scribe.mode == LoadSaveMode.PostLoadInit;
        }
    }

    [Test]
    public static void RoundTripsExposableWithConstructorArgumentThroughString()
    {
        var saved = new ExposableWithArgument(1) { name = "first" };
        var text = ScribeFileUtility.SaveToString(
            "TestRoot",
            () => Scribe_Deep.Look(ref saved, "item")
        );

        ExposableWithArgument? loaded = null;
        ScribeFileUtility.LoadFromString(text, () => Scribe_Deep.Look(ref loaded, "item", 2));

        Expect.IsNotNull(loaded);
        Expect.AreEqual("first", loaded!.name);
        Expect.AreEqual(2, loaded.Argument);
        Expect.IsTrue(loaded.postLoadInitRan);
    }

    // The game's warning about data from an unknown version fails the test.
    [Test]
    public static void LoadsStringWithoutMetaHeaderWithoutWarning() =>
        Expect.AreEqual("a", LoadValue("<TestRoot><value>a</value></TestRoot>"));

    [Test]
    public static void LoadsStringWithLeadingByteOrderMarkAndWhitespace() =>
        Expect.AreEqual("a", LoadValue("\r\n \t\uFEFF" + SaveValue("a")));

    [Test]
    public static void SaveToStringStopsScribeAndPropagatesWhenLookThrows()
    {
        _ = Expect.Throws<InvalidOperationException>(() =>
            ScribeFileUtility.SaveToString(
                "TestRoot",
                () => throw new InvalidOperationException("boom")
            )
        );

        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
        Expect.AreEqual("a", LoadValue(SaveValue("a")));
    }

    [Test]
    public static void LoadFromStringStopsScribeAndPropagatesWhenLookThrows()
    {
        var text = SaveValue("a");

        _ = Expect.Throws<InvalidOperationException>(() =>
            ScribeFileUtility.LoadFromString(
                text,
                () => throw new InvalidOperationException("boom")
            )
        );

        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
        Expect.AreEqual("a", LoadValue(text));
    }

    [Test]
    [ErrorsAllowed("Exception while init loading using custom StreamReader")]
    public static void LoadFromStringPropagatesInvalidXml()
    {
        _ = Expect.Throws<System.Xml.XmlException>(() =>
            ScribeFileUtility.LoadFromString("not XML", () => { })
        );

        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    [Test]
    public static void HasRootNodeRecognizesSavedString()
    {
        var text = SaveValue("a");

        Expect.IsTrue(ScribeFileUtility.HasRootNode(text, "TestRoot"));
        Expect.IsTrue(ScribeFileUtility.HasRootNode("\n\uFEFF" + text, "TestRoot"));
        Expect.IsFalse(ScribeFileUtility.HasRootNode(text, "Test"));
        Expect.IsFalse(ScribeFileUtility.HasRootNode(text, "value"));
    }

    [TestCase((string?)null)]
    [TestCase("")]
    [TestCase("TestRoot")]
    [TestCase("<")]
    [TestCase("<TestRoot")]
    [TestCase("<!-- TestRoot -->")]
    public static void HasRootNodeRejectsOtherText(string? text) =>
        Expect.IsFalse(ScribeFileUtility.HasRootNode(text, "TestRoot"));
}
