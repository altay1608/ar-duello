// Oyuncu hesabı: Unity Authentication + Unity Player Accounts (Apple / Google / e-posta ile giriş) + Cloud Save.
// Açılışta oyuncu sessizce anonim oturum açar (ilerleme sunucuya da yazılır); "Giriş yap" Unity Player Accounts
// sayfasını açar, hesap bu oyuncuya bağlanır. Hesap başka cihazda/eski kurulumda kullanılmışsa o oyuncuya geçilir
// ve iki taraftaki ilerleme birleştirilir (sahip olunanların birleşimi, altının büyüğü).
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Authentication.PlayerAccounts;
using Unity.Services.CloudSave;
using Unity.Services.Core;
using UnityEngine;

namespace Duello
{
    public static class Account
    {
        public static bool Ready { get; private set; }
        public static bool Linked { get; private set; }
        public static string Message { get; private set; } = "";
        public static bool Busy { get; private set; }
        public static event Action Changed;

        static Task s_Init;
        /// <summary>Unity Services bir kez başlatılır (mağaza da bunu bekler).</summary>
        public static Task InitServices() => s_Init ??= UnityServices.InitializeAsync();

        const string Key = "profile";
        static bool s_Started, s_Dirty, s_Saving, s_Applying;
        static float s_DirtyAt;

        public static async void Start()
        {
            if (s_Started) return; s_Started = true;
            try
            {
                await InitServices();
                var auth = AuthenticationService.Instance;
                PlayerAccountService.Instance.SignedIn += OnPlayerAccountSignedIn;
                PlayerAccountService.Instance.SignInFailed += e => { Busy = false; Message = "Giriş tamamlanmadı."; Debug.LogWarning("[Duello] Hesap: " + e.Message); Raise(); };
                if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync(); // önbellekteki oturum varsa aynı oyuncu döner
                Ready = true;
                RefreshLinked();
                await Pull(merge: true);
                Economy.Changed += MarkDirty;
            }
            catch (Exception e) { Message = Linked ? "" : "Çevrimdışı: ilerleme bu cihazda saklanıyor."; Debug.LogWarning("[Duello] Hesap başlatılamadı: " + e.Message); }
            Raise();
        }

        static void RefreshLinked()
        {
            var info = AuthenticationService.Instance.PlayerInfo;
            Linked = false;
            if (info?.Identities != null) foreach (var id in info.Identities) if (id.TypeId == "unity") Linked = true;
        }

        public static string Status
        {
            get
            {
                if (!Ready) return "Hesap servisine bağlanılıyor…";
                if (!Linked) return "Misafir oyuncu · ilerlemeni korumak için giriş yap";
                var n = AuthenticationService.Instance.PlayerName;
                return "Giriş yapıldı" + (string.IsNullOrEmpty(n) ? "" : " · " + n.Split('#')[0]);
            }
        }

        // ---------- giriş / çıkış / silme ----------
        public static async void SignIn()
        {
            if (Busy) return;
            Busy = true; Message = "Giriş sayfası açılıyor…"; Raise();
            try
            {
                await InitServices();
                if (PlayerAccountService.Instance.IsSignedIn) { OnPlayerAccountSignedIn(); return; }
                await PlayerAccountService.Instance.StartSignInAsync();
            }
            catch (Exception e) { Busy = false; Message = "Giriş başlatılamadı."; Debug.LogWarning("[Duello] Hesap: " + e.Message); Raise(); }
        }

        static async void OnPlayerAccountSignedIn()
        {
            var token = PlayerAccountService.Instance.AccessToken;
            var auth = AuthenticationService.Instance;
            try
            {
                if (!auth.IsSignedIn) await auth.SignInWithUnityAsync(token);
                else
                {
                    try { await auth.LinkWithUnityAsync(token); }
                    catch (AuthenticationException e) when (e.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked)
                    {
                        // bu hesap daha önce başka bir oyuncuya bağlanmış: o oyuncuya geç, yereldekini birleştir
                        auth.SignOut(true);
                        await auth.SignInWithUnityAsync(token);
                    }
                }
                RefreshLinked();
                await Pull(merge: true);
                await Push();
                Message = "Hesabın bağlandı. İlerlemen kaydediliyor.";
            }
            catch (Exception e) { Message = "Giriş tamamlanamadı."; Debug.LogWarning("[Duello] Hesap: " + e.Message); }
            Busy = false; Raise();
        }

        public static async void SignOut()
        {
            if (Busy) return;
            try { await Push(); } catch { }
            AuthenticationService.Instance.SignOut(true);
            PlayerAccountService.Instance.SignOut();
            Linked = false; Message = "Çıkış yapıldı. Bu cihazdaki ilerleme duruyor.";
            try { await AuthenticationService.Instance.SignInAnonymouslyAsync(); } catch (Exception e) { Debug.LogWarning("[Duello] Hesap: " + e.Message); }
            Raise();
        }

