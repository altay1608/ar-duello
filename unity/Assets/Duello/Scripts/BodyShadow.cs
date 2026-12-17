// Oyuncunun gölgesi: görünmez bir vücut (kafa, gövde, kollar, silah, bacaklar) gerçek zemine gölge düşürür.
// Aşağı bakınca kendi gölgeni ve elindeki silahın gölgesini görürsün; yürürken bacaklar, nişan alırken kollar oynar.
// Dronelar ve bombalar da aynı ışıkla gerçek zemine gölge düşürür.
using UnityEngine;

namespace Duello
{
    public class BodyShadow : MonoBehaviour
    {
        ArRig m_Ar;
        Transform m_Root, m_Arms, m_LegL, m_LegR, m_Catcher;
        Light m_Sun;
        Vector3 m_PrevPos; float m_Speed, m_Phase, m_Yaw, m_Pitch;

        public void Init(ArRig ar)
        {
            m_Ar = ar;
            // gölgeler: telefon kalite ayarı ne olursa olsun açık
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.Medium;
            QualitySettings.shadowDistance = 7f;
            QualitySettings.shadowCascades = 0;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;

            var lg = new GameObject("Sun");
            lg.transform.SetParent(transform, false);
            m_Sun = lg.AddComponent<Light>();
            m_Sun.type = LightType.Directional;
            m_Sun.color = new Color(1f, 0.96f, 0.9f);
            m_Sun.intensity = 0.9f;
            m_Sun.shadows = LightShadows.Soft;
            m_Sun.shadowStrength = 1f;
            m_Sun.shadowBias = 0.03f; m_Sun.shadowNormalBias = 0.3f;
            m_Sun.cullingMask = ~(1 << MenuStage.MenuLayer);   // menü sahnesinin kendi ışıkları var
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.58f);

            // zemin gölge yüzeyi
            var sh = Resources.Load<Shader>("Shaders/ShadowCatcher");
            var catcher = GameObject.CreatePrimitive(PrimitiveType.Quad);
            catcher.name = "Shadow Catcher";
            Destroy(catcher.GetComponent<Collider>());
            catcher.transform.SetParent(transform, false);
            catcher.transform.localRotation = Quaternion.Euler(90, 0, 0);
            catcher.transform.localScale = new Vector3(14f, 14f, 1f);
            var cr = catcher.GetComponent<MeshRenderer>();
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cr.receiveShadows = true;
            if (sh != null) cr.sharedMaterial = new Material(sh) { name = "ShadowCatcher" };
            else cr.enabled = false;
            m_Catcher = catcher.transform;

            // görünmez vücut (sadece gölge)
            // ShadowCatcher'ın yedek gölge geçişi (VertexLit) gölge düşürmeye yeter; ön geçiş hiç çizilmez
            var mat = sh != null ? new Material(sh) { name = "BodyShadowCaster" } : new Material(Shader.Find("Unlit/Color"));
            m_Root = new GameObject("Body Shadow").transform; m_Root.SetParent(transform, false);
            Part(PrimitiveType.Sphere, m_Root, new Vector3(0, 1.62f, -0.04f), Vector3.one * 0.23f, mat);                       // kafa
            Part(PrimitiveType.Capsule, m_Root, new Vector3(0, 1.3f, -0.03f), new Vector3(0.42f, 0.3f, 0.24f), mat);           // gövde
            Part(PrimitiveType.Capsule, m_Root, new Vector3(0, 1.0f, -0.03f), new Vector3(0.34f, 0.16f, 0.22f), mat);          // bel
            m_LegL = Leg(-0.1f, mat); m_LegR = Leg(0.1f, mat);
            m_Arms = new GameObject("Arms").transform; m_Arms.SetParent(m_Root, false); m_Arms.localPosition = new Vector3(0, 1.38f, 0);
            Limb(m_Arms, new Vector3(0.2f, 0, -0.02f), new Vector3(0.05f, -0.12f, 0.4f), 0.075f, mat);    // sağ kol
            Limb(m_Arms, new Vector3(-0.2f, 0, -0.02f), new Vector3(0.0f, -0.08f, 0.5f), 0.075f, mat);    // sol kol
            Part(PrimitiveType.Cube, m_Arms, new Vector3(0.03f, -0.07f, 0.62f), new Vector3(0.05f, 0.11f, 0.62f), mat);       // silah
            Part(PrimitiveType.Cube, m_Arms, new Vector3(0.03f, -0.16f, 0.5f), new Vector3(0.04f, 0.14f, 0.07f), mat);        // şarjör

