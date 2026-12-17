// Silah değerleri sunucudaki weapons.json ile aynı olmalı (hasar sunucuda hesaplanır).
using System.Collections.Generic;
using UnityEngine;

namespace Duello
{
    public class WeaponDef
    {
        public string Key, Name, Model, Shot, Clip;
        public bool Auto, Scope;
        public int Rpm, Mag, Mags, Pellets;
        public int Head, Torso, Limb;
        public float Hip, Ads, Reload, Kick;
        // eldeki modelin yeri (kamera uzayı, metre) ve nişan alınca kayması
        public Vector3 Pos, AdsOff, Flash; public float AdsFov; public float Scale = 1f, FlashSize = 0.06f;
        public string IdleClip, FireClip, ReloadClip, DrawClip; public float IdleRate = 1f; public bool FitFire;

        public int Dmg(Zone z) => z == Zone.Head ? Head : z == Zone.Torso ? Torso : z == Zone.Limb ? Limb : 0;
        public float Interval => 60f / Rpm;
    }

    public static class Weapons
    {
        // three.js (kamera -z'ye bakar) değerleri Unity'ye: x aynı, z işaret değiştirir; glTFast modeli zaten +z'ye çevirir
        static Vector3 P(float x, float y, float z) => new(x, y, -z);
        static Vector3 F(float x, float y, float z) => new(-x, y, z);

        public static readonly WeaponDef[] All =
        {
            new() { Key = "ak", Name = "AK-74M", Model = "Models3D/ak74/ak74", Shot = "shot_ak", Auto = true, Rpm = 600, Mag = 30, Mags = 3, Pellets = 1,
                Head = 150, Torso = 48, Limb = 20, Hip = 0.03f, Ads = 0.006f, Reload = 2.4f, Kick = 1f,
                Pos = P(0.04f, -0.225f, -0.02f), AdsOff = P(-0.085f, 0.036f, -0.14f), AdsFov = 9, Scale = 0.5f, Flash = F(-0.09f, 0.27f, 1.2f), FlashSize = 0.2f,
                IdleClip = "AK_Idle", FireClip = "AK_Shot", ReloadClip = "AK_Reload", DrawClip = "AK_Draw" },
            new() { Key = "pistol", Name = "TABANCA", Model = "Models3D/pistol/pistol", Shot = "shot_pistol", Rpm = 320, Mag = 12, Mags = 4, Pellets = 1,
                Head = 110, Torso = 30, Limb = 14, Hip = 0.018f, Ads = 0.005f, Reload = 1.5f, Kick = 0.7f,
                Pos = P(0.03f, -0.17f, -0.04f), AdsOff = P(-0.095f, 0.024f, -0.02f), AdsFov = 5, Flash = F(-0.065f, 0.105f, 0.47f), FlashSize = 0.08f,
                IdleClip = "FN_Walk", IdleRate = 0.2f, FireClip = "FN_Shot", ReloadClip = "FN_Reload", FitFire = true },
            new() { Key = "shotgun", Name = "POMPALI", Model = "Models3D/shotgun/shotgun", Shot = "shot_shotgun", Rpm = 70, Mag = 6, Mags = 4, Pellets = 8,
                Head = 40, Torso = 30, Limb = 14, Hip = 0.075f, Ads = 0.055f, Reload = 2.8f, Kick = 2.2f,
                Pos = P(0.05f, -0.23f, -0.04f), AdsOff = P(-0.11f, 0.02f, 0f), AdsFov = 7, Flash = F(-0.055f, 0.165f, 0.98f), FlashSize = 0.12f,
                IdleClip = "SG_FPS_Idle", FireClip = "SG_FPS_Shot", ReloadClip = "SG_FPS_Reload", FitFire = true },
            new() { Key = "sniper", Name = "KESKİN NİŞANCI", Model = "Models3D/sniper/sniper", Shot = "shot_sniper", Rpm = 40, Mag = 5, Mags = 3, Pellets = 1, Scope = true,
                Head = 500, Torso = 280, Limb = 110, Hip = 0.085f, Ads = 0.0008f, Reload = 3f, Kick = 2.6f,
                Pos = P(0.07f, -0.27f, -0.1f), AdsOff = P(-0.14f, 0.06f, 0.05f), AdsFov = 9, Flash = F(-0.07f, 0.16f, 1f), FlashSize = 0.1f,
                IdleClip = "SRifle_Idle", FireClip = "SRifle_Shot_nosight", ReloadClip = "SRifle_Reload", FitFire = true },
        };

        public static readonly Vector3 PortraitOff = P(0.03f, -0.075f, -0.2f);   // dikey tutuşta silah hedefi kapatmasın
        public const int GrenadeDmg = 250;
        static Dictionary<string, WeaponDef> s_Map;
        public static WeaponDef Get(string k)
        {
            if (s_Map == null) { s_Map = new(); foreach (var w in All) s_Map[w.Key] = w; }
            return s_Map.TryGetValue(k, out var d) ? d : All[0];
        }
    }
}
