// Oyun içi ekonomi: altın, silah kilitleri (başta sadece tabanca), günlük ödül, silah kaplamaları.
// Her şey cihazda saklanır (PlayerPrefs). Gerçek parayla satış (IAP) ve ödüllü reklam bu altın sistemine bağlanacak.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Duello
{
    public class SkinDef
    {
        public string Id, Name; public int Price; public Color Tint = Color.white; public float Metal = -1, Smooth = -1;
        public Func<Texture2D> Tex; public Color Glow = Color.black;
    }

    public static class Economy
    {
        public static event Action Changed;
        public static void NotifyChanged() => Changed?.Invoke();

        public static readonly (string key, string name)[] Guns = { ("pistol", "FN 502"), ("ak", "AK-74M"), ("shotgun", "POMPALI"), ("sniper", "AWP") };
        /// <summary>Silah fiyatı (altın) ve sınıfı. Tabanca bedava, diğerleri kilitli başlar.</summary>
        public static int WeaponPrice(string k) => k switch { "ak" => 550, "shotgun" => 550, "sniper" => 1200, _ => 0 };
        public static string Rarity(string k) => k switch { "ak" => "NADİR", "shotgun" => "NADİR", "sniper" => "EFSANE", _ => "STANDART" };
        public static Color RarityColor(string k) => k switch { "sniper" => new Color(1f, 0.72f, 0.2f), "pistol" => new Color(0.55f, 0.85f, 0.6f), _ => new Color(0.4f, 0.65f, 1f) };
        public static bool OwnsWeapon(string k) => k == "pistol" || PlayerPrefs.GetInt("own_w_" + k, 0) == 1;
        public static void UnlockWeapon(string k) { if (OwnsWeapon(k)) return; PlayerPrefs.SetInt("own_w_" + k, 1); PlayerPrefs.Save(); Changed?.Invoke(); }
        public static bool BuyWeapon(string k) { if (OwnsWeapon(k)) return true; int p = WeaponPrice(k); if (Gold < p) return false; Gold -= p; UnlockWeapon(k); return true; }
        /// <summary>Maça başlarken eldeki silah.</summary>
        public static string Selected { get { var s = PlayerPrefs.GetString("sel_w", "pistol"); return OwnsWeapon(s) ? s : "pistol"; } set { if (OwnsWeapon(value)) { PlayerPrefs.SetString("sel_w", value); PlayerPrefs.Save(); Changed?.Invoke(); } } }
        public static void GrantSkin(string skin) { PlayerPrefs.SetInt("skin_own_" + skin, 1); PlayerPrefs.Save(); Changed?.Invoke(); }

        /// <summary>Silah modellerinde "silahın kendisi" olan malzemelerin ad parçaları (kollar hariç).</summary>
        public static readonly Dictionary<string, string[]> Body = new()
        {
            ["ak"] = new[] { "ak74m" }, ["shotgun"] = new[] { "remington" }, ["sniper"] = new[] { "awp_body" }, ["pistol"] = new[] { "material" },
        };

        public static readonly SkinDef[] Skins =
        {
            new() { Id = "std", Name = "FABRİKA", Price = 0 },
            new() { Id = "forest", Name = "ORMAN KAMUFLAJ", Price = 100, Tex = () => Camo(new Color(0.23f, 0.29f, 0.17f), new Color(0.36f, 0.38f, 0.22f), new Color(0.14f, 0.15f, 0.1f), new Color(0.48f, 0.43f, 0.3f), 11) },
            new() { Id = "desert", Name = "ÇÖL", Price = 100, Tex = () => Camo(new Color(0.66f, 0.56f, 0.4f), new Color(0.78f, 0.69f, 0.52f), new Color(0.5f, 0.39f, 0.26f), new Color(0.6f, 0.5f, 0.36f), 23) },
            new() { Id = "arctic", Name = "KUTUP", Price = 150, Tex = () => Camo(new Color(0.86f, 0.88f, 0.9f), new Color(0.66f, 0.7f, 0.74f), new Color(0.4f, 0.43f, 0.47f), new Color(0.95f, 0.96f, 0.97f), 37) },
            new() { Id = "carbon", Name = "KARBON", Price = 200, Tex = Carbon, Metal = 0.3f, Smooth = 0.75f },
            new() { Id = "crimson", Name = "KIZIL NEON", Price = 300, Tint = new Color(0.62f, 0.07f, 0.06f), Glow = new Color(0.5f, 0.04f, 0.02f), Metal = 0.35f, Smooth = 0.7f },
            new() { Id = "gold", Name = "ALTIN", Price = 500, Tint = new Color(1f, 0.79f, 0.36f), Glow = new Color(0.16f, 0.1f, 0.02f), Metal = 0.65f, Smooth = 0.8f },
        };

        public static int Gold { get => PlayerPrefs.GetInt("gold", 50); private set { PlayerPrefs.SetInt("gold", Mathf.Max(0, value)); PlayerPrefs.Save(); Changed?.Invoke(); } }
        public static void AddGold(int n) { if (n != 0) Gold += n; }

        /// <summary>Satın alınmış tek seferlik paketler (Kurucu, Deluxe).</summary>
        public static bool HasKit(string id) => PlayerPrefs.GetInt("kit_" + id, 0) == 1;
        public static void MarkKit(string id) { PlayerPrefs.SetInt("kit_" + id, 1); PlayerPrefs.Save(); }

        public static bool Owns(string skin) => skin == "std" || PlayerPrefs.GetInt("skin_own_" + skin, 0) == 1;
        public static string Equipped(string gun) { var s = PlayerPrefs.GetString("skin_eq_" + gun, "std"); return Owns(s) ? s : "std"; }
        public static SkinDef Get(string id) { foreach (var s in Skins) if (s.Id == id) return s; return Skins[0]; }

        public static bool Buy(string skin)
        {
            var d = Get(skin); if (Owns(skin)) return true;
            if (Gold < d.Price) return false;
            PlayerPrefs.SetInt("skin_own_" + skin, 1); Gold -= d.Price; return true;
        }
        public static void Equip(string gun, string skin) { if (!Owns(skin)) return; PlayerPrefs.SetString("skin_eq_" + gun, skin); PlayerPrefs.Save(); Changed?.Invoke(); }

        /// <summary>Maç sonu altın: skor, eleme ve galibiyetten.</summary>
        public static int MatchReward(int score, int kills, int heads, bool won, bool online)
            => Mathf.Clamp(1 + kills + heads / 2 + (won ? (online ? 8 : 3) : 0), 1, 20);

        public static bool DailyAvailable => PlayerPrefs.GetString("daily_last", "") != DateTime.Now.Date.ToString("yyyy-MM-dd");

        /// <summary>Haftanın fırsatı: her hafta bir altın paketi %50 fazla altın verir (pazartesi 00:00'da değişir).</summary>
        public static int WeeklyPack(int count)
        {
            var monday = new DateTime(2026, 1, 5);   // bir pazartesi
            int week = (int)Math.Floor((DateTime.Now.Date - monday).TotalDays / 7.0);
            return ((week % count) + count) % count;
        }
        public static TimeSpan WeeklyLeft()
        {
            var d = DateTime.Now; int dow = ((int)d.DayOfWeek + 6) % 7;   // pazartesi = 0
            return d.Date.AddDays(7 - dow) - d;
        }
        public const float WeeklyBonus = 0.5f;

        /// <summary>Günlük giriş ödülü: üst üste girdikçe artar (7 günde sıfırlanır). Bugün alınmadıysa verir, miktarı döner.</summary>
        public static (int gold, int day) ClaimDaily()
        {
            var today = DateTime.Now.Date; var todayS = today.ToString("yyyy-MM-dd");
            var last = PlayerPrefs.GetString("daily_last", "");
            if (last == todayS) return (0, 0);
            int streak = PlayerPrefs.GetInt("daily_streak", 0);
            streak = DateTime.TryParse(last, out var ld) && (today - ld.Date).TotalDays <= 1.01 ? streak % 7 + 1 : 1;
            int g = 5 + (streak - 1) * 2 + (streak == 7 ? 15 : 0);
            PlayerPrefs.SetString("daily_last", todayS); PlayerPrefs.SetInt("daily_streak", streak);
            AddGold(g); return (g, streak);
        }

        // ---------- kaplamayı modele uygula ----------
        static readonly Dictionary<Renderer, Material[]> s_Orig = new();
        static readonly Dictionary<string, Texture2D> s_Tex = new();

        public static void Apply(GameObject root, string gun, string skinId = null)
        {
            if (!root || !Body.TryGetValue(gun, out var tokens)) return;
            var skin = Get(skinId ?? Equipped(gun));
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!s_Orig.TryGetValue(r, out var orig)) { orig = r.sharedMaterials; s_Orig[r] = orig; }
                var mats = new Material[orig.Length]; bool any = false;
                for (int i = 0; i < orig.Length; i++)
                {
                    var m = orig[i]; mats[i] = m; if (!m) continue;
                    var n = m.name.ToLowerInvariant(); bool body = false; foreach (var t in tokens) if (n.Contains(t)) body = true;
                    if (!body || skin.Id == "std") continue;
                    var c = new Material(m) { name = m.name + " (" + skin.Id + ")" }; any = true;
                    if (skin.Tex != null)
                    {
                        if (!s_Tex.TryGetValue(skin.Id, out var tx) || !tx) s_Tex[skin.Id] = tx = skin.Tex();
                        SetTex(c, tx);
                    }
                    else if (skin.Tint != Color.white) SetTex(c, Texture2D.whiteTexture);   // düz renk kaplama: eski doku altta kalmasın
                    SetColor(c, skin.Tint);
                    if (skin.Metal >= 0) { SetF(c, "metallicFactor", skin.Metal); SetF(c, "_Metallic", skin.Metal); }
                    if (skin.Smooth >= 0) { SetF(c, "roughnessFactor", 1 - skin.Smooth); SetF(c, "_Glossiness", skin.Smooth); }
                    if (skin.Glow != Color.black) { if (c.HasProperty("emissiveFactor")) c.SetColor("emissiveFactor", skin.Glow); if (c.HasProperty("_EmissionColor")) { c.EnableKeyword("_EMISSION"); c.SetColor("_EmissionColor", skin.Glow); } }
                    mats[i] = c;
                }
                r.sharedMaterials = any ? mats : orig;
            }
        }

        static void SetTex(Material m, Texture t)
        {
            foreach (var p in new[] { "baseColorTexture", "_MainTex", "_BaseMap" }) if (m.HasProperty(p)) m.SetTexture(p, t);
        }
        static void SetColor(Material m, Color c)
        {
            foreach (var p in new[] { "baseColorFactor", "_Color", "_BaseColor" }) if (m.HasProperty(p)) m.SetColor(p, c);
        }
        static void SetF(Material m, string p, float v) { if (m.HasProperty(p)) m.SetFloat(p, v); }

        // ---------- dokular ----------
        static Texture2D Camo(Color a, Color b, Color c, Color d, int seed)
        {
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "camo" };
            var px = new Color32[N * N]; float o = seed * 13.7f;
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N;
                float n1 = Tile(u, v, 5, o), n2 = Tile(u, v, 9, o + 50), n3 = Tile(u, v, 14, o + 99);
                var col = a; if (n1 > 0.55f) col = b; if (n2 > 0.6f) col = c; if (n3 > 0.68f) col = d;
                float g = (Mathf.PerlinNoise(x * 0.5f + o, y * 0.5f) - 0.5f) * 0.05f;
                px[y * N + x] = new Color(col.r + g, col.g + g, col.b + g, 1);
            }
            t.SetPixels32(px); t.Apply(true); return t;
        }
        // döşenebilir gürültü (kenarlar birleşsin)
        static float Tile(float u, float v, float f, float o)
        {
            float a = Mathf.PerlinNoise(u * f + o, v * f + o), b = Mathf.PerlinNoise((u - 1) * f + o, v * f + o);
            float c = Mathf.PerlinNoise(u * f + o, (v - 1) * f + o), d = Mathf.PerlinNoise((u - 1) * f + o, (v - 1) * f + o);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }
        static Texture2D Carbon()
        {
            const int N = 128; var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "carbon" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int cx = x / 8, cy = y / 8; bool h = ((cx + cy) & 1) == 0;
                float f = h ? (x % 8) / 8f : (y % 8) / 8f; float s = 0.07f + 0.09f * Mathf.Sin(f * Mathf.PI);
                px[y * N + x] = new Color(s, s, s * 1.08f, 1);
            }
            t.SetPixels32(px); t.Apply(true); return t;
        }
    }
}
