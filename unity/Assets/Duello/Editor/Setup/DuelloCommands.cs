// Editörü dışarıdan yönetmek için: proje kökündeki Cmd/duello.cmd dosyasına bir komut yazılır
// (setup, apk, aab, ios, play, stop, refresh), editör çalıştırır ve sonucu Cmd/duello.out dosyasına yazar.
// Ayrıca ilk açılışta proje ayarlarını bir kez kendiliğinden yapar.
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Duello.EditorTools
{
    [InitializeOnLoad]
    public static class DuelloCommands
    {
        const string CmdFile = "Cmd/duello.cmd", OutFile = "Cmd/duello.out", Done = "ProjectSettings/DuelloSetupDone.txt";
        static double s_Next;

        static DuelloCommands()
        {
            Directory.CreateDirectory("Cmd");
            EditorApplication.update += Poll;
            EditorApplication.delayCall += () =>
            {
                if (File.Exists(Done)) return;
                DuelloSetup.Setup();
                File.WriteAllText(Done, DateTime.Now.ToString("s"));
            };
        }

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < s_Next) return;
            s_Next = EditorApplication.timeSinceStartup + 1.0;
            if (!File.Exists(CmdFile)) return;
            var cmd = File.ReadAllText(CmdFile).Trim().ToLowerInvariant();
            File.Delete(CmdFile);
            if (cmd.Length == 0) return;
            Out($"başladı: {cmd}");
            try
            {
                switch (cmd)
                {
                    case "setup": DuelloSetup.Setup(); break;
                    case "icons": DuelloSetup.SetupIcons(); break;
                    case "apk": DuelloSetup.BuildApk(); break;
                    case "aab": DuelloSetup.BuildAab(); break;
                    case "ios": DuelloSetup.BuildIos(); break;
                    case "play": EditorApplication.EnterPlaymode(); break;
                    case "stop": EditorApplication.ExitPlaymode(); break;
                    case "refresh": AssetDatabase.Refresh(); break;
                    case "reimport": DuelloSetup.ReimportModels(); break;
                    case "retex": AssetDatabase.ImportAsset("Assets/Resources/Models3D", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate); break;
                    case "reui": AssetDatabase.ImportAsset("Assets/Resources/UI", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate); break;
                    case "portrait": DuelloGameView.Portrait(); break;
                    case "landscape": DuelloGameView.Landscape(); break;
                    case "scene": UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Duello/Main.unity"); break;
                    case "shot": ScreenCapture.CaptureScreenshot(Path.GetFullPath("Cmd/shot.png")); break;
                    default:
                        // oyun içi test komutları: "dbg shop 2", "dbg range sniper" ...
                        if (cmd.StartsWith("pkg ")) { s_Pkg = UnityEditor.PackageManager.Client.Add(cmd.Substring(4).Trim()); EditorApplication.update += WatchPkg; break; }
                        if (cmd.StartsWith("dbg ") && Application.isPlaying) { var g = UnityEngine.Object.FindAnyObjectByType<Duello.Game>(); if (g) g.DebugCmd(cmd.Substring(4)); break; }
                        Out("bilinmeyen komut: " + cmd); return;
                }
                Out($"bitti: {cmd}");
            }
            catch (Exception e) { Out($"hata: {cmd}: {e}"); Debug.LogException(e); }
        }

        static void Out(string s) => File.AppendAllText(OutFile, $"[{DateTime.Now:HH:mm:ss}] {s}\n");
        static UnityEditor.PackageManager.Requests.AddRequest s_Pkg;
        static void WatchPkg()
        {
            if (s_Pkg == null || !s_Pkg.IsCompleted) return;
            EditorApplication.update -= WatchPkg;
            Out(s_Pkg.Status == UnityEditor.PackageManager.StatusCode.Success ? "paket kuruldu: " + s_Pkg.Result.packageId : "paket hatası: " + s_Pkg.Error?.message);
            s_Pkg = null;
        }
    }
}
