// Arayüz kaplaması: Kenney UI Pack Sci-Fi şekillerinden üretilmiş koyu taktik paneller (CC0),
// Kenney Game Icons (CC0) ve Chakra Petch yazı tipi (SIL OFL). Dosyalar Resources/UI altında.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Duello
{
    public static class Skin
    {
        static readonly Dictionary<string, Sprite> s_Cache = new();

        /// <summary>Resources/UI/&lt;ad&gt; sprite'ı (9 dilim kenarları içe aktarmada ayarlı). Yoksa null.</summary>
        public static Sprite Get(string name)
        {
            if (s_Cache.TryGetValue(name, out var s)) return s;
            s = Resources.Load<Sprite>("UI/" + name);
            s_Cache[name] = s;
            return s;
        }

        static Font s_Font; static bool s_FontTried;
        public static Font Font
        {
            get
            {
                if (!s_FontTried) { s_FontTried = true; s_Font = Resources.Load<Font>("UI/ChakraPetch-SemiBold"); }
                return s_Font;
            }
        }

        /// <summary>Görüntüye kaplama sprite'ı verir (rengi beyaza çeker, dilimli çizer).</summary>
        public static void Set(Image img, string name, Color? tint = null)
        {
            var s = Get(name);
            if (s == null) return;
            img.sprite = s; img.type = s.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            img.color = tint ?? Color.white;
        }

        /// <summary>Buton kaplaması + yazı rengi.</summary>
        public static void Set(Button b, string name, Color text)
        {
            Set(b.GetComponent<Image>(), name);
            foreach (var t in b.GetComponentsInChildren<Text>(true)) if (t.name == "Label") t.color = text;
        }

        /// <summary>Bir öğenin içine sol tarafa ikon koyar ve yazıyı sağa kaydırır.</summary>
        public static Image Icon(RectTransform parent, string name, float size, float left = 26f, bool shiftLabel = true, Color? tint = null)
        {
            var s = Get(name);
            if (s == null) return null;
            var r = new GameObject("Icon", typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0, 0.5f); r.pivot = new Vector2(0, 0.5f);
            r.anchoredPosition = new Vector2(left, 0); r.sizeDelta = new Vector2(size, size);
            var img = r.gameObject.AddComponent<Image>(); img.sprite = s; img.color = tint ?? Color.white; img.raycastTarget = false; img.preserveAspect = true;
            if (shiftLabel)
            {
                var lab = parent.Find("Label") as RectTransform;
                if (lab) lab.offsetMin = new Vector2(left + size * 0.7f, lab.offsetMin.y);
            }
            return img;
        }

        /// <summary>Ekran arkasına hafif bilim-kurgu ızgarası.</summary>
        public static void Grid(RectTransform screen, float alpha = 1f)
        {
            var s = Get("grid");
            if (s == null) return;
            var r = new GameObject("Grid", typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(screen, false); r.SetSiblingIndex(1);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var img = r.gameObject.AddComponent<Image>(); img.sprite = s; img.type = Image.Type.Tiled; img.color = new Color(1, 1, 1, alpha); img.raycastTarget = false;
        }
    }
}
