// Eldeki silah: modeli yükler, animasyonları (bekleme, ateş, şarjör, çekme) oynatır, nişan, geri tepme ve salınım.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Duello
{
    public class ViewModel : MonoBehaviour
    {
        class Rig
        {
            public WeaponDef Def; public GameObject Root; public Transform Flash;
            public Animation Legacy; public Animator Anim;
            public AnimationClip Idle, Fire, Reload, Draw;
            public PlayableGraph Graph; public AnimationMixerPlayable Mixer; public AnimationClipPlayable[] Clips;
            public int Playing; public float Until;
        }

        readonly Dictionary<string, Rig> m_Rigs = new();
        Rig m_Cur; string m_Want;
        Transform m_Pivot; Camera m_View; Transform m_Cam;
        Material m_FlashMat; float m_FlashT;
        public float Ads;           // 0..1
        public float Kick;          // geri tepme
        public float Swap;          // 1 → 0 silah değişimi
        public bool Hidden;         // dürbün açıkken
        Quaternion m_PrevRot; Vector2 m_Sway;
        // eğim ataleti (yaylı): konum ve açı gecikmesi, yürüme sallantısı
        Vector3 m_SwP, m_SwPV, m_SwR, m_SwRV, m_PrevPos; float m_Speed, m_BobPh;
        float m_Low;   // aşağı bakınca silahı indirme (0..1)
        /// <summary>Silahın gerçekte nişan aldığı yerin ekran merkezinden kayması (piksel) ve yatma açısı: artı işareti bunu izler.</summary>
        public Vector2 AimPx { get; private set; }
        public float AimRoll { get; private set; }
        public float Low => m_Low;
        public float BaseFov { get; private set; } = 50f;

        public void Init(Camera arCam, Camera viewCam)
        {
            m_Cam = arCam.transform; m_View = viewCam;
            m_Pivot = new GameObject("Gun Pivot").transform;
            m_Pivot.SetParent(viewCam.transform, false);
            SetLayer(m_Pivot.gameObject);
            m_FlashMat = new Material(Shader.Find("Legacy Shaders/Particles/Additive")) { mainTexture = FlashTexture() };
            foreach (var w in Weapons.All) Load(w);
            m_PrevRot = m_Cam.rotation; m_PrevPos = m_Cam.position;
        }

        void Load(WeaponDef w)
        {
            var prefab = Resources.Load<GameObject>(w.Model);
            if (prefab == null) { Debug.LogError("[Duello] silah modeli yok: " + w.Model); return; }
            var r = new Rig { Def = w, Root = Instantiate(prefab, m_Pivot) };
            r.Root.name = w.Key;
            r.Root.transform.localPosition = w.Pos;
            r.Root.transform.localRotation = Quaternion.identity;
            r.Root.transform.localScale = Vector3.one * w.Scale;
            foreach (var mr in r.Root.GetComponentsInChildren<Renderer>(true))
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                if (mr is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
            var clips = Resources.LoadAll<AnimationClip>(w.Model);
            r.Idle = Find(clips, w.IdleClip); r.Fire = Find(clips, w.FireClip); r.Reload = Find(clips, w.ReloadClip); r.Draw = Find(clips, w.DrawClip);
            var any = r.Idle ?? r.Fire;
            if (any != null && any.legacy)
            {
                r.Legacy = r.Root.GetComponent<Animation>(); if (!r.Legacy) r.Legacy = r.Root.AddComponent<Animation>();
                foreach (var c in new[] { r.Idle, r.Fire, r.Reload, r.Draw }) if (c != null && r.Legacy.GetClip(c.name) == null) r.Legacy.AddClip(c, c.name);
                if (r.Idle != null) { r.Legacy[r.Idle.name].wrapMode = WrapMode.Loop; r.Legacy[r.Idle.name].speed = w.IdleRate; r.Legacy.Play(r.Idle.name); }
            }
            else if (any != null)
            {
                r.Anim = r.Root.GetComponent<Animator>(); if (!r.Anim) r.Anim = r.Root.AddComponent<Animator>();
                r.Anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                r.Graph = PlayableGraph.Create("gun_" + w.Key);
                r.Graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                var src = new[] { r.Idle, r.Fire, r.Reload, r.Draw };
                r.Mixer = AnimationMixerPlayable.Create(r.Graph, src.Length);
                r.Clips = new AnimationClipPlayable[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    if (src[i] == null) continue;
                    r.Clips[i] = AnimationClipPlayable.Create(r.Graph, src[i]);
                    r.Graph.Connect(r.Clips[i], 0, r.Mixer, i);
                    r.Mixer.SetInputWeight(i, i == 0 ? 1 : 0);
                }
                if (r.Idle != null) r.Clips[0].SetSpeed(w.IdleRate);
                var output = AnimationPlayableOutput.Create(r.Graph, "out", r.Anim);
                output.SetSourcePlayable(r.Mixer);
                r.Graph.Play();
            }
            var fl = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(fl.GetComponent<Collider>());
            fl.name = "Muzzle Flash";
            fl.transform.SetParent(r.Root.transform, false);
            fl.transform.localPosition = w.Flash;
            fl.transform.localScale = Vector3.one * w.FlashSize;
            fl.GetComponent<MeshRenderer>().sharedMaterial = m_FlashMat;
            fl.SetActive(false);
            r.Flash = fl.transform;
            HandsOnly(r.Root);
            SetLayer(r.Root);
            r.Root.SetActive(false);
            m_Rigs[w.Key] = r;
            Economy.Apply(r.Root, w.Key);
        }

        /// <summary>Kolları gizler, sadece eldivenli eller kalır: ağırlığı üst kol / ön kol kemiklerinde olan üçgenler çıkarılır.
        /// Bilek (el ile ön kolun karıştığı yer) kalır, böylece eldiven bilekte biter.</summary>
        static void HandsOnly(GameObject root)
        {
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var src = smr.sharedMesh; var bones = smr.bones;
                if (src == null || bones == null || bones.Length == 0 || !src.isReadable) continue;
                var arm = new bool[bones.Length]; bool anyArm = false;
                for (int b = 0; b < bones.Length; b++)
                {
                    var n = bones[b] ? bones[b].name.ToLowerInvariant() : "";
                    arm[b] = !n.Contains("hand") && (n.Contains("uparm") || n.Contains("forearm") || n.Contains("twist") || n.StartsWith("arm_") || n.Contains("shoulder") || n.Contains("clavicle"));
                    anyArm |= arm[b];
                }
                if (!anyArm) continue;
                var bw = src.boneWeights; if (bw == null || bw.Length != src.vertexCount) continue;
                var armW = new float[bw.Length];
                for (int v = 0; v < bw.Length; v++)
                {
                    var x = bw[v]; float a = 0;
                    if (x.boneIndex0 < arm.Length && arm[x.boneIndex0]) a += x.weight0;
                    if (x.boneIndex1 < arm.Length && arm[x.boneIndex1]) a += x.weight1;
                    if (x.boneIndex2 < arm.Length && arm[x.boneIndex2]) a += x.weight2;
                    if (x.boneIndex3 < arm.Length && arm[x.boneIndex3]) a += x.weight3;
                    armW[v] = a;
                }
                var m = Instantiate(src); m.name = src.name + " (eller)"; int removed = 0;
                for (int sm = 0; sm < m.subMeshCount; sm++)
                {
                    var tri = m.GetTriangles(sm); var keep = new List<int>(tri.Length);
                    for (int t = 0; t < tri.Length; t += 3)
                    {
                        if (armW[tri[t]] > 0.6f && armW[tri[t + 1]] > 0.6f && armW[tri[t + 2]] > 0.6f) { removed++; continue; }
                        keep.Add(tri[t]); keep.Add(tri[t + 1]); keep.Add(tri[t + 2]);
                    }
                    m.SetTriangles(keep, sm, false);
                }
                if (removed == 0) { Destroy(m); continue; }
                smr.sharedMesh = m;
                Debug.Log($"[Duello] {root.name}: kol gizlendi ({removed} üçgen)");
            }
        }

        static AnimationClip Find(AnimationClip[] clips, string n)
        {
            if (string.IsNullOrEmpty(n)) return null;
            foreach (var c in clips) if (c.name == n || c.name.EndsWith("|" + n) || c.name.EndsWith(n)) return c;
            return null;
        }

        static void SetLayer(GameObject g) { foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ArRig.ViewLayer; }

        public void Want(string key) { m_Want = key; if (m_Cur == null) Show(key); }

        void Show(string key)
        {
            if (!m_Rigs.TryGetValue(key, out var r)) return;
            foreach (var q in m_Rigs.Values) q.Root.SetActive(q == r);
            m_Cur = r;
            Play(r, 3, 1f);
        }

        // 0 bekleme, 1 ateş, 2 şarjör, 3 çekme
        void Play(Rig r, int idx, float speed)
        {
            var clip = idx switch { 1 => r.Fire, 2 => r.Reload, 3 => r.Draw, _ => r.Idle };
            if (clip == null) return;
            if (r.Legacy != null)
            {
                var st = r.Legacy[clip.name]; if (st == null) return;
                st.speed = idx == 0 ? r.Def.IdleRate : speed;
                if (idx == 0) { r.Legacy.CrossFade(clip.name, 0.12f); return; }
                st.wrapMode = WrapMode.Once; st.time = 0; r.Legacy.Play(clip.name);
                r.Legacy.CrossFadeQueued(r.Idle != null ? r.Idle.name : clip.name, 0.1f, QueueMode.CompleteOthers);
                return;
            }
            if (!r.Graph.IsValid()) return;
            for (int i = 0; i < r.Clips.Length; i++) if (r.Clips[i].IsValid()) r.Mixer.SetInputWeight(i, i == idx ? 1 : 0);
            if (idx != 0) { r.Clips[idx].SetTime(0); r.Clips[idx].SetSpeed(speed); r.Playing = idx; r.Until = Time.time + clip.length / Mathf.Max(0.05f, speed); }
        }

        public void Fire()
        {
            if (m_Cur == null) return;
            var w = m_Cur.Def; var len = m_Cur.Fire ? m_Cur.Fire.length : 0.2f;
            Play(m_Cur, 1, w.FitFire ? Mathf.Max(1f, len / (w.Interval * 0.95f)) : 1f);
            if (!(w.Scope && Ads > 0.6f)) { m_FlashT = 0.045f; m_Cur.Flash.gameObject.SetActive(true); m_Cur.Flash.localRotation = Quaternion.Euler(0, 0, Random.Range(0, 360f)); m_Cur.Flash.localScale = Vector3.one * w.FlashSize * Random.Range(0.85f, 1.4f); }
            Kick = Mathf.Min(2.6f, w.Kick);
            // gerçekçi geri tepme: namlu kalkar, silah geri gelir, rastgele yana ve yatar; yay toparlar
            float k = w.Kick * (1f - Ads * 0.55f);
            m_SwRV += new Vector3(-Random.Range(100f, 140f), Random.Range(-40f, 40f), Random.Range(-70f, 70f)) * k;
            m_SwPV += new Vector3(Random.Range(-0.08f, 0.08f), 0.15f, -0.55f) * k;
            Bodycam.Kick(w.Kick);
        }

        public void ReloadAnim(float dur)
        {
            if (m_Cur?.Reload == null) return;
            Play(m_Cur, 2, m_Cur.Reload.length / Mathf.Max(0.2f, dur));
        }

        /// <summary>Namlu ucunun dünya konumu (mermi izi için).</summary>
        public Vector3 Muzzle => m_Cur != null ? m_Cur.Flash.position : m_View.transform.position;
        public WeaponDef Current => m_Cur?.Def;

        void Update()
        {
            if (m_Cur == null) return;
            float dt = Time.deltaTime, t = Time.time;
            if (m_Want != null && m_Want != m_Cur.Def.Key && Swap < 0.55f) Show(m_Want);
            Swap = Mathf.Max(0, Swap - dt * 3.2f);
            Kick = Mathf.Max(0, Kick - dt * 9f);
            foreach (var r in m_Rigs.Values)
                if (r.Graph.IsValid() && r.Playing != 0 && t >= r.Until) { Play(r, 0, 1); r.Playing = 0; }
            if (m_FlashT > 0) { m_FlashT -= dt; if (m_FlashT <= 0) m_Cur.Flash.gameObject.SetActive(false); else m_Cur.Flash.rotation = Quaternion.LookRotation(m_View.transform.forward, m_View.transform.up) * Quaternion.Euler(0, 0, m_Cur.Flash.localEulerAngles.z); }

            // telefonu çevirince/eğince silah geriden gelir, döndüğün yöne yatar, sonra yerine oturur (yay)
            var dq = Quaternion.Inverse(m_PrevRot) * m_Cam.rotation; m_PrevRot = m_Cam.rotation;
            dq.ToAngleAxis(out var ang, out var axis); if (ang > 180) ang -= 360;
            if (float.IsNaN(axis.x) || float.IsInfinity(axis.x)) { axis = Vector3.zero; ang = 0; }
            var av = axis * (ang * Mathf.Deg2Rad / Mathf.Max(dt, 0.001f));   // rad/sn, kameraya göre: x eğme(pitch), y dönme(yaw), z yatırma(roll)
            float hold = 1 - Ads * 0.7f;
            var tP = new Vector3(Mathf.Clamp(-av.y * 0.010f, -0.03f, 0.03f), Mathf.Clamp(av.x * 0.010f, -0.025f, 0.025f), 0) * hold;
            var tR = new Vector3(
                Mathf.Clamp(av.x * 2.2f, -6f, 6f),                         // yukarı bakınca namlu biraz geride kalır
                Mathf.Clamp(-av.y * 2.6f, -7f, 7f),                        // yana dönünce namlu geride kalır
                Mathf.Clamp(av.y * 4.5f - av.z * 3.5f, -10f, 10f)) * hold;  // dönüş yönüne yatar, telefon yatınca ters yatıp toparlanır
            Spring(ref m_SwP, ref m_SwPV, tP, 140f, 15f, dt);
            Spring(ref m_SwR, ref m_SwRV, tR, 140f, 15f, dt);
            m_Sway = new Vector2(m_SwP.x, m_SwP.y);

            // yürürken silah hafif sallanır (AR'da gerçek adımlar)
            var mv = m_Cam.position - m_PrevPos; m_PrevPos = m_Cam.position; mv.y = 0;
            m_Speed = Mathf.Lerp(m_Speed, Mathf.Min(2f, mv.magnitude / Mathf.Max(dt, 0.001f)), Mathf.Min(1, dt * 5));
            m_BobPh += dt * (4f + m_Speed * 5f);
            float bob = Mathf.Clamp01(m_Speed / 1.2f) * hold;
            m_Sway.x += Mathf.Sin(m_BobPh) * 0.006f * bob;
            m_Sway.y += -Mathf.Abs(Mathf.Cos(m_BobPh)) * 0.005f * bob;

            float asp = (float)Screen.width / Mathf.Max(1, Screen.height);
            BaseFov = asp >= 1 ? 50f : 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(25f * Mathf.Deg2Rad) * Mathf.Min(1.9f, 1.15f / asp));
            var w = m_Cur.Def;
            m_View.fieldOfView = BaseFov - w.AdsFov * Ads;
            float idle = 1 - Ads * 0.8f, dip = Mathf.Sin(Mathf.Min(1, Swap) * Mathf.PI) * 0.26f;
            float pf = asp < 1 ? (1 - Ads) * Mathf.Clamp01((1 - asp) * 2.2f) : 0;
            var po = Weapons.PortraitOff;
            // dikeyde ekran dar: nişan alırken silah biraz daha ileri gider ki gövdesi görüşü kapatmasın
            float pa = asp < 1 ? Ads * Mathf.Clamp01((1 - asp) * 2.2f) : 0;
            m_Pivot.localPosition = new Vector3(
                w.AdsOff.x * Ads + po.x * pf + Mathf.Sin(t * 1.3f) * 0.0015f * idle + m_Sway.x,
                w.AdsOff.y * Ads + po.y * pf + Mathf.Sin(t * 2.1f) * 0.0012f * idle + m_Sway.y - dip,
                w.AdsOff.z * Ads + po.z * pf + 0.08f * pa - Kick * 0.012f * (1 - Ads * 0.5f) + m_SwP.z);
            // aşağı bakınca silah gövdeye doğru iner, namlu yere döner (videodaki gibi)
            float fy = m_Cam.forward.y;
            float lowT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.45f, -0.85f, fy)) * (1f - Ads);
            m_Low = Mathf.Lerp(m_Low, lowT, Mathf.Min(1, dt * 6f));
            m_Pivot.localPosition += new Vector3(0.015f, -0.05f, -0.035f) * m_Low;
            float kickDeg = Kick * 0.035f * (1 - Ads * 0.5f) * Mathf.Rad2Deg;
            float roll = m_SwR.z + Mathf.Sin(m_BobPh * 0.5f) * 1.2f * bob + 14f * m_Low;
            m_Pivot.localRotation = Quaternion.Euler(-(kickDeg + dip * 3 * Mathf.Rad2Deg) + m_SwR.x + 32f * m_Low, m_SwR.y - 6f * m_Low, roll);
            // artı işareti: namlunun baktığı yer (geri tepmede yukarı kalkar, yaylanınca kayar, silah yatınca döner)
            float fpx = Screen.height / (2f * Mathf.Tan(m_View.fieldOfView * 0.5f * Mathf.Deg2Rad));
            float yaw = Mathf.Clamp(m_SwR.y, -12f, 12f), up = Mathf.Clamp(kickDeg - m_SwR.x, -12f, 14f);
            AimPx = new Vector2(Mathf.Tan(yaw * Mathf.Deg2Rad), Mathf.Tan(up * Mathf.Deg2Rad)) * fpx * 0.85f;
            AimRoll = roll;
            m_Pivot.gameObject.SetActive(!Hidden);
        }

        static void Spring(ref Vector3 x, ref Vector3 v, Vector3 target, float k, float c, float dt)
        {
            dt = Mathf.Min(dt, 0.05f);
            v += ((target - x) * k - v * c) * dt;
            x += v * dt;
        }

        static Texture2D FlashTexture()
        {
            const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x - N / 2f) / (N / 2f), dy = (y - N / 2f) / (N / 2f), r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Atan2(dy, dx), star = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2.5f)), 6f) * (1 - r);
                float core = Mathf.Clamp01(1 - r * 1.6f), v = Mathf.Clamp01(core + star * 0.9f);
                var c = Color.Lerp(new Color(1f, 0.45f, 0.05f), new Color(1f, 0.97f, 0.85f), core);
                px[y * N + x] = (Color32)(c * v);
            }
            tex.SetPixels32(px); tex.Apply(); return tex;
        }

        public void ApplySkins() { foreach (var kv in m_Rigs) Economy.Apply(kv.Value.Root, kv.Key); }
        /// <summary>Deneme: belli silaha belli kaplamayı geçici uygula.</summary>
        public void ApplySkin(string key, string skin) { if (m_Rigs.TryGetValue(key, out var r)) Economy.Apply(r.Root, key, skin); }

        void OnDestroy() { foreach (var r in m_Rigs.Values) if (r.Graph.IsValid()) r.Graph.Destroy(); }
    }
}
