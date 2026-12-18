// Proje ilk açıldığında eksik Unity paketlerini (AR Foundation, ARKit, ARCore, Inference Engine, glTFast, Input System)
// sürüm yazmadan, editörün önerdiği sürümle kurar. Bu derleme hiçbir pakete bağlı değildir, bu yüzden paketler
// yokken de derlenir. Oyun kodu (Duello.Runtime) paketler gelene kadar derlenmez (defineConstraints).
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace Duello.EditorTools
{
    [InitializeOnLoad]
    public static class DuelloBootstrap
    {
        static readonly string[] Needed =
        {
            "com.unity.xr.arfoundation",
            "com.unity.xr.arkit",
            "com.unity.xr.arcore",
            "com.unity.xr.management",
            "com.unity.ai.inference",
            "com.unity.cloud.gltfast",
            "com.unity.inputsystem",
            "com.unity.mathematics",
            "com.unity.purchasing",
            "com.unity.services.authentication",
            "com.unity.services.cloudsave",
        };

        static ListRequest s_List;
        static AddAndRemoveRequest s_Add;

        static DuelloBootstrap()
        {
            if (Application.isBatchMode && !System.Environment.GetCommandLineArgs().Contains("-duelloBootstrap")) return;
            EditorApplication.delayCall += Check;
        }

        [MenuItem("Duello/1 - Paketleri Kur")]
        public static void Check()
        {
            if (s_List != null || s_Add != null) return;
            s_List = Client.List(true, false);
            EditorApplication.update += OnList;
        }

        static void OnList()
        {
            if (!s_List.IsCompleted) return;
            EditorApplication.update -= OnList;
            var have = new HashSet<string>();
            if (s_List.Status == StatusCode.Success) foreach (var p in s_List.Result) have.Add(p.name);
            else Debug.LogError("[Duello] Paket listesi alınamadı: " + s_List.Error?.message);
            s_List = null;
            var missing = Needed.Where(n => !have.Contains(n)).ToArray();
            if (missing.Length == 0) { Debug.Log("[Duello] Tüm paketler kurulu."); return; }
            Debug.Log("[Duello] Kuruluyor: " + string.Join(", ", missing));
            s_Add = Client.AddAndRemove(missing, null);
            EditorApplication.update += OnAdd;
        }

        static void OnAdd()
        {
            if (!s_Add.IsCompleted) return;
            EditorApplication.update -= OnAdd;
            if (s_Add.Status == StatusCode.Success) Debug.Log("[Duello] Paketler kuruldu. Sonraki adım: menüden Duello > 2 - Projeyi Ayarla.");
            else Debug.LogError("[Duello] Paket kurulumu başarısız: " + s_Add.Error?.message);
            s_Add = null;
        }
    }
}
