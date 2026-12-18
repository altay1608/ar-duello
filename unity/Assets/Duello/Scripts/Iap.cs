// Uygulama içi satın alma (Unity IAP 5): altın paketleri (tüketilebilir) ve VIP (tek seferlik).
// Ürün kimlikleri App Store Connect ve Google Play Console'da aynı adla tanımlanır.
using System;
using System.Collections.Generic;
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
        public static bool Ready { get; private set; }
        public static string Message { get; private set; } = "";
        /// <summary>Durum değişti (ürünler geldi, satın alma bitti, hata) — arayüz yenilenir.</summary>
        public static event Action Changed;

        public static async void Init()
        {
            if (s_Starting) return; s_Starting = true;
            try { await Account.InitServices(); } catch (Exception e) { Debug.LogWarning("[Duello] UGS: " + e.Message); }
            try
            {
                s_Store = UnityIAPServices.GetDefaultStore();
                s_C = new PurchasingController(s_Store);
                s_C.OnProductsFetched += (s, p) => { Ready = true; Message = ""; s_C.FetchPurchases(); Changed?.Invoke(); };
                s_C.OnProductsFetchFailed += (s, f) => { Message = Ready ? "" : "Mağaza ürünleri yükleniyor, birazdan tekrar dene."; Debug.LogWarning("[Duello] IAP ürün: " + f.FailureReason); Changed?.Invoke(); };
                s_C.OnStoreDisconnected += (s, d) => { Message = "Mağazaya bağlanılamadı."; Debug.LogWarning("[Duello] IAP bağlantı: " + d.message); Changed?.Invoke(); };
                s_C.OnPurchasePending += OnPending;
                s_C.OnPurchaseFailed += (s, o) => { Message = o.FailureReason == PurchaseFailureReason.UserCancelled ? "" : "Satın alma tamamlanmadı."; Changed?.Invoke(); };
                s_C.OnPurchasesFetched += (s, orders) =>
                {
                    // geri yükleme / yeniden kurulum: tek seferlik paketlerin içeriği tekrar açılır (altın tekrar verilmez)
                    foreach (var o in orders.ConfirmedOrders) foreach (var it in o.CartOrdered.Items()) ApplyKit(it.Product.definition.id, false);
                    Changed?.Invoke();
                };
                await s_C.Connect();
                s_Connected = true;
                Fetch();
            }
            catch (Exception e) { Message = "Mağaza açılamadı."; Debug.LogWarning("[Duello] IAP: " + e.Message); Changed?.Invoke(); }
        }

        static bool s_Connected; static float s_LastFetch = -100f;
        static void Fetch()
        {
            s_LastFetch = Time.realtimeSinceStartup;
            var defs = new List<ProductDefinition>();
            foreach (var p in Packs) defs.Add(new ProductDefinition(p.id, ProductType.Consumable));
            defs.Add(new ProductDefinition(Founder, ProductType.NonConsumable));
            defs.Add(new ProductDefinition(Deluxe, ProductType.NonConsumable));
            s_C.FetchProductsWithNoRetries(defs, s_Store);
        }
        /// <summary>Mağaza açılınca: fiyatı gelmemiş ürün varsa yeniden iste (yeni eklenen ürünler mağazada geç görünebilir).</summary>
        public static void Refresh()
        {
            if (!s_Connected || s_C == null || Time.realtimeSinceStartup - s_LastFetch < 5f) return;
            bool missing = Price(Founder) == null || Price(Deluxe) == null;
            foreach (var p in Packs) if (Price(p.id) == null) missing = true;
            if (missing) try { Fetch(); } catch (Exception e) { Debug.LogWarning("[Duello] IAP: " + e.Message); }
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
            if (p == null || !p.availableToPurchase) { Message = "Bu ürün şu an mağazada yok."; Changed?.Invoke(); return; }
            Message = "Mağaza açılıyor…"; Changed?.Invoke();
            s_C.PurchaseProduct(p);
        }

        public static void Restore()
        {
            if (s_C == null) return;
            Message = "Geri yükleniyor…"; Changed?.Invoke();
            s_C.RestoreTransactions((store, ok, err) => { Message = ok ? "Satın almalar geri yüklendi." : "Geri yükleme başarısız."; s_C.FetchPurchases(); Changed?.Invoke(); });
        }
    }
}
