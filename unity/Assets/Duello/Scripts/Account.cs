// Oyuncu hesabı: Unity Authentication + telefonun kendi girişi (iPhone: Apple, Android: Google hesap seçici)
// + yedek olarak Unity Player Accounts (Google / e-posta) + Cloud Save.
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
        /// <summary>Giriş yapılmış oyuncunun kalıcı kimliği (yoksa null).</summary>
        public static string PlayerId { get { try { return AuthenticationService.Instance.IsSignedIn ? AuthenticationService.Instance.PlayerId : null; } catch { return null; } } }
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

        /// <summary>Unity Player Accounts bağlı mı (hesap ayarları sayfası yalnız onda var).</summary>
        public static bool UnityLinked { get; private set; }

        static void RefreshLinked()
        {
            var info = AuthenticationService.Instance.PlayerInfo;
            Linked = UnityLinked = false;
            if (info?.Identities != null)
                foreach (var id in info.Identities)
                {
                    if (string.IsNullOrEmpty(id.TypeId) || id.TypeId == "anonymous") continue;
                    Linked = true; if (id.TypeId == "unity") UnityLinked = true;
                }
        }

        // ---------- telefonun kendi girişi (iPhone: Apple, Android: Google Play Games) ----------
        public static bool NativeAvailable
        {
            get
            {
#if UNITY_IOS && !UNITY_EDITOR
                return AppleAuth.AppleAuthManager.IsCurrentPlatformSupported;
#elif UNITY_ANDROID && !UNITY_EDITOR
                return !string.IsNullOrEmpty(GoogleWebClientId);
#else
                return false;
#endif
            }
        }

        public static string NativeLabel =>
#if UNITY_IOS
            "APPLE İLE GİRİŞ YAP";
#else
            "GOOGLE İLE GİRİŞ YAP";
