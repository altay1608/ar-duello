// Drone Savaşı: drone'lar odada gerçek bir yerde durur (AR izleme). Etrafında yürüyebilir, arkasına dolanabilirsin.
using System.Collections.Generic;
using UnityEngine;

namespace Duello
{
    public class Drone
    {
        public GameObject Go; public float Hp, MaxHp; public Vector3 Target; public float NextMove, NextShot, Charge;
        public Renderer Eye; public Transform[] Rotors; public float Bob;
    }

    public class Drones : MonoBehaviour
    {
        public readonly List<Drone> List = new();
        public int Wave { get; private set; }
        public System.Action<float, Vector3> OnPlayerHit;   // hasar, drone'un yeri
        public System.Action<Drone> OnKilled;
        ArRig m_Ar; GameObject m_Prefab; Material m_Eye, m_Rotor;
        Vector3 m_Fwd;

        public void Init(ArRig ar)
        {
            m_Ar = ar;
            m_Prefab = Resources.Load<GameObject>("Models3D/drone/drone");
            m_Eye = new Material(Shader.Find("Unlit/Color")) { color = new Color(1f, 0.15f, 0.1f) };
            m_Rotor = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended")) { mainTexture = RotorTex() };
        }

        public void Begin() { Clear(); Wave = 0; m_Fwd = m_Ar.Flat(m_Ar.Cam.transform.forward); NextWave(); }

        /// <summary>Mağaza görseli için drone'ları kameranın önüne dizer ve sabitler.</summary>
        public void Showcase()
        {
            var t = m_Ar.Cam.transform; var fwd = m_Ar.Flat(t.forward);
            var spots = new[] { new Vector3(-0.32f, 0.12f, 1.25f), new Vector3(0.55f, 0.32f, 2.0f), new Vector3(-1.05f, 0.5f, 2.8f), new Vector3(1.35f, 0.05f, 3.2f) };
            var rot = t.rotation;
            for (int i = 0; i < List.Count; i++)
            {
                var d = List[i]; if (!d.Go) continue;
                if (i >= spots.Length) { d.Go.SetActive(false); continue; }
                var p = t.position + rot * spots[i];
                d.Go.transform.position = p; d.Target = p; d.NextMove = d.NextShot = Time.time + 9999f;
                d.Go.transform.rotation = Quaternion.LookRotation(m_Ar.Flat(t.position - p)); d.Go.SetActive(true);
            }
        }

        public void Clear() { foreach (var d in List) if (d.Go) Destroy(d.Go); List.Clear(); }

        void NextWave()
        {
            Wave++;
            int n = Mathf.Min(2 + Wave, 7);
            for (int i = 0; i < n; i++) Spawn(80f + 20f * Wave, i * 0.6f);
        }

        void Spawn(float hp, float delay)
        {
            var cam = m_Ar.Cam.transform.position;
            var yaw = Random.Range(-75f, 75f);
            var dir = Quaternion.Euler(0, yaw, 0) * m_Fwd;
            var pos = cam + dir * Random.Range(3f, 6f); pos.y = m_Ar.FloorY + Random.Range(1.1f, 2.3f);
            var go = m_Prefab ? Instantiate(m_Prefab) : GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Drone";
            go.transform.position = pos + Vector3.up * 3f;                   // yukarıdan iner
            go.transform.localScale = Vector3.one * 0.13f;
            var col = go.AddComponent<SphereCollider>(); col.radius = 3.2f; col.isTrigger = true;
            var d = new Drone { Go = go, Hp = hp, MaxHp = hp, Target = pos, NextMove = Time.time + 2f + delay, NextShot = Time.time + 3.5f + delay + Random.value * 2f, Bob = Random.value * 10f };
            var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(eye.GetComponent<Collider>());
            eye.transform.SetParent(go.transform, false); eye.transform.localPosition = new Vector3(0, -0.3f, 2.1f); eye.transform.localScale = Vector3.one * 0.5f;
            d.Eye = eye.GetComponent<Renderer>(); d.Eye.sharedMaterial = new Material(m_Eye);
            var rotors = new[] { new Vector2(3.15f, 1.32f), new Vector2(-3.15f, 1.32f), new Vector2(3.15f, -1.3f), new Vector2(-3.15f, -1.3f) };
            d.Rotors = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(go.transform, false); q.transform.localPosition = new Vector3(rotors[i].x, 0.45f, rotors[i].y);
                q.transform.localRotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = Vector3.one * 2.6f;
                q.GetComponent<Renderer>().sharedMaterial = m_Rotor; d.Rotors[i] = q.transform;
            }
            List.Add(d);
        }

