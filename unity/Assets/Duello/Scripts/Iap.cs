// Uygulama içi satın alma (Unity IAP 5): altın paketleri (tüketilebilir) ve VIP (tek seferlik).
// Ürün kimlikleri App Store Connect ve Google Play Console'da aynı adla tanımlanır.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.Purchasing;

namespace Duello
{
    public static class Iap
    {
        /// <summary>Altın paketleri (tüketilebilir).</summary>
        public static readonly (string id, int gold)[] Packs =
        {
            ("duello.gold.100", 100), ("duello.gold.550", 550), ("duello.gold.1200", 1200), ("duello.gold.7000", 7000), ("duello.gold.15000", 15000),
        };
        /// <summary>Silah paketleri (tek seferlik).</summary>
        public const string Founder = "duello.kit.founder", Deluxe = "duello.kit.deluxe";

        static PurchasingController s_C;
        static string s_Store;
        static bool s_Starting;
        static float s_LastFetch = -100f, s_LastConnect = -100f;
        public static bool Ready { get; private set; }
        public static string Message { get; private set; } = "";
        /// <summary>Durum değişti (ürünler geldi, satın alma bitti, hata) — arayüz yenilenir.</summary>
        public static event Action Changed;

        public static async void Init()
        {
            if (s_Starting) return; s_Starting = true;
            // UGS mağazayı bekletmesin: en çok 6 sn beklenir, sonra mağaza yine de bağlanır.
            try
            {
                var t = Account.InitServices();
                await Task.WhenAny(t, Task.Delay(6000));
                if (t.IsFaulted) Debug.LogWarning("[Duello] UGS: " + t.Exception?.GetBaseException().Message);
            }
            catch (Exception e) { Debug.LogWarning("[Duello] UGS: " + e.Message); }
            try
            {
                s_Store = UnityIAPServices.GetDefaultStore();
                s_C = new PurchasingController(s_Store);
                s_C.OnStoreConnected += s => { Debug.Log("[Duello] IAP bağlandı: " + s); Fetch(); };
                s_C.OnStoreDisconnected += (s, d) => { if (!Ready) Message = "Mağazaya bağlanılıyor…"; Debug.LogWarning("[Duello] IAP bağlantı: " + d.message); Changed?.Invoke(); };
                s_C.OnProductsFetched += (s, p) => { Debug.Log("[Duello] IAP ürün geldi: " + p.Count); Ready = true; Message = ""; s_C.FetchPurchases(s_Store); Changed?.Invoke(); };
                s_C.OnProductsFetchFailed += (s, f) => { if (!Ready) Message = "Mağaza ürünleri yükleniyor…"; Debug.LogWarning("[Duello] IAP ürün hatası: " + f.FailureReason + " (" + (f.FailedFetchProducts?.Count ?? 0) + ")"); Changed?.Invoke(); };
                s_C.OnPurchasesFetchFailed += (s, d) => Debug.LogWarning("[Duello] IAP satın almalar: " + d.message);
                s_C.OnPurchasePending += OnPending;
                s_C.OnPurchaseFailed += (s, o) => { Message = o.FailureReason == PurchaseFailureReason.UserCancelled ? "" : "Satın alma tamamlanmadı."; Changed?.Invoke(); };
                s_C.OnPurchasesFetched += (s, orders) =>
                {
                    // geri yükleme / yeniden kurulum: tek seferlik paketlerin içeriği tekrar açılır (altın tekrar verilmez)
                    foreach (var o in orders.ConfirmedOrders) foreach (var it in o.CartOrdered.Items()) ApplyKit(it.Product.definition.id, false);
                    Changed?.Invoke();
                };
                s_C.SetStoreReconnectionRetryPolicyOnDisconnection(new ExponentialBackOffRetryPolicy(1000, 15000), s_Store);
                Watchdog();
            }
            catch (Exception e) { Message = "Mağaza açılamadı."; Debug.LogWarning("[Duello] IAP: " + e.Message); Changed?.Invoke(); }
        }

        /// <summary>Bağlantı kopuksa yeniden bağlanır, eksik ürün varsa yeniden ister. İlk deneme tutmasa da mağaza kendiliğinden toparlanır.</summary>
        static async void Watchdog()
        {
            float delay = 0f;
            while (Application.isPlaying)
            {
                try { Kick(false); } catch (Exception e) { Debug.LogWarning("[Duello] IAP: " + e.Message); }
                delay = AllLoaded() ? 60f : Mathf.Min(delay < 3f ? 3f : delay * 2f, 20f);
                await Task.Delay((int)(delay * 1000));
            }
        }