        /// <summary>Sunucudaki oyuncu ve verileri silinir (App Store kuralı). Cihazdaki ilerleme kalır.</summary>
        public static async void DeleteAccount()
        {
            if (Busy || !Ready) return;
            Busy = true; Message = "Hesap siliniyor…"; Raise();
            try
            {
                await AuthenticationService.Instance.DeleteAccountAsync();
                PlayerAccountService.Instance.SignOut();
                Linked = false; Message = "Hesabın ve sunucudaki verilerin silindi.";
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
            catch (Exception e) { Message = "Hesap silinemedi, tekrar dene."; Debug.LogWarning("[Duello] Hesap silme: " + e.Message); }
            Busy = false; Raise();
        }

        public static void OpenPortal()
        {
            try { Application.OpenURL(PlayerAccountService.Instance.AccountPortalUrl); } catch { }
        }

        // ---------- bulut kaydı ----------
        static void MarkDirty() { if (s_Applying) return; s_Dirty = true; s_DirtyAt = Time.realtimeSinceStartup; }

        /// <summary>Oyun döngüsünden çağrılır: değişiklikten 3 sn sonra buluta yazar.</summary>
        public static void Tick()
        {
            if (s_Dirty && !s_Saving && Ready && Time.realtimeSinceStartup - s_DirtyAt > 3f) _ = Push();
        }

        static async Task Push()
        {
            if (!Ready || !AuthenticationService.Instance.IsSignedIn) return;
            s_Saving = true; s_Dirty = false;
            try { await CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object> { { Key, Export() } }); Debug.Log("[Duello] Bulut kaydı tamam (" + AuthenticationService.Instance.PlayerId + ", altın " + Economy.Gold + ")"); }
            catch (Exception e) { s_Dirty = true; Debug.LogWarning("[Duello] Bulut kaydı: " + e.Message); }
            s_Saving = false;
        }

        static async Task Pull(bool merge)
        {
            if (!AuthenticationService.Instance.IsSignedIn) return;
            try
            {
                var d = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { Key });
                if (d.TryGetValue(Key, out var item))
                {
                    var p = item.Value.GetAs<Profile>();
                    if (p != null) { Import(p, merge); Debug.Log("[Duello] Buluttan profil alındı (altın " + p.gold + ")"); }
                }
                else s_Dirty = true; // sunucuda yok: ilk kayıt
            }
            catch (Exception e) { Debug.LogWarning("[Duello] Bulut okuma: " + e.Message); }
        }

        [Serializable]
        public class Profile
        {
            public int v = 1, gold, xp, matches, wins, kills;
            public string sel, name;
            public List<string> weapons = new(), skins = new(), kits = new(), equipped = new();
        }

        static Profile Export()
        {
            var p = new Profile
            {
                gold = Economy.Gold, xp = PlayerPrefs.GetInt("xp"), matches = PlayerPrefs.GetInt("matches"), wins = PlayerPrefs.GetInt("wins"),
                kills = PlayerPrefs.GetInt("kills"), sel = Economy.Selected, name = PlayerPrefs.GetString("name", ""),
            };
            foreach (var g in Economy.Guns)
            {
                if (Economy.OwnsWeapon(g.key)) p.weapons.Add(g.key);
                p.equipped.Add(g.key + "=" + Economy.Equipped(g.key));
            }
            foreach (var s in Economy.Skins) if (Economy.Owns(s.Id)) p.skins.Add(s.Id);
            foreach (var k in new[] { Iap.Founder, Iap.Deluxe }) if (Economy.HasKit(k)) p.kits.Add(k);
            return p;
        }

        static void Import(Profile p, bool merge)
        {
            s_Applying = true;
            try
            {
                PlayerPrefs.SetInt("gold", merge ? Mathf.Max(p.gold, Economy.Gold) : p.gold);
                PlayerPrefs.SetInt("xp", Mathf.Max(p.xp, PlayerPrefs.GetInt("xp")));
                PlayerPrefs.SetInt("matches", Mathf.Max(p.matches, PlayerPrefs.GetInt("matches")));
                PlayerPrefs.SetInt("wins", Mathf.Max(p.wins, PlayerPrefs.GetInt("wins")));
                PlayerPrefs.SetInt("kills", Mathf.Max(p.kills, PlayerPrefs.GetInt("kills")));
                foreach (var w in p.weapons) PlayerPrefs.SetInt("own_w_" + w, 1);
                foreach (var s in p.skins) PlayerPrefs.SetInt("skin_own_" + s, 1);
                foreach (var k in p.kits) PlayerPrefs.SetInt("kit_" + k, 1);
                foreach (var e in p.equipped)
                {
                    var i = e.IndexOf('='); if (i <= 0) continue;
                    var gun = e.Substring(0, i); var skin = e.Substring(i + 1);
                    if (PlayerPrefs.GetInt("skin_own_" + skin, skin == "std" ? 1 : 0) == 1 || skin == "std") PlayerPrefs.SetString("skin_eq_" + gun, skin);
                }
                if (!string.IsNullOrEmpty(p.sel)) PlayerPrefs.SetString("sel_w", p.sel);
                if (string.IsNullOrEmpty(PlayerPrefs.GetString("name", "")) && !string.IsNullOrEmpty(p.name)) PlayerPrefs.SetString("name", p.name);
                PlayerPrefs.Save();
                Economy.NotifyChanged();
            }
            finally { s_Applying = false; }
            s_Dirty = true; s_DirtyAt = Time.realtimeSinceStartup; // birleşmiş hali geri yaz
        }

        static void Raise() => Changed?.Invoke();
    }
}
