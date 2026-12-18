// Ödüllü reklam: oyuncu isterse izler, karşılığında altın alır (zorunlu reklam yok).
// Reklam ağı (AdMob) eklenene kadar Available = false; düğmeler gizli kalır.
using System;
using UnityEngine;

namespace Duello
{
    public static class Ads
    {
        public const int ShopReward = 150, ShopDailyMax = 5;
        public static bool Available { get; private set; }
        public static bool RewardedReady => Available && s_Ready;
        static bool s_Ready;

        public static void Init() { }

        public static int ShopRewardsLeft
        {
            get
            {
                var today = DateTime.Now.ToString("yyyy-MM-dd");
                if (PlayerPrefs.GetString("ad_day", "") != today) return ShopDailyMax;
                return Mathf.Max(0, ShopDailyMax - PlayerPrefs.GetInt("ad_count", 0));
            }
        }
        public static void MarkShopReward()
        {
            var today = DateTime.Now.ToString("yyyy-MM-dd");
            if (PlayerPrefs.GetString("ad_day", "") != today) { PlayerPrefs.SetString("ad_day", today); PlayerPrefs.SetInt("ad_count", 0); }
            PlayerPrefs.SetInt("ad_count", PlayerPrefs.GetInt("ad_count", 0) + 1); PlayerPrefs.Save();
        }

        public static void ShowRewarded(Action<bool> done) { done?.Invoke(false); }
    }
}
