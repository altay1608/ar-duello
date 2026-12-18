// Proje ayarları ve derleme: tek tıkla oyuncu ayarları, AR eklentileri, sahne, Android APK ve iOS Xcode projesi.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;

namespace Duello.EditorTools
{
    public static class DuelloSetup
    {
        const string Scene = "Assets/Duello/Main.unity";
        public const string Version = "2.0.0";
        public const int AndroidCode = 113;     // Play'deki 1.0 sürüm kodundan (7) büyük olmalı

        [MenuItem("Duello/2 - Projeyi Ayarla")]
        public static void Setup()
        {
            PlayerSettings.companyName = "Yalduz";
            PlayerSettings.productName = "Düello";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.yalduz.duello");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.yalduz.duello");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false; // oyun yalnızca yatay (sağa ya da sola çevrik) açılır
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            SetupIcons();
            // ARCore şart, derinlik sensörü isteğe bağlı (yoksa oyun çok az telefona kurulur)
            var arcore = UnityEditor.XR.ARCore.ARCoreSettings.GetOrCreateSettings();
            arcore.requirement = UnityEditor.XR.ARCore.ARCoreSettings.Requirement.Required;
            arcore.depth = UnityEditor.XR.ARCore.ARCoreSettings.Requirement.Optional;
            EditorUtility.SetDirty(arcore);
            PlayerSettings.colorSpace = ColorSpace.Gamma;

            // iOS
            PlayerSettings.iOS.cameraUsageDescription = "Düello, rakibini ve odayı görmek için kamerayı kullanır. Görüntü telefondan çıkmaz.";
            PlayerSettings.iOS.targetOSVersionString = "16.0";
            PlayerSettings.iOS.appleEnableAutomaticSigning = false;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetArchitecture(NamedBuildTarget.iOS, 1);   // ARM64
            PlayerSettings.statusBarHidden = true;

            // Android (ARCore: en az Android 8, OpenGL ES 3, 64 bit, klasik Activity)
            PlayerSettings.Android.bundleVersionCode = AndroidCode;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;

            // Sadece yeni giriş sistemi (Android "Both" desteklemiyor)
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (ps != null)
            {
                var so = new SerializedObject(ps); var p = so.FindProperty("activeInputHandler");
                if (p != null && p.intValue != 1) { p.intValue = 1; so.ApplyModifiedProperties(); Debug.Log("[Duello] Giriş sistemi: yalnız Input System; editör yeniden başlatılmalı."); }
            }

            // kodla çağrılan gölgelendiriciler derlemeye girsin
            AlwaysInclude("Legacy Shaders/Particles/Additive", "Legacy Shaders/Particles/Alpha Blended", "Unlit/Color", "Unlit/Transparent", "Unlit/Texture", "Legacy Shaders/Specular", "Legacy Shaders/Diffuse");

            SetupXR(BuildTargetGroup.iOS, "UnityEngine.XR.ARKit.ARKitLoader");
            SetupXR(BuildTargetGroup.Android, "UnityEngine.XR.ARCore.ARCoreLoader");
            SetupXR(BuildTargetGroup.Standalone, "UnityEngine.XR.Simulation.SimulationLoader");   // bilgisayarda Play: sanal odada deneme

            if (!File.Exists(Scene))
            {
                var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(s, Scene);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
            // oyun çalışırken kod değişirse oyunu bozmasın: derleme oyun bitince yapılsın
            EditorPrefs.SetInt("ScriptCompilationDuringPlay", 1);
            ReimportModels();
            AssetDatabase.SaveAssets();
            Debug.Log("[Duello] Proje ayarlandı. Oyun kodla kurulur; Main sahnesini açıp Play'e basabilirsin.");
        }

        /// <summary>glTFast kurulmadan önce içe aktarılan .glb dosyaları model olarak yeniden içe aktarılır.</summary>
        [MenuItem("Duello/Modelleri yeniden içe aktar")]
        public static void ReimportModels()
        {
            foreach (var guid in AssetDatabase.FindAssets("", new[] { "Assets/Resources/Models3D" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(path.EndsWith(".glb") || path.EndsWith(".gltf"))) continue;
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) { Debug.Log($"[Duello] model hazır: {path}"); continue; }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                Debug.Log($"[Duello] yeniden içe aktarıldı: {path} → {(AssetDatabase.LoadAssetAtPath<GameObject>(path) != null ? "model" : "HÂLÂ MODEL DEĞİL")}");
                LogImportReport(path);
            }
        }

