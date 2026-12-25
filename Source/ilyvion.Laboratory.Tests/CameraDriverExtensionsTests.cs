// CameraDriverExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class CameraDriverExtensionsTests
{
    [Test]
    public static void IsPanningIsTrueWhileTheCameraPans()
    {
        var cameraDriver = CreateCameraDriver();
        cameraDriver.panner.PanTo(default, default);

        Expect.IsTrue(cameraDriver.IsPanning());
    }

    [Test]
    public static void IsPanningIsFalseWhenTheCameraDoesNotPan() =>
        Expect.IsFalse(CreateCameraDriver().IsPanning());

    [Test]
    public static void IsPanningRejectsANullCameraDriver() =>
        _ = Expect.Throws<ArgumentNullException>(() => _ = ((CameraDriver)null!).IsPanning());

    // A driver without a camera, so that no real camera moves.
    private static CameraDriver CreateCameraDriver() =>
#if v1_7_OR_GREATER
        (CameraDriver)RuntimeHelpers.GetUninitializedObject(typeof(CameraDriver));
#else
        (CameraDriver)
            System.Runtime.Serialization.FormatterServices.GetUninitializedObject(
                typeof(CameraDriver)
            );
#endif
}
