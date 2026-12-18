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
        public const string GoldS = "duello.gold.small", GoldM = "duello.gold.medium", GoldL = "duello.gold.large", Vip = "duello.vip";
        public static readonly (string id, int gold, string name)[] Packs =
        {
            (GoldS, 1000, "1.000 ALTIN"), (GoldM, 3500, "3.500 ALTIN"), (GoldL, 9000, "9.000 ALTIN"),
        };
        public const int VipGold = 2000;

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
            try { await UnityServices.InitializeAsync(); } catch (Exception e) { Debug.LogWarning("[Duello] UGS: " + e.Message); }
            try
            {
                s_Store = UnityIAPServices.GetDefaultStore();
                s_C = new PurchasingController(s_Store);
                s_C.OnProductsFetched += (s, p) => { Ready = true; Message = ""; s_C.FetchPurchases(); Changed?.Invoke(); };
                s_C.OnProductsFetchFailed += (s, f) => { Message = "Mağaza ürünleri alınamadı."; Debug.LogWarning("[Duello] IAP ürün: " + f.FailureReason); Changed?.Invoke(); };
                s_C.OnStoreDisconnected += (s, d) => { Message = "Mağazaya bağlanılamadı."; Debug.LogWarning("[Duello] IAP bağlantı: " + d.message); Changed?.Invoke(); };
                s_C.OnPurchasePending += OnPending;
                s_C.OnPurchaseFailed += (s, o) => { Message = o.FailureReason == PurchaseFailureReason.UserCancelled ? "" : "Satın alma tamamlanmadı."; Changed?.Invoke(); };
                s_C.OnPurchasesFetched += (s, orders) =>
                {
                    foreach (var o in orders.ConfirmedOrders) foreach (var it in o.CartOrdered.Items()) if (it.Product.definition.id == Vip) Economy.SetVip(true);
                    Changed?.Invoke();
                };
                await s_C.Connect();
                var defs = new List<ProductDefinition>();
                foreach (var p in Packs) defs.Add(new ProductDefinition(p.id, ProductType.Consumable));
                defs.Add(new ProductDefinition(Vip, ProductType.NonConsumable));
                s_C.FetchProductsWithNoRetries(defs, s_Store);
            }
            catch (Exception e) { Message = "Mağaza açılamadı."; Debug.LogWarning("[Duello] IAP: " + e.Message); Changed?.Invoke(); }
        }

        static void OnPending(string store, PendingOrder order)
        {
            foreach (var it in order.CartOrdered.Items())
            {
                var id = it.Product.definition.id;
                if (id == Vip) { if (!Economy.IsVip) Economy.AddGold(VipGold); Economy.SetVip(true); }
                else foreach (var p in Packs) if (p.id == id) Economy.AddGold(p.gold);
            }
            s_C.ConfirmPurchase(order);
            Message = "Teşekkürler! Satın alma tamamlandı.";
            Changed?.Invoke();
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