        /// <summary>glTFast içe aktarma raporunu (hata nedenleri) log'a yazar.</summary>
        static void LogImportReport(string path)
        {
            var imp = AssetImporter.GetAtPath(path);
            if (imp == null) return;
            var f = imp.GetType().GetField("reportItems", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (f == null || !(f.GetValue(imp) is System.Collections.IEnumerable items)) return;
            foreach (var it in items)
            {
                var t = it.GetType();
                var type = t.GetProperty("Type")?.GetValue(it);
                var code = t.GetProperty("Code")?.GetValue(it);
                var msgs = t.GetProperty("Messages")?.GetValue(it) as string[];
                Debug.Log($"[Duello] {System.IO.Path.GetFileName(path)} rapor: {type} {code} {(msgs != null ? string.Join(" | ", msgs) : "")}");
            }
        }

        /// <summary>1.0 sürümündeki ikon (1024 px, saydamlıksız) her platform ve her boy için.</summary>
        public static void SetupIcons()
        {
            const string path = "Assets/Duello/Icon/icon1024.png";
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && (ti.textureCompression != TextureImporterCompression.Uncompressed || ti.npotScale != TextureImporterNPOTScale.None || ti.maxTextureSize < 1024))
            {
                ti.textureType = TextureImporterType.Default; ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.npotScale = TextureImporterNPOTScale.None; ti.maxTextureSize = 2048; ti.mipmapEnabled = false; ti.alphaSource = TextureImporterAlphaSource.None;
                ti.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (icon == null) { Debug.LogError("[Duello] ikon yok: " + path); return; }
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);   // varsayılan ikon
            foreach (var target in new[] { NamedBuildTarget.iOS, NamedBuildTarget.Android })
            foreach (IconKind kind in System.Enum.GetValues(typeof(IconKind)))
            {
                if (kind == IconKind.Any) continue;
                var n = PlayerSettings.GetIconSizes(target, kind).Length;
                if (n > 0) PlayerSettings.SetIcons(target, Enumerable.Repeat(icon, n).ToArray(), kind);
            }
            // Android: uyarlanabilir ikon (arka plan degrade + nişangah ön plan); Unity 6.7 eski tipleri bundan üretir
            var bg = LoadIcon("Assets/Duello/Icon/icon_bg.png"); var fg = LoadIcon("Assets/Duello/Icon/icon_fg.png"); var mono = LoadIcon("Assets/Duello/Icon/icon_mono.png");
            if (bg != null && fg != null && mono != null)
            {
                var ad = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, UnityEditor.Android.AndroidPlatformIconKind.Adaptive);
                foreach (var i in ad) { if (i.maxLayerCount >= 3) i.SetTextures(bg, fg, mono); else i.SetTextures(bg, fg); }   // arka plan, ön plan, tek renk (Android 13 temalı ikon)
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, UnityEditor.Android.AndroidPlatformIconKind.Adaptive, ad);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Duello] ikonlar ayarlandı");
        }

        static Texture2D LoadIcon(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && (ti.textureCompression != TextureImporterCompression.Uncompressed || ti.npotScale != TextureImporterNPOTScale.None))
            {
                ti.textureType = TextureImporterType.Default; ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.npotScale = TextureImporterNPOTScale.None; ti.maxTextureSize = 2048; ti.mipmapEnabled = false; ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void AlwaysInclude(params string[] names)
        {
            var gs = GraphicsSettings.GetGraphicsSettings();
            var so = new SerializedObject(gs); var arr = so.FindProperty("m_AlwaysIncludedShaders");
            foreach (var n in names)
            {
                var sh = Shader.Find(n); if (sh == null) { Debug.LogWarning("[Duello] gölgelendirici yok: " + n); continue; }
                bool has = false; for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) has = true;
                if (has) continue;
                arr.InsertArrayElementAtIndex(arr.arraySize); arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
            }
            so.ApplyModifiedProperties();
        }

        static void SetupXR(BuildTargetGroup group, string loader)
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget per))
            {
                Directory.CreateDirectory("Assets/XR");
                per = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(per, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, per, true);
            }
            if (!per.HasManagerSettingsForBuildTarget(group)) per.CreateDefaultManagerSettingsForBuildTarget(group);
            var gen = per.SettingsForBuildTarget(group);
            gen.InitManagerOnStart = true;
            var ok = XRPackageMetadataStore.AssignLoader(gen.AssignedSettings, loader, group);
            Debug.Log($"[Duello] XR {group}: {loader} {(ok ? "etkin" : "zaten etkin / atanamadı")}");
            EditorUtility.SetDirty(per);
        }

        [MenuItem("Duello/3 - Android APK (deneme)")]
        public static void BuildApk() => Build(BuildTarget.Android, "Builds/Duello.apk", false);

        [MenuItem("Duello/4 - Android AAB (mağaza)")]
        public static void BuildAab() => Build(BuildTarget.Android, "Builds/Duello.aab", true);

        [MenuItem("Duello/5 - iOS Xcode projesi")]
        public static void BuildIos() => Build(BuildTarget.iOS, "Builds/ios", false);

        // Unity Player Accounts girişinden dönüş için URL şeması. Paketin kendi iOS adımı yalnızca editör iOS'a
        // geçiriliyken derlenir; biz Android'deyken iOS çıkardığımız için aynı kaydı burada yapıyoruz.
        static void PatchIosPlist(string path)
        {
            var file = Path.Combine(path, "Info.plist");
            if (!File.Exists(file)) return;
            var txt = File.ReadAllText(file);
            if (txt.Contains("<string>unitydl</string>")) return;
            var host = "com.unityplayeraccounts." + Application.cloudProjectId;
            var entry = "\t<key>CFBundleURLTypes</key>\n\t<array>\n\t\t<dict>\n\t\t\t<key>CFBundleURLName</key>\n\t\t\t<string>" + host +
                        "</string>\n\t\t\t<key>CFBundleURLSchemes</key>\n\t\t\t<array>\n\t\t\t\t<string>unitydl</string>\n\t\t\t</array>\n\t\t</dict>\n\t</array>\n";
            if (txt.Contains("<key>CFBundleURLTypes</key>"))
            {
                // var olan diziye ekle
                var i = txt.IndexOf("<key>CFBundleURLTypes</key>"); var a = txt.IndexOf("<array>", i) + "<array>".Length;
                txt = txt.Insert(a, "\n\t\t<dict>\n\t\t\t<key>CFBundleURLName</key>\n\t\t\t<string>" + host + "</string>\n\t\t\t<key>CFBundleURLSchemes</key>\n\t\t\t<array>\n\t\t\t\t<string>unitydl</string>\n\t\t\t</array>\n\t\t</dict>");
            }
            else
            {
                var end = txt.LastIndexOf("</dict>");
                txt = txt.Insert(end, entry);
            }
            File.WriteAllText(file, txt);
            Debug.Log("[Duello] iOS Info.plist: Player Accounts URL şeması eklendi (" + host + ")");
        }

        // "Apple ile Giriş" yetkisi: entitlements dosyası + AuthenticationServices çerçevesi.
        // App ID'de de aynı yetki açık olmalı; Codemagic profili ona göre yeniler.
        static void AddAppleSignIn(string path)
        {
#if UNITY_IOS
            var projPath = UnityEditor.iOS.Xcode.PBXProject.GetPBXProjectPath(path);
            var proj = new UnityEditor.iOS.Xcode.PBXProject(); proj.ReadFromFile(projPath);
            var mgr = new UnityEditor.iOS.Xcode.ProjectCapabilityManager(projPath, "Unity-iPhone/Duello.entitlements", null, proj.GetUnityMainTargetGuid());
            mgr.AddSignInWithApple();
            mgr.WriteToFile();
            proj = new UnityEditor.iOS.Xcode.PBXProject(); proj.ReadFromFile(projPath);
            proj.AddFrameworkToProject(proj.GetUnityFrameworkTargetGuid(), "AuthenticationServices.framework", true);
            proj.WriteToFile(projPath);
            Debug.Log("[Duello] iOS: Apple ile Giriş yetkisi eklendi");
#else
            Debug.LogWarning("[Duello] Apple ile Giriş eklenemedi: editör iOS'ta değil (önce sw-ios)");
#endif
        }

        // iPhone "Google ile Giriş": iOS istemcisinin ters kimliği URL şeması olarak + GoogleSignIn için Podfile.
        // Codemagic "pod install" çalıştırıp çalışma alanından (xcworkspace) derler.
        static void AddGoogleSignIn(string path)
        {
            var id = global::Duello.Account.GoogleIosClientId;
            var scheme = "com.googleusercontent.apps." + id.Replace(".apps.googleusercontent.com", "");
            var file = Path.Combine(path, "Info.plist");
            var txt = File.ReadAllText(file);
            if (!txt.Contains("<string>" + scheme + "</string>"))
            {
                var dict = "\n\t\t<dict>\n\t\t\t<key>CFBundleTypeRole</key>\n\t\t\t<string>Editor</string>\n\t\t\t<key>CFBundleURLName</key>\n\t\t\t<string>google</string>\n\t\t\t<key>CFBundleURLSchemes</key>\n\t\t\t<array>\n\t\t\t\t<string>" + scheme + "</string>\n\t\t\t</array>\n\t\t</dict>";
                if (txt.Contains("<key>CFBundleURLTypes</key>"))
                {
                    var i = txt.IndexOf("<key>CFBundleURLTypes</key>"); var a = txt.IndexOf("<array>", i) + "<array>".Length;
                    txt = txt.Insert(a, dict);
                }
                else txt = txt.Insert(txt.LastIndexOf("</dict>"), "\t<key>CFBundleURLTypes</key>\n\t<array>" + dict + "\n\t</array>\n");
                File.WriteAllText(file, txt);
            }
            File.WriteAllText(Path.Combine(path, "Podfile"),
                "source 'https://cdn.cocoapods.org/'\n" +
                "platform :ios, '15.0'\n" +
                "use_frameworks! :linkage => :static\n\n" +
                "target 'UnityFramework' do\n  pod 'GoogleSignIn', '>= 8.0'\nend\n\n" +
                "target 'Unity-iPhone' do\nend\n\n" +
                "post_install do |installer|\n" +
                "  installer.pods_project.targets.each do |t|\n" +
                "    t.build_configurations.each do |c|\n" +
                "      c.build_settings['IPHONEOS_DEPLOYMENT_TARGET'] = '15.0'\n" +
                "      c.build_settings['CODE_SIGNING_ALLOWED'] = 'NO' if t.respond_to?(:product_type) && t.product_type == 'com.apple.product-type.bundle'\n" +
                "    end\n  end\nend\n");
            Debug.Log("[Duello] iOS: Google ile Giriş (URL şeması " + scheme + " + Podfile) eklendi");
        }

        static void Build(BuildTarget target, string path, bool aab)
        {
            if (EditorUserBuildSettings.activeBuildTarget != target)
                Debug.LogWarning($"[Duello] UYARI: etkin platform {EditorUserBuildSettings.activeBuildTarget}, derlenen {target}. Platforma özel editör adımları çalışmayabilir; önce sw-ios / sw-android.");
            Setup();
            EditorUserBuildSettings.buildAppBundle = aab;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var opts = new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = path, target = target, options = BuildOptions.None };
            var r = BuildPipeline.BuildPlayer(opts);
            if (target == BuildTarget.iOS && r.summary.result == BuildResult.Succeeded) { PatchIosPlist(path); AddAppleSignIn(path); AddGoogleSignIn(path); }
            var msg = $"[Duello] Derleme {target}: {r.summary.result} · {r.summary.totalSize / 1048576f:F1} MB · {r.summary.totalErrors} hata · {path}";
            if (r.summary.result == BuildResult.Succeeded) Debug.Log(msg); else Debug.LogError(msg);
            if (Application.isBatchMode) EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
