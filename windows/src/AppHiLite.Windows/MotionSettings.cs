namespace AppHiLite.Windows;

internal static class MotionSettings
{
    public static bool ReduceMotion
    {
        get
        {
            var enabled = 1;
            return NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETCLIENTAREAANIMATION, 0, ref enabled, 0)
                   && enabled == 0;
        }
    }
}
