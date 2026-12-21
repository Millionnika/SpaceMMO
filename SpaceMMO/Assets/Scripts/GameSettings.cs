using UnityEngine;

namespace SpaceMMO
{
    /// <summary>
    /// Настройки производительности (VSync и ограничение FPS), сохраняемые в PlayerPrefs.
    /// </summary>
    internal static class GameSettings
    {
        private const string VSyncKey = "SpaceMMO.VSync";
        private const string FpsKey = "SpaceMMO.TargetFps2";
        public static readonly int[] FpsOptions = { 30, 60, 120, 144, -1 };

        public static bool VSync { get; private set; }
        public static int TargetFps { get; private set; } = -1;

        public static void LoadAndApply()
        {
            VSync = PlayerPrefs.GetInt(VSyncKey, 0) != 0;
            TargetFps = PlayerPrefs.GetInt(FpsKey, -1);
            Apply();
        }

        public static void SetVSync(bool enabled)
        {
            VSync = enabled;
            PlayerPrefs.SetInt(VSyncKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            Apply();
        }

        public static void CycleFps()
        {
            int idx = System.Array.IndexOf(FpsOptions, TargetFps);
            TargetFps = FpsOptions[(idx + 1) % FpsOptions.Length];
            PlayerPrefs.SetInt(FpsKey, TargetFps);
            PlayerPrefs.Save();
            Apply();
        }

        public static string FpsLabel() => TargetFps <= 0 ? "Без лимита" : $"{TargetFps} FPS";

        private static void Apply()
        {
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = VSync ? -1 : TargetFps;
        }
    }
}