        static void Kick(bool force)
        {
            if (s_C == null) return;
            float now = Time.realtimeSinceStartup;
            var st = s_C.GetConnectionState(s_Store);
            // ilk durum Unavailable'dır (henüz bağlanılmadı); Connecting dışında her durumda bağlanmayı dene
            if (st != ConnectionState.Connected && st != ConnectionState.Connecting)
            {
                if (now - s_LastConnect > 4f) { s_LastConnect = now; Connect(); }
                return;
            }
            if (st != ConnectionState.Connected) return;
            if (!AllLoaded() && now - s_LastFetch > (force ? 2f : 4f)) Fetch();
        }

        static async void Connect()
        {
            try { await s_C.Connect(s_Store); }
            catch (Exception e) { Debug.LogWarning("[Duello] IAP bağlantı: " + e.Message); }
        }

        static void Fetch()
        {
            s_LastFetch = Time.realtimeSinceStartup;
            var defs = new List<ProductDefinition>();
            foreach (var p in Packs) defs.Add(new ProductDefinition(p.id, ProductType.Consumable));
            defs.Add(new ProductDefinition(Founder, ProductType.NonConsumable));
            defs.Add(new ProductDefinition(Deluxe, ProductType.NonConsumable));
            try { s_C.FetchProductsWithNoRetries(defs, s_Store); }
            catch (Exception e) { Debug.LogWarning("[Duello] IAP: " + e.Message); }
        }

        static bool AllLoaded()
        {
            if (!Ready || Price(Founder) == null || Price(Deluxe) == null) return false;
            foreach (var p in Packs) if (Price(p.id) == null) return false;
            return true;
        }

        /// <summary>Mağaza açılınca: bağlantı ya da fiyatı gelmemiş ürün varsa hemen yeniden dene.</summary>
        public static void Refresh()
        {
            try { Kick(true); } catch (Exception e) { Debug.LogWarning("[Duello] IAP: " + e.Message); }
        }

        static void OnPending(string store, PendingOrder order)
        {
            foreach (var it in order.CartOrdered.Items())
            {
                var id = it.Product.definition.id;
                if (id == Founder || id == Deluxe) ApplyKit(id, true);
                else for (int i = 0; i < Packs.Length; i++) if (Packs[i].id == id) Economy.AddGold(Packs[i].gold + (i == Economy.WeeklyPack(Packs.Length) ? Mathf.RoundToInt(Packs[i].gold * Economy.WeeklyBonus) : 0));
            }
            s_C.ConfirmPurchase(order);
            Message = "Teşekkürler! Satın alma tamamlandı."; Sfx.Play("ui_buy", 0.9f);
            Changed?.Invoke();
        }

        static void ApplyKit(string id, bool fresh)
        {
            if (id != Founder && id != Deluxe) return;
            bool first = !Economy.HasKit(id);
            Economy.UnlockWeapon("ak"); Economy.UnlockWeapon("shotgun");
            if (id == Deluxe) { Economy.UnlockWeapon("sniper"); Economy.GrantSkin("gold"); }
            if (first && fresh) Economy.AddGold(id == Deluxe ? 300 : 100);
            Economy.MarkKit(id);
        }

        public static string Price(string id)
        {
            var p = Ready ? s_C.GetProductById(id, s_Store) : null;
            return p != null && p.availableToPurchase ? p.metadata.localizedPriceString : null;
        }

        public static void Buy(string id)
        {
            var p = Ready ? s_C.GetProductById(id, s_Store) : null;
            if (p == null || !p.availableToPurchase) { Message = "Ürün yükleniyor, birkaç saniye sonra tekrar dene."; Refresh(); Changed?.Invoke(); return; }
            Message = "Mağaza açılıyor…"; Changed?.Invoke();
            s_C.PurchaseProduct(p);
        }

        public static void Restore()
        {
            if (s_C == null) { Refresh(); return; }
            Message = "Geri yükleniyor…"; Changed?.Invoke();
            s_C.RestoreTransactions((store, ok, err) => { Message = ok ? "Satın almalar geri yüklendi." : "Geri yükleme başarısız."; s_C.FetchPurchases(s_Store); Changed?.Invoke(); }, s_Store);
        }
    }
}
