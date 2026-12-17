// Bomba ve flaş: fizikli atılır, gerçek zemine (AR düzlemleri) ve duvarlara çarpıp seker, fitil bitince patlar.
using UnityEngine;

namespace Duello
{
    public class Grenades : MonoBehaviour
    {
        public System.Action<Vector3, float, bool> OnExplode;   // konum, yarıçap (m), flaş mı
        ArRig m_Ar; GameObject m_Nade, m_Flash; PhysicsMaterial m_Bounce;

        public void Init(ArRig ar)
        {
            m_Ar = ar;
            m_Nade = Resources.Load<GameObject>("Models3D/m67/m67");
            m_Flash = Resources.Load<GameObject>("Models3D/m84/m84");
            m_Bounce = new PhysicsMaterial("nade") { bounciness = 0.42f, dynamicFriction = 0.45f, staticFriction = 0.5f, bounceCombine = PhysicsMaterialCombine.Maximum };
        }

        public void Throw(bool flash)
        {
            var cam = m_Ar.Cam.transform;
            var go = new GameObject(flash ? "Flashbang" : "Grenade");
            var model = flash ? m_Flash : m_Nade;
            if (model)
            {
                var m = Instantiate(model, go.transform);
                var b = Bounds(m); var s = (flash ? 0.12f : 0.085f) / Mathf.Max(0.001f, b.size.magnitude);
                m.transform.localScale = Vector3.one * s;
                m.transform.localPosition = -b.center * s;
            }
            else { var p = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(p.GetComponent<Collider>()); p.transform.SetParent(go.transform, false); p.transform.localScale = Vector3.one * 0.07f; }
            go.transform.position = cam.position + cam.right * 0.16f - cam.up * 0.1f + cam.forward * 0.35f;
            go.transform.rotation = Random.rotation;
            var col = go.AddComponent<SphereCollider>(); col.radius = 0.04f; col.sharedMaterial = m_Bounce;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.4f; rb.linearDamping = 0.05f; rb.angularDamping = 0.6f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.linearVelocity = cam.forward * 5f + Vector3.up * 2.5f;
            rb.angularVelocity = Random.insideUnitSphere * 12f;
            var n = go.AddComponent<Nade>(); n.Owner = this; n.Flash = flash; n.Fuse = 2f;
            Sfx.Play("weapon_change", 0.5f, 1.4f);
        }

        static Bounds Bounds(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.one * 0.1f);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); b.center -= g.transform.position; return b;
        }

        internal void Explode(Nade n)
        {
            var p = n.transform.position;
            if (n.Flash) { Fx.Flash(p); Sfx.PlayAt("flashbang", p, 1f); }
            else { Fx.Blast(p, 1.1f); Sfx.PlayAt("explosion", p, 1f); }
            OnExplode?.Invoke(p, n.Flash ? 6f : 2.4f, n.Flash);
            Destroy(n.gameObject);
        }
    }

    public class Nade : MonoBehaviour
    {
        public Grenades Owner; public bool Flash; public float Fuse;
        float m_LastBounce;
        void Update() { Fuse -= Time.deltaTime; if (Fuse <= 0) Owner.Explode(this); }
        void OnCollisionEnter(Collision c)
        {
            if (Time.time - m_LastBounce < 0.08f) return; m_LastBounce = Time.time;
            var v = c.relativeVelocity.magnitude; if (v > 0.6f) Sfx.PlayAt("nade_bounce", transform.position, Mathf.Clamp01(v / 6f));
        }
    }
}