            Reanchor();
            SetOn(Settings.Shadows);
        }

        public void SetOn(bool on)
        {
            if (m_Sun) { m_Sun.shadows = on ? LightShadows.Soft : LightShadows.None; m_Sun.enabled = on; }
            if (m_Catcher) m_Catcher.gameObject.SetActive(on);
            if (m_Root) m_Root.gameObject.SetActive(on);
            QualitySettings.shadows = on ? ShadowQuality.All : ShadowQuality.Disable;
        }

        /// <summary>Işığı oyuncunun arkasına alır: gölge önüne düşer, aşağı bakınca görünür. Maç başında çağrılır.</summary>
        public void Reanchor()
        {
            if (m_Ar?.Cam == null) return;
            var f = m_Ar.Cam.transform.forward; f.y = 0;
            float yaw = f.sqrMagnitude > 1e-4f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : 0f;
            m_Sun.transform.rotation = Quaternion.Euler(52f, yaw + 18f, 0f);
            m_PrevPos = m_Ar.Cam.transform.position; m_Yaw = yaw;
        }

        static Transform Part(PrimitiveType t, Transform p, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(t);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(p, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly; r.receiveShadows = false;
            return g.transform;
        }

        static void Limb(Transform p, Vector3 a, Vector3 b, float r, Material m)
        {
            var t = Part(PrimitiveType.Capsule, p, (a + b) * 0.5f, Vector3.one, m);
            var d = b - a; t.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
            t.localScale = new Vector3(r * 2f, d.magnitude * 0.5f + r, r * 2f);
        }

        Transform Leg(float x, Material m)
        {
            var hip = new GameObject("Leg").transform; hip.SetParent(m_Root, false); hip.localPosition = new Vector3(x, 0.92f, 0);
            Part(PrimitiveType.Capsule, hip, new Vector3(0, -0.46f, 0), new Vector3(0.15f, 0.46f, 0.15f), m);
            return hip;
        }

        void LateUpdate()
        {
            if (m_Ar?.Cam == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            var cam = m_Ar.Cam.transform;
            float floor = m_Ar.FloorY;
            float eye = Mathf.Clamp(cam.position.y - floor, 1.0f, 2.0f);

            // gövde yönü kameranın yönünü yumuşakça izler, eğim kollara gider
            var f = cam.forward; var flat = new Vector3(f.x, 0, f.z);
            if (flat.sqrMagnitude > 1e-4f) m_Yaw = Mathf.LerpAngle(m_Yaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, Mathf.Min(1, dt * 8f));
            m_Pitch = Mathf.Lerp(m_Pitch, Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(f.y, -1, 1)) * Mathf.Rad2Deg, -45f, 60f), Mathf.Min(1, dt * 10f));

            // kafa kameranın biraz arkasında; ölçek göz yüksekliğine göre
            var back = Quaternion.Euler(0, m_Yaw, 0) * new Vector3(0, 0, -0.08f);
            m_Root.position = new Vector3(cam.position.x, floor, cam.position.z) + back;
            m_Root.rotation = Quaternion.Euler(0, m_Yaw, 0);
            m_Root.localScale = Vector3.one * (eye / 1.6f);
            m_Arms.localRotation = Quaternion.Euler(m_Pitch * 0.85f, 0, 0);

            // yürüme
            var mv = cam.position - m_PrevPos; m_PrevPos = cam.position; mv.y = 0;
            m_Speed = Mathf.Lerp(m_Speed, Mathf.Min(2f, mv.magnitude / Mathf.Max(dt, 0.001f)), Mathf.Min(1, dt * 5f));
            m_Phase += dt * (2f + m_Speed * 5f);
            float swing = Mathf.Sin(m_Phase) * 28f * Mathf.Clamp01(m_Speed / 1.1f);
            m_LegL.localRotation = Quaternion.Euler(swing, 0, 0); m_LegR.localRotation = Quaternion.Euler(-swing, 0, 0);

            // gölge yüzeyi zemin hizasında oyuncuyla gelir
            m_Catcher.position = new Vector3(cam.position.x, floor + 0.004f, cam.position.z);
        }
    }
}