        /// <summary>Ekran noktasından giden mermi bir drone'a çarptı mı.</summary>
        public Drone Raycast(Ray ray, out Vector3 hitPoint)
        {
            Drone best = null; float bestD = float.MaxValue; hitPoint = default;
            foreach (var d in List)
            {
                var c = d.Go.GetComponent<SphereCollider>();
                if (c.Raycast(ray, out var h, 50f) && h.distance < bestD) { bestD = h.distance; best = d; hitPoint = h.point; }
            }
            return best;
        }

        public void Damage(Drone d, float dmg, Vector3 at)
        {
            d.Hp -= dmg; Fx.Sparks(at, 8);
            Sfx.PlayAt("enemy_hurt", at, 0.6f);
            if (d.Hp > 0) return;
            Fx.Blast(d.Go.transform.position, 0.45f);
            Sfx.PlayAt("enemy_destroy", d.Go.transform.position, 1f);
            Destroy(d.Go); List.Remove(d);
            OnKilled?.Invoke(d);
            if (List.Count == 0) Invoke(nameof(NextWave), 2.5f);
        }

        public void Explosion(Vector3 p, float R, float dmg)
        {
            foreach (var d in List.ToArray())
            {
                var dist = Vector3.Distance(d.Go.transform.position, p);
                if (dist < R) Damage(d, dmg * (1 - dist / R * 0.6f), d.Go.transform.position);
            }
        }

        /// <summary>En yakın tehdit (ekran dışındaysa yön oku için).</summary>
        public Drone Charging()
        {
            foreach (var d in List) if (d.Charge > 0) return d;
            return null;
        }

        void Update()
        {
            if (m_Ar == null) return;
            float t = Time.time, dt = Time.deltaTime;
            var cam = m_Ar.Cam.transform;
            foreach (var d in List.ToArray())
            {
                var tr = d.Go.transform;
                if (t > d.NextMove)
                {
                    d.NextMove = t + Random.Range(2.5f, 5f);
                    var yaw = Random.Range(-100f, 100f);
                    var dir = Quaternion.Euler(0, yaw, 0) * m_Ar.Flat(cam.forward);
                    var p = cam.position + dir * Random.Range(2.5f, 6f); p.y = m_Ar.FloorY + Random.Range(1f, 2.4f);
                    d.Target = p;
                }
                var bob = new Vector3(0, Mathf.Sin(t * 2.2f + d.Bob) * 0.06f, 0);
                var prev = tr.position;
                tr.position = Vector3.Lerp(tr.position, d.Target + bob, 1 - Mathf.Exp(-dt * 1.1f));
                var vel = (tr.position - prev) / Mathf.Max(dt, 1e-4f);
                var look = cam.position - tr.position; look.y = 0;
                if (look.sqrMagnitude > 0.01f)
                {
                    var face = Quaternion.LookRotation(look.normalized, Vector3.up);
                    var local = Quaternion.Inverse(face) * vel;
                    tr.rotation = Quaternion.Slerp(tr.rotation, face * Quaternion.Euler(Mathf.Clamp(local.z * 10f, -20, 20), 0, Mathf.Clamp(-local.x * 10f, -25, 25)), dt * 4f);
                }
                foreach (var r in d.Rotors) r.Rotate(0, 0, 1600f * dt, Space.Self);

                // ateş: göz 0.8 sn kırmızı parlar, sonra vurur
                if (d.Charge > 0)
                {
                    d.Charge -= dt;
                    d.Eye.sharedMaterial.color = Color.Lerp(new Color(1f, 0.15f, 0.1f), new Color(1f, 0.95f, 0.6f), Mathf.PingPong(t * 10f, 1f));
                    if (d.Charge <= 0)
                    {
                        d.Eye.sharedMaterial.color = new Color(1f, 0.15f, 0.1f);
                        Sfx.PlayAt("enemy_attack", tr.position, 0.8f);
                        Fx.Tracer(tr.position, cam.position + cam.right * Random.Range(-0.2f, 0.2f) - Vector3.up * 0.2f);
                        var dist = Vector3.Distance(tr.position, cam.position);
                        if (Random.value < Mathf.Lerp(0.75f, 0.35f, dist / 7f)) OnPlayerHit?.Invoke(Random.Range(8f, 15f), tr.position);
                    }
                }
                else if (t > d.NextShot)
                {
                    d.NextShot = t + Random.Range(2.8f, 5f) / Mathf.Min(2f, 1f + Wave * 0.1f);
                    d.Charge = 0.8f;
                }
            }
        }

        static Texture2D RotorTex()
        {
            const int N = 64; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x - N / 2f) / (N / 2f), dy = (y - N / 2f) / (N / 2f), r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = r < 1 && r > 0.12f ? 0.28f * (1 - r) + 0.08f : r <= 0.12f ? 0.8f : 0;
                tex.SetPixel(x, y, new Color(0.15f, 0.15f, 0.15f, a));
            }
            tex.Apply(); return tex;
        }
    }
}