#endif

        /// <summary>Ana giriş düğmesi: telefonun kendi hesap penceresini açar (yoksa Unity sayfası).</summary>
        public static void SignInNative()
        {
            if (Busy) return;
            if (!NativeAvailable) { SignIn(); return; }
            Busy = true; Message = ""; Raise();
#if UNITY_IOS && !UNITY_EDITOR
            AppleLogin();
#elif UNITY_ANDROID && !UNITY_EDITOR
            GoogleLogin();
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        static AppleAuth.IAppleAuthManager s_Apple;
        static void AppleLogin()
        {
            try
            {
                s_Apple ??= new AppleAuth.AppleAuthManager(new AppleAuth.Native.PayloadDeserializer());
                var args = new AppleAuth.AppleAuthLoginArgs(AppleAuth.Enums.LoginOptions.IncludeEmail | AppleAuth.Enums.LoginOptions.IncludeFullName);
                s_Apple.LoginWithAppleId(args, cred =>
                {
                    if (cred is AppleAuth.Interfaces.IAppleIDCredential c && c.IdentityToken != null)
                    {
                        var tok = System.Text.Encoding.UTF8.GetString(c.IdentityToken, 0, c.IdentityToken.Length);
                        Complete(a => a.LinkWithAppleAsync(tok), a => a.SignInWithAppleAsync(tok));
                    }
                    else Fail("Apple girişi tamamlanmadı.", "kimlik bilgisi yok");
                }, err => Fail("Apple girişi iptal edildi.", err?.LocalizedDescription));
            }
            catch (Exception e) { Fail("Apple girişi açılamadı.", e.Message); }
        }
#endif

/// <summary>Google Cloud "Duello Giris" projesindeki Web OAuth istemcisi (Unity'deki Google sağlayıcısıyla aynı).</summary>
        const string GoogleWebClientId = "1059099025708-rpbe5bb1m0d0ajkiq4b0rcarqgupjrap.apps.googleusercontent.com";

/// <summary>Aynı projedeki iOS OAuth istemcisi (com.yalduz.duello); URL şeması bunun tersidir.</summary>
        public const string GoogleIosClientId = "1059099025708-i98hh196mlmss7o8djr3er15kkhma09c.apps.googleusercontent.com";

        /// <summary>iPhone'da Google düğmesi var mı (Android'de ana düğme zaten Google).</summary>
        public static bool GoogleButton =>
#if UNITY_IOS && !UNITY_EDITOR
            true;
#else
            false;
#endif

        /// <summary>iPhone: Google'ın kendi giriş penceresini açar (Unity sayfası yok).</summary>
        public static void SignInGoogle()
        {
            if (Busy) return;
#if UNITY_IOS && !UNITY_EDITOR
            Busy = true; Message = ""; Raise();
            try { _DuelloGoogle_SignIn(GoogleIosClientId, GoogleWebClientId); }
            catch (Exception e) { Fail("Google girişi açılamadı.", e.Message); }
#elif UNITY_ANDROID && !UNITY_EDITOR
            SignInNative();
#else
            SignIn();
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void _DuelloGoogle_SignIn(string ios, string web);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int _DuelloGoogle_State();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern string _DuelloGoogle_Token();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern string _DuelloGoogle_Error();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void _DuelloGoogle_Reset();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void _DuelloGoogle_SignOut();

        static void IosGoogleTick()
        {
            if (_DuelloGoogle_State() != 2) return;
            var tok = _DuelloGoogle_Token(); var err = _DuelloGoogle_Error();
            _DuelloGoogle_Reset();
            if (!string.IsNullOrEmpty(tok)) Complete(a => a.LinkWithGoogleAsync(tok), a => a.SignInWithGoogleAsync(tok));
            else Fail(err == "Cancel" ? "Google girişi iptal edildi." : "Google girişi tamamlanmadı.", err);
        }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
        // Java tarafı cevabı kendi iş parçacığında verir; ana döngüde (Tick) işlenir.
        static volatile bool s_GDone; static string s_GToken, s_GErr;
        class GoogleCallback : AndroidJavaProxy
        {
            public GoogleCallback() : base("com.yalduz.duello.google.GoogleSignIn$Callback") { }
            public void onResult(string idToken, string error) { s_GToken = idToken; s_GErr = error; s_GDone = true; }
        }

        static void GoogleLogin()
        {
            try
            {
                var act = UnityEngine.Android.AndroidApplication.currentActivity;
                using var cls = new AndroidJavaClass("com.yalduz.duello.google.GoogleSignIn");
                cls.CallStatic("signIn", act, GoogleWebClientId, new GoogleCallback());
            }
            catch (Exception e) { Fail("Google girişi açılamadı.", e.Message); }
        }

        static void GoogleTick()
        {
            if (!s_GDone) return;
            s_GDone = false;
            var tok = s_GToken; s_GToken = null;
            if (!string.IsNullOrEmpty(tok)) Complete(a => a.LinkWithGoogleAsync(tok), a => a.SignInWithGoogleAsync(tok));
            else Fail(s_GErr != null && s_GErr.Contains("Cancel") ? "Google girişi iptal edildi." : "Google girişi tamamlanmadı.", s_GErr);
        }
#endif

        static void Fail(string msg, string why)
        {
            Busy = false; Message = msg; Debug.LogWarning("[Duello] Hesap: " + why); Raise();
        }

        /// <summary>Misafir oyuncuya kimliği bağlar; kimlik başka oyuncuya bağlıysa o oyuncuya geçip ilerlemeyi birleştirir.</summary>
        static async void Complete(Func<IAuthenticationService, Task> link, Func<IAuthenticationService, Task> signIn)
        {
            var auth = AuthenticationService.Instance;
            try
            {
                if (!auth.IsSignedIn) await signIn(auth);
                else
                {
                    try { await link(auth); }
                    catch (AuthenticationException e) when (e.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked)
                    {
                        auth.SignOut(true);
                        await signIn(auth);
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

        static void OnPlayerAccountSignedIn()
        {
            var token = PlayerAccountService.Instance.AccessToken;
            Complete(a => a.LinkWithUnityAsync(token), a => a.SignInWithUnityAsync(token));
        }

        public static async void SignOut()
        {
            if (Busy) return;
            try { await Push(); } catch { }
            AuthenticationService.Instance.SignOut(true);
            PlayerAccountService.Instance.SignOut();
#if UNITY_IOS && !UNITY_EDITOR
            try { _DuelloGoogle_SignOut(); } catch { }
#endif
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
#if UNITY_IOS && !UNITY_EDITOR
            s_Apple?.Update();
            IosGoogleTick();
#elif UNITY_ANDROID && !UNITY_EDITOR
            GoogleTick();
#endif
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
