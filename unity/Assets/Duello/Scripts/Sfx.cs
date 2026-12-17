// Sesler: Resources/Sfx içindeki gerçek kayıtlar. Aynı anda çok ses çalabilmek için küçük bir kaynak havuzu.
using System.Collections.Generic;
using UnityEngine;

namespace Duello
{
    public class Sfx : MonoBehaviour
    {
        public static Sfx I;
        readonly Dictionary<string, AudioClip> m_Clips = new();
        readonly List<AudioSource> m_Pool = new();
        int m_Next;
        public float Volume = 1f;

        void Awake()
        {
            I = this;
            foreach (var c in Resources.LoadAll<AudioClip>("Sfx")) m_Clips[c.name] = c;
            for (int i = 0; i < 14; i++) { var s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0; m_Pool.Add(s); }
        }

        public static void Play(string name, float gain = 1f, float pitch = 1f) => I?.PlayInternal(name, gain, pitch, null);
        public static void PlayAt(string name, Vector3 pos, float gain = 1f, float pitch = 1f) => I?.PlayInternal(name, gain, pitch, pos);

        void PlayInternal(string name, float gain, float pitch, Vector3? pos)
        {
            if (!m_Clips.TryGetValue(name, out var clip)) return;
            if (pos.HasValue)
            {
                var go = new GameObject("sfx3d_" + name); go.transform.position = pos.Value;
                var s3 = go.AddComponent<AudioSource>(); s3.clip = clip; s3.volume = gain * Volume; s3.pitch = pitch;
                s3.spatialBlend = 0.85f; s3.minDistance = 1.5f; s3.maxDistance = 30f; s3.rolloffMode = AudioRolloffMode.Linear;
                s3.Play(); Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
                return;
            }
            var s = m_Pool[m_Next++ % m_Pool.Count];
            s.pitch = pitch; s.PlayOneShot(clip, gain * Volume);
        }

        public static void Shot(WeaponDef w)
        {
            float g = w.Key == "sniper" ? 1f : w.Key == "shotgun" ? 0.95f : w.Key == "pistol" ? 0.75f : 0.8f;
            Play(w.Shot, g, Random.Range(0.96f, 1.04f));
        }

        public static void Vibrate(bool strong)
        {
#if UNITY_IOS || UNITY_ANDROID
            if (strong && Game.Settings.Vibrate) Handheld.Vibrate();
#endif
        }
    }
}
