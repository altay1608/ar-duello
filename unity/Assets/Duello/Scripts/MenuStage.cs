// 3B başlangıç menüsü: karanlık beton salon, kaidede dönen gerçek silah modelleri (sırayla değişir),
// tepeden ışık huzmesi, havada toz, arkada süzülen keşif drone'u, yavaşça dolaşan kamera.
// Ayrı katmanda (MenuLayer) ve AR dünyasından uzakta kurulur; menüdeyken kendi kamerası her şeyin üstüne çizer.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Duello
{
    public class MenuStage : MonoBehaviour
    {
        public const int MenuLayer = 29, IconLayer = 28;
        static readonly Color ShowBg = new(0.07f, 0.12f, 0.21f);
        static readonly Vector3 Origin = new(0, -500, 0);
        static readonly (string key, string model, string name, float len, string[] body)[] Guns =
        {
            ("ak", "Models3D/ak74/ak74", "AK-74M", 1.5f, new[] { "ak74m" }),
            ("shotgun", "Models3D/shotgun/shotgun", "REMINGTON 870", 1.5f, new[] { "remington" }),
            ("sniper", "Models3D/sniper/sniper", "AWP", 1.75f, new[] { "awp" }),
            ("pistol", "Models3D/pistol/pistol", "FN 502", 0.78f, new[] { "material" }),
        };

        public Func<bool> Visible;
        public string DebugInfo() => $"show={Showcase} on={m_On} cam={(m_Cam ? m_Cam.transform.localPosition.ToString() + " mask=" + m_Cam.cullingMask + " en=" + m_Cam.enabled : "-")} cur={(m_Cur ? m_Cur.name + " L" + m_Cur.gameObject.layer + " act=" + m_Cur.gameObject.activeInHierarchy + " sc=" + m_Cur.localScale + " par=" + m_Cur.parent.name : "-")} force={m_ForceGun}";
        /// <summary>Paket penceresi: sadece silah, temiz lacivert zemin, yandan görünüm, hafif salınım.</summary>
        public bool Showcase;
        bool m_WasShow;
        Camera m_IconCam; Transform m_IconPivot; readonly Dictionary<string, RenderTexture> m_Icons = new();
        string m_ForceGun, m_ForceSkin;
        public Action<string> OnWeapon;

        Camera m_Cam; Transform m_Root, m_Turn, m_Drone, m_Beam; Light m_Blink;
        readonly Dictionary<string, Transform> m_Holders = new();
        Transform m_Cur; int m_Idx; float m_T, m_Next, m_Swap = 1;
        ParticleSystem m_Dust;
        bool m_On;

        public void Init()
        {
            m_Root = new GameObject("Menu Stage").transform; m_Root.SetParent(transform, false); m_Root.position = Origin;

            var camGo = new GameObject("Menu Camera"); camGo.transform.SetParent(m_Root, false);
            m_Cam = camGo.AddComponent<Camera>();
            m_Cam.clearFlags = CameraClearFlags.SolidColor; m_Cam.backgroundColor = new Color(0.02f, 0.027f, 0.04f);
            m_Cam.cullingMask = 1 << MenuLayer; m_Cam.depth = 20; m_Cam.nearClipPlane = 0.05f; m_Cam.farClipPlane = 40f;
            m_Cam.usePhysicalProperties = true; m_Cam.fieldOfView = 38f;
            m_Cam.allowHDR = false; m_Cam.enabled = false;

            var spec = Shader.Find("Legacy Shaders/Specular") ?? Shader.Find("Legacy Shaders/Diffuse");
            var add = Shader.Find("Legacy Shaders/Particles/Additive");
            var unlit = Shader.Find("Unlit/Color");

            // salon
            var floorMat = new Material(spec) { mainTexture = Concrete(new Color(0.24f, 0.25f, 0.26f), 256, 18), color = new Color(0.75f, 0.75f, 0.75f) };
            floorMat.mainTextureScale = new Vector2(5, 5); floorMat.SetFloat("_Shininess", 0.08f); floorMat.SetColor("_SpecColor", new Color(0.15f, 0.15f, 0.15f));
            Box("Floor", new Vector3(0, -0.05f, 0), new Vector3(30, 0.1f, 30), floorMat);
            var wallMat = new Material(spec) { mainTexture = Concrete(new Color(0.18f, 0.19f, 0.2f), 256, 30), color = new Color(0.7f, 0.7f, 0.7f) };
            wallMat.mainTextureScale = new Vector2(4, 1.5f); wallMat.SetColor("_SpecColor", Color.black);
            Box("Wall", new Vector3(0, 4, -5.05f), new Vector3(30, 8, 0.1f), wallMat);
            foreach (var x in new[] { -3.2f, 3.2f, -7f, 7f }) Box("Pillar", new Vector3(x, 4, -4.4f), new Vector3(0.7f, 8, 0.7f), wallMat);
            var crateMat = new Material(spec) { mainTexture = Concrete(new Color(0.29f, 0.3f, 0.22f), 128, 6) }; crateMat.SetColor("_SpecColor", new Color(0.1f, 0.1f, 0.1f));
            foreach (var (x, z, s, r) in new[] { (-2.4f, -2.6f, 0.7f, 17f), (-1.7f, -3.1f, 0.5f, -11f), (2.6f, -2.9f, 0.8f, 34f), (2.2f, -1.9f, 0.45f, 6f) })
                Box("Crate", new Vector3(x, s / 2, z), Vector3.one * s, crateMat).localRotation = Quaternion.Euler(0, r, 0);
            foreach (var x in new[] { -5f, 5f })
            {
                Box("Lamp", new Vector3(x, 3.4f, -4.95f), new Vector3(0.9f, 0.06f, 0.06f), new Material(unlit) { color = new Color(1f, 0.69f, 0.38f) });
                PointLight(new Vector3(x, 3.2f, -4.4f), new Color(1f, 0.63f, 0.25f), 1.2f, 5f);
            }

            // kaide
            var pedMat = new Material(spec) { color = new Color(0.08f, 0.09f, 0.1f) }; pedMat.SetColor("_SpecColor", new Color(0.7f, 0.7f, 0.7f)); pedMat.SetFloat("_Shininess", 0.5f);
            var ped = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Setup(ped, "Pedestal", new Vector3(0, 0.45f, 0), new Vector3(1.04f, 0.45f, 1.04f), pedMat);
            var plateMat = new Material(spec) { mainTexture = PlateTex() }; plateMat.SetColor("_SpecColor", new Color(0.6f, 0.6f, 0.6f)); plateMat.SetFloat("_Shininess", 0.35f);
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Setup(plate, "Plate", new Vector3(0, 0.9f, 0), new Vector3(1.0f, 0.004f, 1.0f), plateMat);
            var ringMat = new Material(unlit) { color = new Color(1f, 0.23f, 0.18f) };
            Ring(0.905f, 0.52f, ringMat); Ring(0.06f, 0.58f, ringMat);

            // ışıklar
            var spot = new GameObject("Spot").AddComponent<Light>(); spot.transform.SetParent(m_Root, false);
            spot.type = LightType.Spot; spot.color = new Color(1f, 0.94f, 0.85f); spot.intensity = 6f; spot.range = 10f; spot.spotAngle = 44f;
            spot.transform.localPosition = new Vector3(0, 5.2f, 0.4f); spot.transform.LookAt(m_Root.TransformPoint(new Vector3(0, 0.9f, 0)));
            spot.shadows = LightShadows.Soft; spot.shadowStrength = 0.85f; spot.cullingMask = 1 << MenuLayer;
            PointLight(new Vector3(-2.6f, 1.6f, -1.6f), new Color(1f, 0.16f, 0.1f), 2.2f, 7f);
            PointLight(new Vector3(2.8f, 1.8f, -1.2f), new Color(0.16f, 0.42f, 1f), 2.0f, 7f);
            PointLight(new Vector3(0.6f, 1.9f, 2.4f), new Color(0.6f, 0.65f, 0.75f), 1.2f, 6f);   // önden hafif dolgu

            // ışık huzmesi
            m_Beam = new GameObject("Beam").transform; m_Beam.SetParent(m_Root, false); m_Beam.localPosition = new Vector3(0, 0.9f, 0.2f);
            m_Beam.gameObject.layer = MenuLayer;
            m_Beam.gameObject.AddComponent<MeshFilter>().sharedMesh = ConeMesh(0.95f, 0.06f, 4.3f, 48);
            m_Beam.gameObject.AddComponent<MeshRenderer>().sharedMaterial = new Material(add) { mainTexture = BeamTex(), color = new Color(0.5f, 0.46f, 0.39f, 0.5f) };

            // toz
            var dg = new GameObject("Dust"); dg.layer = MenuLayer; dg.transform.SetParent(m_Root, false); dg.transform.localPosition = new Vector3(0, 2, 0);
            m_Dust = dg.AddComponent<ParticleSystem>(); m_Dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = m_Dust.main; main.loop = true; main.startLifetime = 14f; main.startSpeed = 0.03f; main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
            main.maxParticles = 700; main.simulationSpace = ParticleSystemSimulationSpace.World; main.prewarm = true; main.startColor = new Color(1f, 0.93f, 0.8f, 0.55f);
            var em = m_Dust.emission; em.rateOverTime = 50;
            var sh = m_Dust.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(5, 4, 4);
            var nz = m_Dust.noise; nz.enabled = true; nz.strength = 0.05f; nz.frequency = 0.2f;
            var pr = dg.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = new Material(add) { mainTexture = DotTex() };
            m_Dust.Play();

            // dönen silah ve drone
            m_Turn = new GameObject("Turntable").transform; m_Turn.SetParent(m_Root, false); m_Turn.localPosition = new Vector3(0, 1.12f, 0);
            var dp = Resources.Load<GameObject>("Models3D/drone/drone");
            if (dp)
            {
                m_Drone = Instantiate(dp, m_Root).transform; m_Drone.name = "Menu Drone";
                m_Drone.localScale = Vector3.one * 0.17f; m_Drone.localPosition = new Vector3(-1.5f, 1.75f, -1.9f);
                SetLayer(m_Drone, MenuLayer);
                foreach (var a in m_Drone.GetComponentsInChildren<Animation>(true)) a.enabled = false;
                m_Blink = new GameObject("Blink").AddComponent<Light>(); m_Blink.transform.SetParent(m_Drone, false);
                m_Blink.type = LightType.Point; m_Blink.color = Color.red; m_Blink.range = 1.2f; m_Blink.cullingMask = 1 << MenuLayer;
            }
        }

        Transform Holder(int i)
        {
            var g = Guns[i];
            if (m_Holders.TryGetValue(g.key, out var h)) return h;
            var prefab = Resources.Load<GameObject>(g.model);
            if (!prefab) return null;
            h = new GameObject("Show " + g.key).transform; h.SetParent(m_Turn, false);
            var inner = new GameObject("Inner").transform; inner.SetParent(h, false);
            var inst = Instantiate(prefab, inner); inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
            // bekleme pozunun ilk karesi: yedek şarjör gibi animasyonla gizlenen parçalar yerine oturur
            foreach (var a in inst.GetComponentsInChildren<Animation>(true))
            {
                AnimationClip idle = null, any = null;
                foreach (AnimationState st in a) { any ??= st.clip; if (st.name.ToLowerInvariant().Contains("idle")) idle = st.clip; }
                (idle ?? any)?.SampleAnimation(a.gameObject, 0f);
                a.Stop(); a.enabled = false;
            }
            foreach (var a in inst.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            SetLayer(inst.transform, MenuLayer);

            // kollar gizlenir, sadece silah görünür; silahın köşeleri toplanır
            var pts = new List<Vector3>();
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var mname = r.sharedMaterial ? r.sharedMaterial.name.ToLowerInvariant() : "";
                bool body = false; foreach (var b in g.body) if (mname.Contains(b)) body = true;
                if (g.key == "ak" && r.name == "Object_99") body = false;   // yedek şarjör (şarjör değiştirme animasyonu için)
                r.enabled = body; r.shadowCastingMode = body ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                if (!body) continue;
                Mesh m = null; Transform tr = r.transform;
                if (r is SkinnedMeshRenderer smr) { m = new Mesh(); smr.BakeMesh(m, true); }
                else if (r.TryGetComponent<MeshFilter>(out var mf)) m = mf.sharedMesh;
                if (m == null) continue;
                var vs = m.vertices; int step = Mathf.Max(1, vs.Length / 1500);
                for (int k = 0; k < vs.Length; k += step) pts.Add(inner.InverseTransformPoint(tr.TransformPoint(vs[k])));
                if (r is SkinnedMeshRenderer) Destroy(m);
            }
            if (pts.Count > 10)
            {
                // ana eksen (en uzun yön) yatay x eksenine
                var mean = Vector3.zero; foreach (var p in pts) mean += p; mean /= pts.Count;
                var ax = new Vector3(1, 0.3f, 0.2f).normalized;
                for (int it = 0; it < 12; it++) { var n = Vector3.zero; foreach (var p in pts) { var d = p - mean; n += d * Vector3.Dot(d, ax); } ax = n.normalized; }
                var rot = Quaternion.FromToRotation(ax, Vector3.right);
                var min = Vector3.positiveInfinity; var max = Vector3.negativeInfinity;
                foreach (var p in pts) { var q = rot * (p - mean); min = Vector3.Min(min, q); max = Vector3.Max(max, q); }
                var size = max - min; var ctr = (min + max) * 0.5f;
                float s = g.len / Mathf.Max(0.0001f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
                inner.localRotation = rot; inner.localScale = Vector3.one * s;
                inner.localPosition = -(rot * mean + ctr) * s;
            }
            Economy.Apply(inst, g.key);
            h.gameObject.SetActive(false);
            m_Holders[g.key] = h; return h;
        }

        /// <summary>Mağazada: belli silahı belli kaplamayla göster (null = normal döngü).</summary>
        public void Force(string gun, string skin)
        {
            m_ForceGun = gun; m_ForceSkin = skin;
            if (gun == null) { foreach (var kv in m_Holders) Economy.Apply(kv.Value.GetChild(0).GetChild(0).gameObject, kv.Key); m_Next = m_T + 7f; return; }
            int i = Array.FindIndex(Guns, g => g.key == gun); var h = Holder(i); if (h == null) return;
            Economy.Apply(h.GetChild(0).GetChild(0).gameObject, gun, skin);
            if (m_Cur != h) { if (m_Cur) { m_Cur.gameObject.SetActive(false); SetLayer(m_Cur, MenuLayer); } m_Cur = h; m_Cur.gameObject.SetActive(true); m_Swap = 0; }
            m_Idx = i + 1; OnWeapon?.Invoke(Guns[i].name);
        }

        void ShowNext()
        {
            for (int tries = 0; tries < Guns.Length; tries++)
            {
                int i = m_Idx++ % Guns.Length; var h = Holder(i);
                if (h == null) continue;
                if (m_Cur) m_Cur.gameObject.SetActive(false);
                m_Cur = h; m_Cur.gameObject.SetActive(true); m_Swap = 0; OnWeapon?.Invoke(Guns[i].name);
                return;
            }
        }

        void LateUpdate()
        {
            bool on = Visible != null && Visible();
            if (on != m_On) { m_On = on; m_Cam.enabled = on; m_Root.gameObject.SetActive(on); if (on) m_Next = 0; }
            if (!on) return;
            float dt = Time.unscaledDeltaTime; m_T += dt;
            if (m_ForceGun == null && m_T >= m_Next) { ShowNext(); m_Next = m_T + 7f; }
            m_Swap = Mathf.Min(1, m_Swap + dt * 1.6f); float e = 1 - Mathf.Pow(1 - m_Swap, 3);
            if (m_Cur) { m_Cur.localScale = Vector3.one * (0.6f + 0.4f * e); m_Cur.localPosition = new Vector3(0, (1 - e) * -0.25f, 0); }
            if (Showcase != m_WasShow)
            {
                m_WasShow = Showcase; IconRig();
                m_Cam.cullingMask = Showcase ? 1 << IconLayer : 1 << MenuLayer;
                m_Cam.backgroundColor = Showcase ? ShowBg : new Color(0.02f, 0.027f, 0.04f);
                if (!Showcase && m_Cur) SetLayer(m_Cur, MenuLayer);
            }
            if (Showcase)
            {
                if (m_Cur && m_Cur.gameObject.layer != IconLayer) SetLayer(m_Cur, IconLayer);
                m_Turn.localRotation = Quaternion.Euler(Mathf.Sin(m_T * 0.4f) * 4f, Mathf.Sin(m_T * 0.55f) * 24f, 0);
                m_Turn.localPosition = new Vector3(0, 1.12f + Mathf.Sin(m_T * 1.3f) * 0.01f, 0);
                int gi = Array.FindIndex(Guns, g => g.key == m_ForceGun); float len = gi >= 0 ? Guns[gi].len : 1.5f;
                var sc = m_Cam.transform; float dist = Mathf.Max(1.35f, len * 1.8f);
                sc.localPosition = new Vector3(0, 1.16f, -dist);   // arka taraftan: namlu sağa bakar sc.LookAt(m_Root.TransformPoint(new Vector3(0, 1.12f, 0)));
                m_Cam.lensShift = new Vector2(0, -0.12f); m_Cam.fieldOfView = 38f;
                return;
            }
            m_Turn.Rotate(0, dt * 26f, 0, Space.Self);
            m_Turn.localPosition = new Vector3(0, 1.12f + Mathf.Sin(m_T * 1.3f) * 0.015f, 0);
            if (m_Drone)
            {
                m_Drone.localPosition = new Vector3(-1.5f + Mathf.Sin(m_T * 0.37f) * 0.3f, 1.75f + Mathf.Sin(m_T * 1.1f) * 0.12f, -1.9f);
                m_Drone.localRotation = Quaternion.Euler(0, Mathf.Sin(m_T * 0.3f) * 34f + 28f, Mathf.Sin(m_T * 1.7f) * 3f);
                m_Blink.intensity = Mathf.Sin(m_T * 6f) > 0.6f ? 2.5f : 0.2f;
            }
            // kamera: kaidenin etrafında yavaş yay, hafif el titremesi; yatayda silah solda, dikeyde üstte
            bool land = Screen.width >= Screen.height;
            float ang = -0.3f + Mathf.Sin(m_T * 0.08f) * 0.4f, R = land ? 2.6f : 2.9f;
            var ct = m_Cam.transform;
            ct.localPosition = new Vector3(Mathf.Sin(ang) * R, 1.85f + Mathf.Sin(m_T * 0.21f) * 0.07f, Mathf.Cos(ang) * R);
            ct.LookAt(m_Root.TransformPoint(new Vector3(0, 1.08f, 0)));
            ct.Rotate(0, 0, Mathf.Sin(m_T * 1.9f) * 0.12f, Space.Self);
            // dikeyde uzun telefonlarda menü alta yaslanır, sahne üstte kalsın diye daha çok yukarı kaydır
            // fiziksel kamera genişliğe oturur: dikeyde görünen yükseklik = sensör genişliği x en-boy; kaydırma sensör yüksekliği cinsinden
            float asp = Screen.height / (float)Mathf.Max(1, Screen.width);
            float up = Mathf.Lerp(0.097f, 0.25f, Mathf.InverseLerp(16f / 9f, 2.17f, asp)); // karenin ne kadarı yukarı
            float k = m_Cam.sensorSize.x / Mathf.Max(0.01f, m_Cam.sensorSize.y);
            m_Cam.lensShift = land ? new Vector2(0.15f, 0) : new Vector2(0, -up * k * asp);
            m_Cam.fieldOfView = 38f;
        }

        // ---------- paket görselleri: gerçek modelden küçük resim ----------
        void IconRig()
        {
            if (m_IconCam) return;
            var rig = new GameObject("Icon Rig").transform; rig.SetParent(transform, false); rig.position = Origin + new Vector3(40, 0, 0);
            m_IconPivot = new GameObject("Icon Pivot").transform; m_IconPivot.SetParent(rig, false);
            var cg = new GameObject("Icon Camera"); cg.transform.SetParent(rig, false);
            cg.transform.localPosition = new Vector3(0, 0, -5); cg.transform.localRotation = Quaternion.identity;   // namlu sağa
            m_IconCam = cg.AddComponent<Camera>(); m_IconCam.enabled = false; m_IconCam.orthographic = true;
            m_IconCam.clearFlags = CameraClearFlags.SolidColor; m_IconCam.backgroundColor = new Color(0, 0, 0, 0);
            m_IconCam.cullingMask = 1 << IconLayer; m_IconCam.nearClipPlane = 0.1f; m_IconCam.farClipPlane = 12f; m_IconCam.allowHDR = false;
            // stüdyo ışığı: önden üstten anahtar, yandan dolgu, arkadan kenar (vitrin sahnesini de aydınlatır)
            foreach (var (rot, c, i) in new[] { (new Vector3(40, 20, 0), new Color(1f, 0.95f, 0.86f), 0.95f), (new Vector3(5, -50, 0), new Color(0.55f, 0.68f, 1f), 0.35f), (new Vector3(20, 190, 0), new Color(1f, 0.82f, 0.55f), 0.8f) })
            {
                var l = new GameObject("Icon Light").AddComponent<Light>(); l.transform.SetParent(rig, false); l.transform.rotation = Quaternion.Euler(rot);
                l.type = LightType.Directional; l.color = c; l.intensity = i; l.cullingMask = 1 << IconLayer; l.shadows = LightShadows.None;
            }
        }

        /// <summary>Silahın kaplamalı küçük resmi (şeffaf zemin, yandan). Bir kez çizilir, saklanır.</summary>
        public Texture Icon(string key, string skin, int w = 512, int h = 240)
        {
            var id = key + "_" + skin;
            if (m_Icons.TryGetValue(id, out var rt) && rt && rt.IsCreated()) return rt;
            int i = Array.FindIndex(Guns, g => g.key == key); if (i < 0) return null;
            Transform hd; try { hd = Holder(i); } catch (Exception e) { Debug.LogException(e); return null; }
            if (hd == null) return null;
            IconRig();
            if (!rt) { rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "icon " + id }; rt.Create(); m_Icons[id] = rt; }
            var par = hd.parent; bool act = hd.gameObject.activeSelf; var lp = hd.localPosition; var lr = hd.localRotation; var ls = hd.localScale; int layer = hd.gameObject.layer;
            hd.SetParent(m_IconPivot, false); hd.localPosition = Vector3.zero; hd.localRotation = Quaternion.identity; hd.localScale = Vector3.one; hd.gameObject.SetActive(true);
            m_IconPivot.localRotation = Quaternion.Euler(-6, 8, 0);
            SetLayer(hd, IconLayer);
            var model = hd.GetChild(0).GetChild(0).gameObject; Economy.Apply(model, key, skin);
            m_IconCam.aspect = w / (float)h; m_IconCam.orthographicSize = Guns[i].len * 0.53f / m_IconCam.aspect;
            m_IconCam.targetTexture = rt; m_IconCam.Render(); m_IconCam.targetTexture = null;
            Economy.Apply(model, key, m_ForceGun == key ? m_ForceSkin : null);
            SetLayer(hd, layer); hd.SetParent(par, false); hd.localPosition = lp; hd.localRotation = lr; hd.localScale = ls; hd.gameObject.SetActive(act);
            return rt;
        }

        // ---------- yardımcılar ----------
        Transform Box(string n, Vector3 p, Vector3 s, Material m) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Setup(g, n, p, s, m); return g.transform; }
        void Setup(GameObject g, string n, Vector3 p, Vector3 s, Material m)
        {
            g.name = n; Destroy(g.GetComponent<Collider>()); g.layer = MenuLayer; g.transform.SetParent(m_Root, false);
            g.transform.localPosition = p; g.transform.localScale = s; var r = g.GetComponent<Renderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true;
        }
        void Ring(float y, float r, Material m)
        {
            var g = new GameObject("Ring"); g.layer = MenuLayer; g.transform.SetParent(m_Root, false); g.transform.localPosition = new Vector3(0, y, 0);
            g.AddComponent<MeshFilter>().sharedMesh = TorusMesh(r, 0.012f, 96, 8); g.AddComponent<MeshRenderer>().sharedMaterial = m;
        }
        void PointLight(Vector3 p, Color c, float i, float range)
        {
            var l = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(m_Root, false); l.transform.localPosition = p;
            l.type = LightType.Point; l.color = c; l.intensity = i; l.range = range; l.cullingMask = 1 << MenuLayer; l.renderMode = LightRenderMode.ForcePixel;
        }
        static void SetLayer(Transform t, int layer) { t.gameObject.layer = layer; foreach (Transform c in t) SetLayer(c, layer); }

        static Texture2D Concrete(Color baseC, int n, int cracks)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            var px = new Color32[n * n]; var rnd = new System.Random(n + cracks);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float v = (float)(rnd.NextDouble() - 0.5) * 0.1f + (Mathf.PerlinNoise(x * 0.03f, y * 0.03f) - 0.5f) * 0.12f + (Mathf.PerlinNoise(x * 0.12f + 7, y * 0.12f) - 0.5f) * 0.05f;
                px[y * n + x] = new Color(baseC.r + v, baseC.g + v, baseC.b + v, 1);
            }
            for (int c = 0; c < cracks; c++)
            {
                float x = rnd.Next(n), y = rnd.Next(n);
                for (int k = 0; k < 60; k++) { x += (float)(rnd.NextDouble() - 0.5) * 3; y += (float)(rnd.NextDouble() - 0.5) * 3; int ix = ((int)x % n + n) % n, iy = ((int)y % n + n) % n; var p = (Color)px[iy * n + ix]; px[iy * n + ix] = p * 0.65f; }
            }
            t.SetPixels32(px); t.Apply(true); return t;
        }
        static Texture2D PlateTex()
        {
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, true); var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x - N / 2f) / (N / 2f), dy = (y - N / 2f) / (N / 2f), r = Mathf.Sqrt(dx * dx + dy * dy);
                var c = Color.Lerp(new Color(0.23f, 0.24f, 0.27f), new Color(0.08f, 0.09f, 0.1f), r);
                if (x % 16 == 0 || y % 16 == 0) c += new Color(0.05f, 0.05f, 0.05f);
                if (Mathf.Abs(r - 0.78f) < 0.015f || Mathf.Abs(r - 0.58f) < 0.006f) c = Color.Lerp(c, new Color(1f, 0.24f, 0.18f), 0.6f);
                px[y * N + x] = c;
            }
            t.SetPixels32(px); t.Apply(true); return t;
        }
        static Texture2D DotTex()
        {
            const int N = 32; var t = new Texture2D(N, N, TextureFormat.RGBA32, false); var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float d = Vector2.Distance(new Vector2(x, y), new Vector2(N / 2f, N / 2f)) / (N / 2f); float a = Mathf.Clamp01(1 - d); a *= a; px[y * N + x] = new Color(a, a, a, a); }
            t.SetPixels32(px); t.Apply(); return t;
        }
        static Texture2D BeamTex()
        {
            const int W = 4, H = 64; var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[W * H];
            for (int y = 0; y < H; y++) { float v = y / (H - 1f), a = Mathf.SmoothStep(0, 1, v) * (1 - Mathf.SmoothStep(0.85f, 1f, v)) * 0.35f; for (int x = 0; x < W; x++) px[y * W + x] = new Color(a, a, a, a); }
            t.SetPixels32(px); t.Apply(); return t;
        }
        static Mesh ConeMesh(float rBottom, float rTop, float h, int seg)
        {
            var m = new Mesh(); var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * rBottom); uv.Add(new Vector2(i / (float)seg, 0)); v.Add(d * rTop + Vector3.up * h); uv.Add(new Vector2(i / (float)seg, 1));
            }
            for (int i = 0; i < seg; i++) { int a = i * 2; tri.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2, a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds(); return m;
        }
        static Mesh TorusMesh(float R, float r, int seg, int side)
        {
            var m = new Mesh(); var v = new List<Vector3>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2; var c = new Vector3(Mathf.Cos(a) * R, 0, Mathf.Sin(a) * R); var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int j = 0; j <= side; j++) { float b = j / (float)side * Mathf.PI * 2; v.Add(c + dir * Mathf.Cos(b) * r + Vector3.up * Mathf.Sin(b) * r); }
            }
            for (int i = 0; i < seg; i++) for (int j = 0; j < side; j++) { int a = i * (side + 1) + j, b = a + side + 1; tri.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 }); }
            m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
    }
}
