// Web sürümündeki vuruş bölgeleriyle birebir: kafa (daire), gövde (kalın çizgi), kol ve bacaklar.
// Sadece kameranın gerçekten gördüğü bölgeler hedef olur: masanın arkasındaki bacak vurulamaz.
using System.Collections.Generic;
using UnityEngine;

namespace Duello
{
    public enum Zone { None, Head, Torso, Limb }

    public struct Seg { public Vector2 A, B; public float R; }

    public class BodyZones
    {
        public bool Valid;
        public Vector2 HeadC; public float HeadR; public bool HasHead;
        public Seg Torso; public bool HasTorso;
        public readonly List<Seg> Limbs = new();
        public float Ref;

        const float V = 0.55f;

        public void Build(PoseTracker p)
        {
            Valid = false; HasHead = false; HasTorso = false; Limbs.Clear();
            if (p == null || !p.HasPose) return;
            var s = p.Screen; var v = p.Vis;
            Vector2 sh = (s[11] + s[12]) * 0.5f, hip = (s[23] + s[24]) * 0.5f;
            float shV = Mathf.Min(v[11], v[12]), hipV = Mathf.Min(v[23], v[24]);
            if (shV < V && v[0] < V) return;
            float sw = Vector2.Distance(s[11], s[12]);
            float th = hipV > V ? Vector2.Distance(sh, hip) : sw * 1.5f;
            Ref = Mathf.Max(sw, th * 0.6f, 12f);
            bool ears = v[7] > V && v[8] > V;
            if (v[0] > V || ears)
            {
                HasHead = true;
                HeadC = ears ? (s[7] + s[8]) * 0.5f : s[0];
                HeadR = Mathf.Max(Ref * 0.3f, ears ? Vector2.Distance(s[7], s[8]) * 0.7f : 0f);
            }
            if (shV >= V)
            {
                Vector2 b = hipV > V ? hip : new Vector2(sh.x + (hip.x - sh.x) * 0.35f, sh.y + (hipV > 0.2f ? hip.y - sh.y : -th) * 0.35f);
                Torso = new Seg { A = sh, B = b, R = Mathf.Max(sw * 0.5f, Ref * 0.36f) };
                HasTorso = true;
            }
            Limb(p, 11, 13, 0.15f); Limb(p, 13, 15, 0.13f); Limb(p, 12, 14, 0.15f); Limb(p, 14, 16, 0.13f);
            Limb(p, 23, 25, 0.20f); Limb(p, 25, 27, 0.16f); Limb(p, 24, 26, 0.20f); Limb(p, 26, 28, 0.16f);
            Valid = true;
        }

        void Limb(PoseTracker p, int i, int j, float r)
        {
            if (p.Vis[i] > V && p.Vis[j] > V) Limbs.Add(new Seg { A = p.Screen[i], B = p.Screen[j], R = Ref * r });
        }

        public Zone Test(Vector2 pt)
        {
            if (!Valid) return Zone.None;
            if (HasHead && Vector2.Distance(pt, HeadC) <= HeadR) return Zone.Head;
            if (HasTorso && SegDist(pt, Torso.A, Torso.B) <= Torso.R) return Zone.Torso;
            foreach (var l in Limbs) if (SegDist(pt, l.A, l.B) <= l.R) return Zone.Limb;
            return Zone.None;
        }

        /// <summary>Patlama: gövdenin ya da kafanın merkezi, verilen ekran dairesinin içinde mi.</summary>
        public bool InCircle(Vector2 c, float r)
        {
            if (!Valid) return false;
            if (HasTorso && SegDist(c, Torso.A, Torso.B) <= r + Torso.R) return true;
            return HasHead && Vector2.Distance(c, HeadC) <= r + HeadR;
        }

        public static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var d = b - a; var l2 = d.sqrMagnitude; if (l2 < 1e-6f) l2 = 1;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, d) / l2);
            return Vector2.Distance(p, a + d * t);
        }
    }
}
