namespace ilyvion.Laboratory.Extensions;

[SinceVersion(0, 3, 0)]
public static class CameraDriverExtensions
{
#if !v1_3
    private static readonly AccessTools.FieldRef<
        CameraDriver,
        CameraPanner
    > CameraDriver_panner_ref = AccessTools.FieldRefAccess<CameraDriver, CameraPanner>("panner");

    [SinceVersion(0, 3, 0)]
    public static bool IsPanning(this CameraDriver cameraDriver) =>
        CameraDriver_panner_ref(cameraDriver).Moving;
#endif
}
