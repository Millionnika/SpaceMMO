#if UNITY_EDITOR_WIN
using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace SpaceMMO.EditorTools
{
    internal static class ServerMenu
    {
        private const string Start = "SpaceMMO/Запустить сервер";
        private const string Friends = "SpaceMMO/Запустить сервер для друзей";
        private const string Stop = "SpaceMMO/Остановить сервер";
        private const string Internet = "SpaceMMO/Запустить интернет-сервер";
        private const string Player = "Builds/Network70/SpaceMMO.exe";
        private const string Scene = "Assets/Scenes/OpenSpace.unity";
        private const string Stamp = Player + ".inputs";
        private static bool busy;

        private static string BuildInputs() =>
            $"{PlayerSettings.bundleVersion}|{typeof(PrototypeNetwork).Module.ModuleVersionId}|{AssetDatabase.GetAssetDependencyHash(Scene)}";

        internal static void EnsurePlayer()
        {
            string inputs = BuildInputs();
            if (File.Exists(Player) && File.Exists(Stamp) && File.ReadAllText(Stamp) == inputs) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Выйдите из Play Mode для обновления сервера.");
            foreach (var process in Process.GetProcessesByName("SpaceMMO"))
            {
                using (process)
                    if (string.Equals(process.MainModule.FileName, Path.GetFullPath(Player), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Для обновления остановите сервер и закройте запущенную сборку SpaceMMO.");
            }
            File.Delete(Stamp);
            var report = BuildPipeline.BuildPlayer(new[] { Scene }, Player,
                BuildTarget.StandaloneWindows64, BuildOptions.Development);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Проверьте ошибки сборки в Console.");
            File.WriteAllText(Stamp, inputs);
        }

        [MenuItem(Start, false, 100)] private static void LocalServer() => Run("Local");
        [MenuItem(Friends, false, 101)] private static void FriendsServer() => Run("Friends");
        [MenuItem(Stop, false, 102)] private static void StopServer() => Run("Stop");
        [MenuItem(Internet, false, 101)] private static void InternetServer() => Run("Internet");

        [MenuItem(Start, true)]
        [MenuItem(Friends, true)]
        [MenuItem(Stop, true)]
        [MenuItem(Internet, true)]
        private static bool Available() => !busy && !EditorApplication.isCompiling && !BuildPipeline.isBuildingPlayer;

        private static async void Run(string mode)
        {
            if (!Available()) return;
            busy = true;
            int progress = Progress.Start("SpaceMMO", mode == "Stop" ? "Сохранение мира и остановка" : "Запуск сервера");
            try
            {
                if (mode != "Stop") EnsurePlayer();

                string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../GameService"));
                var info = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                    WorkingDirectory = folder,
                    Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File Launcher.ps1 -Mode " + mode,
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                string state = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpaceMMO", "Dev70");
                using var process = Process.Start(info);
                await System.Threading.Tasks.Task.Run(() => process.WaitForExit());
                if (process.ExitCode != 0)
                {
                    string error = Path.Combine(state, "launcher-error.txt");
                    throw new InvalidOperationException(File.Exists(error) ? File.ReadAllText(error) : "Проверьте GameService/Launcher.ps1");
                }

                if (mode == "Stop")
                {
                    foreach (var panel in Resources.FindObjectsOfTypeAll<ServerMenuStatus>()) panel.Close();
                    Debug.Log("SpaceMMO · Сервер остановлен");
                    return;
                }
                string address = File.ReadAllText(Path.Combine(state, "endpoint.txt")).Trim();
                PlayerPrefs.SetString("SpaceMMO.ServerName", address);
                PlayerPrefs.SetInt("SpaceMMO.ServerPort", 7777);
                PlayerPrefs.Save();
                Debug.Log($"SpaceMMO · Сервер готов. {address}:7777");
                var window = EditorWindow.GetWindow<ServerMenuStatus>(true, "Сервер готов");
                window.minSize = window.maxSize = new Vector2(380, 106);
                window.Address = address;
            }
            catch (Exception ex)
            {
                Debug.LogError("SpaceMMO · " + ex.Message);
                EditorUtility.DisplayDialog("Управление сервером", ex.Message, "Закрыть");
            }
            finally
            {
                Progress.Remove(progress);
                busy = false;
            }
        }
    }

    internal sealed class ServerMenuStatus : EditorWindow
    {
        internal string Address;

        private void OnGUI()
        {
            GUILayout.Space(8);
            EditorGUILayout.LabelField("Сервер запущен  ·  порт 7777", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(Address, GUILayout.Height(20));
            if (Address != null && Address.Contains("#"))
            {
                if (GUILayout.Button("Скопировать адрес для друга"))
                    EditorGUIUtility.systemCopyBuffer = File.ReadAllText(Path.Combine(Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData), "SpaceMMO", "Dev70", "invite.txt")).Trim();
            }
            else if (GUILayout.Button("Копировать адрес")) EditorGUIUtility.systemCopyBuffer = Address;
            EditorGUILayout.LabelField("Play → Мультиплеер → Сервер · Вход / регистрация");
        }
    }
}
#endif
