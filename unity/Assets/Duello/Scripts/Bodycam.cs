// Vücut kamerası görünümü (Unrecord tarzı): AR kamerası ve silah kamerası bir dokuya çizilir,
// son kamera bu dokuyu balıkgözü lens, sarsıntı, hareket bulanıklığı ve renk tonuyla ekrana basar.
// Ateş edince ekran sarsılır (Kick). Nişan noktası Warp ile kaynak görüntüye çevrilir, böylece vuruş tespiti şaşmaz.
using UnityEngine;

namespace Duello
{
    public class Bodycam : MonoBehaviour
    {
        public static Bodycam I { get; private set; }
        public static bool On => I != null && I.m_On;

        // görünüm ayarları
        const float Distort = 0.16f, CA = 0.006f, Vig = 0.55f, Grain = 0.05f, Sat = 0.8f, Contrast = 1.08f;
        static readonly Vector3 Tint = new(1.04f, 1.0f, 0.93f);

        ArRig m_Ar; Camera m_Present; RenderTexture m_Rt; Material m_Mat;
        bool m_On;
        Quaternion m_PrevRot; Vector2 m_Blur;
        // sarsıntı yayı: x,y kayma (uv), z dönme (radyan)
        Vector3 m_S, m_SV;
        float m_Noise;

        // C# tarafında da aynı dönüşüm için son değerler
        float m_Aspect = 1, m_Rot; Vector2 m_Shift;

        public void Init(ArRig ar)
        {
            I = this; m_Ar = ar;
            var sh = Resources.Load<Shader>("Shaders/Bodycam");
            if (sh == null || !sh.isSupported) { Debug.LogWarning("[Duello] bodycam shader yok"); return; }
            m_Mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            var go = new GameObject("Present Camera");
            go.transform.SetParent(transform, false);
            m_Present = go.AddComponent<Camera>();
            m_Present.clearFlags = CameraClearFlags.Nothing;
            m_Present.cullingMask = 0;
            m_Present.depth = 10;
            m_Present.useOcclusionCulling = false;
            m_Present.allowHDR = false; m_Present.allowMSAA = false;
            go.AddComponent<BodycamPresent>().Owner = this;
            m_PrevRot = ar.Cam.transform.rotation;
            SetOn(Settings.Bodycam);
        }

        public void SetOn(bool on)
        {
            m_On = on && m_Mat != null;
            if (m_Present) m_Present.enabled = m_On;
            if (!m_On)
            {
                if (m_Ar.Cam) m_Ar.Cam.targetTexture = null;
                if (m_Ar.ViewCam) m_Ar.ViewCam.targetTexture = null;
                if (m_Rt) { m_Rt.Release(); Destroy(m_Rt); m_Rt = null; }
            }
            else EnsureRt();
        }

        void EnsureRt()
        {
            int w = Screen.width, h = Screen.height;
            if (m_Rt != null && m_Rt.width == w && m_Rt.height == h) return;
            m_Ar.Cam.targetTexture = null; m_Ar.ViewCam.targetTexture = null;
            if (m_Rt) { m_Rt.Release(); Destroy(m_Rt); }
            m_Rt = new RenderTexture(w, h, 24, RenderTextureFormat.Default) { name = "Bodycam", antiAliasing = 1 };
            m_Rt.Create();
            m_Ar.Cam.targetTexture = m_Rt; m_Ar.ViewCam.targetTexture = m_Rt;
        }

