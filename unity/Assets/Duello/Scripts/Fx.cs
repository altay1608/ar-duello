// Patlama, kıvılcım, mermi izi. Parçacık sistemleri kodla kurulur (Kenney Particle Pack dokuları).
using UnityEngine;

namespace Duello
{
    public class Fx : MonoBehaviour
    {
        public static Fx I;
        ParticleSystem m_Fire, m_Smoke, m_Flare, m_Sparks;
        LineRenderer[] m_Tracers; float[] m_TracerT; int m_TracerI;
        Material m_Add, m_Alpha;

        void Awake()
        {
            I = this;
            m_Add = new Material(Shader.Find("Legacy Shaders/Particles/Additive"));
            m_Alpha = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended"));
            m_Fire = Make("fire", Resources.Load<Texture2D>("Fx/fx_fire"), m_Add, 0.55f, new Color(1f, 0.75f, 0.4f));
            m_Smoke = Make("smoke", Resources.Load<Texture2D>("Fx/fx_smoke"), m_Alpha, 2.2f, new Color(0.25f, 0.24f, 0.23f, 0.75f));
            m_Flare = Make("flare", Resources.Load<Texture2D>("Fx/fx_flare"), m_Add, 0.22f, new Color(1f, 0.95f, 0.8f));
            m_Sparks = Make("sparks", Resources.Load<Texture2D>("Fx/fx_flare"), m_Add, 0.35f, new Color(1f, 0.8f, 0.4f));
            var sm = m_Smoke.main; sm.gravityModifier = -0.04f;
            var sp = m_Sparks.main; sp.gravityModifier = 0.9f;
            m_Tracers = new LineRenderer[6]; m_TracerT = new float[6];
            for (int i = 0; i < m_Tracers.Length; i++)
            {
                var go = new GameObject("tracer"); go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = m_Add; lr.positionCount = 2; lr.startWidth = 0.008f; lr.endWidth = 0.002f;
                lr.startColor = new Color(1f, 0.88f, 0.6f, 0.9f); lr.endColor = new Color(1f, 0.88f, 0.6f, 0f);
                lr.enabled = false; m_Tracers[i] = lr;
            }
        }

        ParticleSystem Make(string n, Texture2D tex, Material baseMat, float life, Color col)
        {
            var go = new GameObject("fx_" + n); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.playOnAwake = false; m.loop = false; m.startLifetime = life; m.startColor = col; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 400;
            m.startSpeed = 0; m.startSize = 0.3f;
            var e = ps.emission; e.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col2 = ps.colorOverLifetime; col2.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0, 1) });
            col2.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.6f));
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = new Material(baseMat) { mainTexture = tex };
            r.renderMode = ParticleSystemRenderMode.Billboard;
            m.loop = true; ps.Play();            // yayım kapalı; Emit ile elle parçacık eklenir
            return ps;
        }

        static void Emit(ParticleSystem ps, Vector3 pos, int n, float speed, float size, float spread = 1f, float up = 0f, float life = -1f)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                ep.position = pos + Random.insideUnitSphere * 0.08f * spread;
                var v = Random.insideUnitSphere * speed; v.y += up;
                ep.velocity = v; ep.startSize = size * Random.Range(0.7f, 1.3f);
                ep.rotation = Random.Range(0, 360f);
                if (life > 0) ep.startLifetime = life * Random.Range(0.7f, 1.2f);
                ps.Emit(ep, 1);
            }
        }

        /// <summary>Gerçek zeminde patlama: alev, ışık parlaması, yükselen duman.</summary>
        public static void Blast(Vector3 p, float R)
        {
            if (I == null) return;
            Emit(I.m_Flare, p, 3, 0.2f, R * 1.4f);
            Emit(I.m_Fire, p + Vector3.up * 0.15f, 26, R * 2.6f, R * 0.55f, 2f, R * 1.2f);
            Emit(I.m_Smoke, p + Vector3.up * 0.25f, 18, R * 0.9f, R * 0.8f, 3f, R * 0.8f);
            Emit(I.m_Sparks, p, 30, R * 5f, 0.05f, 1f, R * 2f, 0.6f);
        }

        public static void Flash(Vector3 p) { if (I) { Emit(I.m_Flare, p, 4, 0.1f, 2.6f, 1f, 0, 0.35f); Emit(I.m_Smoke, p, 10, 0.5f, 0.6f, 2f, 0.4f); } }
        public static void Sparks(Vector3 p, int n = 12) { if (I) Emit(I.m_Sparks, p, n, 2.2f, 0.035f, 0.5f, 0.6f, 0.35f); }

        public static void Tracer(Vector3 a, Vector3 b)
        {
            if (I == null) return;
            var i = I.m_TracerI++ % I.m_Tracers.Length; var lr = I.m_Tracers[i];
            lr.SetPosition(0, a); lr.SetPosition(1, b); lr.enabled = true; I.m_TracerT[i] = 0.07f;
        }

        void Update()
        {
            for (int i = 0; i < m_Tracers.Length; i++)
            {
                if (m_TracerT[i] <= 0) continue;
                m_TracerT[i] -= Time.deltaTime;
                if (m_TracerT[i] <= 0) m_Tracers[i].enabled = false;
            }
        }
    }
}
