// Oyun penceresini telefon boyutuna (dikey/yatay) ayarlar. Unity'nin iç sınıflarını kullanır; olmazsa sessizce geçer.
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Duello.EditorTools
{
    public static class DuelloGameView
    {
        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        [MenuItem("Duello/Oyun penceresi: telefon dikey")]
        public static void Portrait() => Set(1080, 2340, "Duello dikey uzun");
        public static void Portrait169() => Set(1080, 1920, "Duello dikey");

        [MenuItem("Duello/Oyun penceresi: telefon yatay")]
        public static void Landscape() => Set(1920, 1080, "Duello yatay");

        public static void Set(int w, int h, string name)
        {
            try
            {
                var asm = typeof(Editor).Assembly;
                var sizesType = asm.GetType("UnityEditor.GameViewSizes");
                var inst = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
                var group = sizesType.GetProperty("currentGroup", All).GetValue(inst);
                var gt = group.GetType();
                int total = (int)gt.GetMethod("GetTotalCount", All).Invoke(group, null);
                int idx = -1;
                for (int i = 0; i < total; i++)
                {
                    var s = gt.GetMethod("GetGameViewSize", All).Invoke(group, new object[] { i });
                    if ((string)s.GetType().GetProperty("baseText", All).GetValue(s) == name) { idx = i; break; }
                }
                if (idx < 0)
                {
                    var sizeType = asm.GetType("UnityEditor.GameViewSize");
                    var kind = asm.GetType("UnityEditor.GameViewSizeType");
                    var size = sizeType.GetConstructor(new[] { kind, typeof(int), typeof(int), typeof(string) })
                        .Invoke(new object[] { Enum.ToObject(kind, 1), w, h, name });
                    gt.GetMethod("AddCustomSize", All).Invoke(group, new[] { size });
                    idx = total;
                }
                var gvType = asm.GetType("UnityEditor.GameView");
                var gv = EditorWindow.GetWindow(gvType);
                gvType.GetMethod("SizeSelectionCallback", All).Invoke(gv, new object[] { idx, null });
                Debug.Log($"[Duello] oyun penceresi {w}x{h}");
            }
            catch (Exception e) { Debug.LogWarning("[Duello] oyun penceresi ayarlanamadı: " + e.Message); }
        }
    }
}