        /// <summary>Ateş edince ekran sarsıntısı. k: silahın tepme gücü (AK 1, pompalı 2.2, keskin 2.6).</summary>
        public static void Kick(float k)
        {
            if (I == null) return;
            I.m_SV += new Vector3(Random.Range(-0.06f, 0.06f), Random.Range(0.12f, 0.2f), Random.Range(-0.25f, 0.25f)) * k;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            // yay: sarsıntı hızla söner
            m_SV += (-m_S * 260f - m_SV * 20f) * dt; m_S += m_SV * dt;
            if (!m_On || m_Ar.Cam == null) return;
            EnsureRt();

            // telefon dönerken hareket bulanıklığı (pozlama ~1/45 sn)
            var cam = m_Ar.Cam.transform;
            var dq = Quaternion.Inverse(m_PrevRot) * cam.rotation; m_PrevRot = cam.rotation;
            dq.ToAngleAxis(out var ang, out var axis); if (ang > 180) ang -= 360;
            if (float.IsNaN(axis.x) || float.IsInfinity(axis.x)) { axis = Vector3.zero; ang = 0; }
            var av = axis * (ang * Mathf.Deg2Rad / Mathf.Max(dt, 0.001f));
            float vfov = m_Ar.Cam.fieldOfView * Mathf.Deg2Rad, hfov = 2f * Mathf.Atan(Mathf.Tan(vfov / 2f) * m_Ar.Cam.aspect);
            var target = new Vector2(-av.y / hfov, av.x / vfov) * (1f / 45f);
            target = Vector2.ClampMagnitude(target, 0.035f);
            m_Blur = Vector2.Lerp(m_Blur, target, Mathf.Min(1, dt * 12f));

            // elde tutulan kameranın hafif titremesi
            m_Noise += dt;
            var jitter = new Vector2(Mathf.PerlinNoise(m_Noise * 1.7f, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, m_Noise * 1.9f) - 0.5f) * 0.003f;

            m_Aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            m_Shift = new Vector2(m_S.x, m_S.y) + jitter;
            m_Rot = m_S.z * 0.12f;
            m_Mat.SetFloat("_Distort", Distort);
            m_Mat.SetFloat("_CA", CA + m_Blur.magnitude * 0.08f);
            m_Mat.SetFloat("_Vig", Vig);
            m_Mat.SetFloat("_Grain", Grain);
            m_Mat.SetFloat("_Sat", Sat);
            m_Mat.SetFloat("_Contrast", Contrast);
            m_Mat.SetVector("_Tint", Tint);
            m_Mat.SetFloat("_Aspect", m_Aspect);
            m_Mat.SetFloat("_Rot", m_Rot);
            m_Mat.SetVector("_Shift", m_Shift);
            m_Mat.SetVector("_Blur", m_Blur + new Vector2(m_SV.x, m_SV.y) * 0.02f);
            m_Mat.SetFloat("_T", Mathf.Repeat(Time.unscaledTime * 37f, 100f));
        }

        internal void Present(RenderTexture dst)
        {
            if (!m_On || m_Rt == null) return;
            Graphics.Blit(m_Rt, dst, m_Mat);
        }

        /// <summary>Ekranda görünen nokta (piksel) kaynak görüntüde (AR kamerası) hangi noktaya denk geliyor.</summary>
        public static Vector2 ToSource(Vector2 px)
        {
            if (!On) return px;
            var b = I;
            var uv = new Vector2(px.x / Screen.width, px.y / Screen.height);
            var a = new Vector2((uv.x - 0.5f) * b.m_Aspect, uv.y - 0.5f);
            float s = Mathf.Sin(b.m_Rot), c = Mathf.Cos(b.m_Rot);
            a = new Vector2(c * a.x - s * a.y, s * a.x + c * a.y);
            float r2 = a.sqrMagnitude, rc2 = 0.25f * (b.m_Aspect * b.m_Aspect + 1f);
            a *= (1f + Distort * r2) / (1f + Distort * rc2);
            var o = new Vector2(0.5f + a.x / b.m_Aspect, 0.5f + a.y) + b.m_Shift;
            return new Vector2(o.x * Screen.width, o.y * Screen.height);
        }

        void OnDestroy()
        {
            if (m_Rt) m_Rt.Release();
            if (I == this) I = null;
        }
    }

    /// <summary>Son kamera: kendi bir şey çizmez, vücut kamerası dokusunu efektle ekrana basar.</summary>
    public class BodycamPresent : MonoBehaviour
    {
        public Bodycam Owner;
        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (Owner != null && Bodycam.On) Owner.Present(dst);
            else Graphics.Blit(src, dst);
        }
    }
}
