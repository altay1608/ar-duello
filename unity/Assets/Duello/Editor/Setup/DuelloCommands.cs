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
                    case "link": Link(); break;
                    // iOS / Android'e özel editör adımları (ARKit, ARCore, Player Accounts) yalnızca o platform etkinken derlenir:
                    // derlemeden önce platformu değiştir, betikler yeniden yüklensin, sonra derle
                    case "sw-ios": EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS); break;
                    case "sw-android": EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android); break;
                    case "target": Out("etkin platform: " + EditorUserBuildSettings.activeBuildTarget); break;
                    case "pasettings": PlayerAccountsSettings(); break;
                    case "cloud": Out($"bulut: proje={CloudProjectSettings.projectId} ad={CloudProjectSettings.projectName} org={CloudProjectSettings.organizationKey} kullanıcı={CloudProjectSettings.userName}"); break;
                    case "reimport": DuelloSetup.ReimportModels(); break;
                    case "retex": AssetDatabase.ImportAsset("Assets/Resources/Models3D", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate); break;
                    case "reui": AssetDatabase.ImportAsset("Assets/Resources/UI", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate); break;
                    case "portrait": DuelloGameView.Portrait(); break;
                    case "landscape": DuelloGameView.Landscape(); break;
                    case "scene": UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Duello/Main.unity"); break;
                    case "shot": ScreenCapture.CaptureScreenshot(Path.GetFullPath("Cmd/shot.png")); break;
                    case var sa when sa.StartsWith("shotas "): ScreenCapture.CaptureScreenshot(Path.GetFullPath("Cmd/" + sa.Substring(7).Trim() + ".png")); break;
                    case "iphone": DuelloGameView.Set(2556, 1179, "Duello iPhone yatay"); break;
                    case "ipad": DuelloGameView.Set(2732, 2048, "Duello iPad yatay"); break;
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

        // projeyi Unity Cloud projesine bağla (Services penceresindeki "Link" ile aynı iç çağrı)
        const string CloudProject = "ccfcc6b6-2cd2-4971-9f80-df18b0e63736", CloudOrg = "18968572156287", CloudName = "Duello";
        static void Link()
        {
            var t = typeof(Editor).Assembly.GetType("UnityEditor.Connect.UnityConnect");
            var inst = t.GetProperty("instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
            var names = new System.Collections.Generic.List<string>();
            foreach (var m in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                if (m.Name.Contains("Bind") || m.Name.Contains("Link")) names.Add(m.Name + "(" + m.GetParameters().Length + ")");
            Out("bağlama yöntemleri: " + string.Join(", ", names));
            var bind = t.GetMethod("BindProject", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            bind.Invoke(inst, new object[] { CloudProject, CloudName, CloudOrg });
            AssetDatabase.SaveAssets();
            Out($"bağlandı: proje={CloudProjectSettings.projectId} org={CloudProjectSettings.organizationKey}");
        }

        // Unity Player Accounts ayarı (Resources/UnityPlayerAccountSettings.asset): panelden alınan istemci kimliği
        const string PaClientId = "a6b0606a-764e-4598-a922-d52884a3b603";
        static void PlayerAccountsSettings()
        {
            var t = Type.GetType("Unity.Services.Authentication.PlayerAccounts.UnityPlayerAccountSettings, Unity.Services.Authentication.PlayerAccounts");
            if (t == null) { Out("Player Accounts paketi bulunamadı"); return; }
            const string path = "Assets/Resources/UnityPlayerAccountSettings.asset";
            var so = AssetDatabase.LoadAssetAtPath(path, t) as ScriptableObject;
            if (so == null)
            {
                so = ScriptableObject.CreateInstance(t);
                Directory.CreateDirectory("Assets/Resources");
                AssetDatabase.CreateAsset(so, path);
            }
            var f = t.GetField("clientId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            f.SetValue(so, PaClientId);
            EditorUtility.SetDirty(so); AssetDatabase.SaveAssets();
            Out("Player Accounts istemci kimliği yazıldı: " + f.GetValue(so));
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
