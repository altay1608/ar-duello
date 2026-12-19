// Oyunun beyni: menü, modlar (antrenman, drone, 1'e 1), ateş, can, kutular, sunucu mesajları.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Duello
{
    public static class Boot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            if (Object.FindAnyObjectByType<Game>() != null) return;
            var go = new GameObject("Duello"); go.AddComponent<Game>();
        }
    }

    public static class Settings
    {
        public static float Volume { get => PlayerPrefs.GetFloat("vol", 1f); set => PlayerPrefs.SetFloat("vol", value); }
        public static bool Vibrate { get => PlayerPrefs.GetInt("vib", 1) == 1; set => PlayerPrefs.SetInt("vib", value ? 1 : 0); }
        public static bool Bodycam { get => PlayerPrefs.GetInt("bodycam", 1) == 1; set => PlayerPrefs.SetInt("bodycam", value ? 1 : 0); }
        public static bool Shadows { get => PlayerPrefs.GetInt("shadows", 1) == 1; set => PlayerPrefs.SetInt("shadows", value ? 1 : 0); }
        public static bool Occlusion { get => PlayerPrefs.GetInt("occl2", 0) == 1; set => PlayerPrefs.SetInt("occl2", value ? 1 : 0); }
    }

    public partial class Game : MonoBehaviour
    {
        public static class Settings { public static bool Vibrate => Duello.Settings.Vibrate; }

        enum Mode { None, Solo, Range, Net }
        static readonly string[] NetModes = { "timed", "onelife", "hunt" };
        static readonly string[] Ranks = { "ACEMİ", "ER", "ONBAŞI", "ÇAVUŞ", "ASTSUBAY", "TEĞMEN", "YÜZBAŞI", "BİNBAŞI", "ALBAY", "GENERAL" };

        ArRig m_Ar; PoseTracker m_Pose; ViewModel m_Gun; Drones m_Drones; Grenades m_Nades; Net m_Net; Ui m_Ui;
        readonly BodyZones m_Body = new();
        Bodycam m_Cam; BodyShadow m_Shadow; MenuStage m_Stage;

        // oyun durumu
        Mode m_Mode; bool m_Running, m_Paused, m_Dead;
        string m_W = "pistol"; readonly Dictionary<string, (int ammo, int mags)> m_Inv = new();
        bool m_Reloading; float m_ReloadEnd; float m_LastShot; float m_Bloom; bool m_Firing, m_Aiming;
        float m_Hp, m_MaxHp, m_EHp, m_EMax; int m_Kills, m_EKills, m_Shots, m_Hits, m_Heads, m_Streak, m_BestStreak, m_Score, m_Xp; float m_DmgOut, m_DmgIn, m_Best;
        int m_Nade, m_Flash; float m_EnemyDownUntil, m_BotNext, m_StartTime, m_Blind;
        string m_NetMode = "timed"; int m_Me; string m_Phase = "fight", m_Role; float m_Left; string m_Foe = "RAKİP"; bool m_EAlive = true; bool m_HasRoom;
        Vector3 m_StartFwd; GameObject m_Crate; int m_CrateId; string m_CrateKind; float m_CrateNext;
        float m_BannerT, m_ToastT, m_HitT, m_HurtA, m_WhiteA;
        readonly List<string> m_Feed = new();
        string m_SetFrom;

        void Awake()
        {
            Application.logMessageReceived += OnLog;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            m_Ar = gameObject.AddComponent<ArRig>(); m_Ar.Build();
            gameObject.AddComponent<Sfx>(); Sfx.I.Volume = Duello.Settings.Volume;
            gameObject.AddComponent<Fx>();
            m_Pose = gameObject.AddComponent<PoseTracker>();
            m_Gun = gameObject.AddComponent<ViewModel>();
            m_Drones = gameObject.AddComponent<Drones>();
            m_Nades = gameObject.AddComponent<Grenades>();
            m_Net = gameObject.AddComponent<Net>();
            m_Ui = Ui.Build(transform);
            m_Cam = gameObject.AddComponent<Bodycam>(); m_Cam.Init(m_Ar);
            try { m_Shadow = gameObject.AddComponent<BodyShadow>(); m_Shadow.Init(m_Ar); } catch (System.Exception e) { Debug.LogException(e); }
            // 3B başlangıç menüsü: oyun dışındayken arkada
            QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount, 6);
            m_Ar.Cam.cullingMask &= ~(1 << MenuStage.MenuLayer);
            m_Stage = gameObject.AddComponent<MenuStage>(); try { m_Stage.Init(); } catch (System.Exception e) { Debug.LogException(e); }
            m_Stage.Visible = () => !m_Running && !m_Ui.Hud.gameObject.activeSelf && (m_Ui.Menu.gameObject.activeSelf || m_Ui.Shop.gameObject.activeSelf || m_Ui.Bundle.gameObject.activeSelf);
            m_Stage.OnWeapon = n => m_Ui.MenuGun.text = "<size=22><color=#ff4a3d>S İ L A H</color></size>\n" + n;
        }

        void Start()
        {
            m_Gun.Init(m_Ar.Cam, m_Ar.ViewCam);
            m_Drones.Init(m_Ar); m_Nades.Init(m_Ar);
            try { m_Pose.Init(m_Ar.Background); } catch (System.Exception e) { Debug.LogError("[Duello] vücut algılama başlatılamadı: " + e); }
            m_Drones.OnPlayerHit = (d, pos) => Hurt(d, false, AngleOf(pos));
            m_Drones.OnKilled = d => { m_Score += 100 * m_Drones.Wave; m_Kills++; AddXp(25); Toast("+" + (100 * m_Drones.Wave)); };
            m_Nades.OnExplode = OnExplode;
            m_Net.OnMessage += OnNet;
            m_Net.OnClosed += e => { if (m_Mode == Mode.Net || m_HasRoom) { Finish("BAĞLANTI KOPTU", "Sunucuyla bağlantı kesildi.", false, false); m_HasRoom = false; } };
            Wire();
            ToMenu();
        }

        // ---------- arayüz bağlantıları ----------
        void Wire()
        {
            var u = m_Ui;
            u.Name.text = PlayerPrefs.GetString("name", "");
            u.Solo.onClick.AddListener(StartSolo);
            u.Range.onClick.AddListener(StartRange);
            for (int i = 0; i < 3; i++) { var k = i; u.Modes[i].onClick.AddListener(() => SelectMode(k)); }
            u.Create.onClick.AddListener(() => GoOnline(true));
            u.Join.onClick.AddListener(() => GoOnline(false));
            u.SetBtn.onClick.AddListener(() => OpenSettings(u.Menu));
            u.PauseSet.onClick.AddListener(() => OpenSettings(u.Pause));
            u.SetBack.onClick.AddListener(CloseSettings);
            u.PrivacyBtn.onClick.AddListener(() => Application.OpenURL("https://ar.89-28-202-112.sslip.io/gizlilik.html"));
            u.SupportBtn.onClick.AddListener(() => Application.OpenURL("https://ar.89-28-202-112.sslip.io/gizlilik.html#destek"));
            u.SetRestoreBtn.onClick.AddListener(() => { Iap.Restore(); Toast("Satın alımlar kontrol ediliyor…", 1.2f); });
            u.Ready.onClick.AddListener(() => { m_ReadyFlag = !m_ReadyFlag; m_Net.Send("ready", ("v", m_ReadyFlag)); });
            u.Leave.onClick.AddListener(ToMenu);
            u.Fire.Down = () => { m_Firing = true; TryFire(); };
            u.Fire.Up = () => m_Firing = false;
            u.Aim.Down = () => m_Aiming = true;
            u.Aim.Up = () => m_Aiming = false;
            u.Reload.onClick.AddListener(Reload);
            u.Swap.onClick.AddListener(SwapWeapon);
            u.Nade.onClick.AddListener(() => Throw(false));
            u.Flash.onClick.AddListener(() => Throw(true));
            u.PauseBtn.onClick.AddListener(() => SetPause(true));
            u.Resume.onClick.AddListener(() => SetPause(false));
            u.Quit.onClick.AddListener(ToMenu);
            u.Again.onClick.AddListener(Again);
            u.EndMenu.onClick.AddListener(ToMenu);
            u.Volume.value = Duello.Settings.Volume;
            u.Volume.onValueChanged.AddListener(v => { Duello.Settings.Volume = v; Sfx.I.Volume = v; });
            u.Vibrate.isOn = Duello.Settings.Vibrate;
            u.Vibrate.onValueChanged.AddListener(v => Duello.Settings.Vibrate = v);
            u.Bodycam.isOn = Duello.Settings.Bodycam;
            u.Bodycam.onValueChanged.AddListener(v => { Duello.Settings.Bodycam = v; m_Cam.SetOn(v); });
            u.Shadows.isOn = Duello.Settings.Shadows;
            u.Shadows.onValueChanged.AddListener(v => { Duello.Settings.Shadows = v; m_Shadow.SetOn(v); });
            u.Occl.isOn = Duello.Settings.Occlusion;
            u.Occl.onValueChanged.AddListener(v => { Duello.Settings.Occlusion = v; m_Ar.SetOcclusion(v); });
            SelectMode(0);
            // cephanelik ve mağaza
            u.ShopBtn.onClick.AddListener(OpenShop);
            u.ShopBack.onClick.AddListener(CloseShop);
            for (int i = 0; i < 4; i++) { var k = i; u.ShopGuns[i].onClick.AddListener(() => { m_ShopGun = k; m_ShopSkin = Economy.Equipped(Economy.Guns[k].key); u.ShopMsg.text = ""; RenderShop(); }); }
            for (int i = 0; i < u.ShopSkins.Length; i++) { var k = i; u.ShopSkins[i].onClick.AddListener(() => { m_ShopSkin = Economy.Skins[k].Id; u.ShopMsg.text = ""; RenderShop(); }); }
            u.ShopAction.onClick.AddListener(ShopBuy);
            u.StoreBtn.onClick.AddListener(() => OpenStore(false));
            u.BuyGoldBtn.onClick.AddListener(() => OpenStore(true));
            u.StoreBack.onClick.AddListener(CloseStore);
            u.KitBtns[0].onClick.AddListener(() => OpenBundle(0));
            u.KitBtns[1].onClick.AddListener(() => OpenBundle(1));
            u.BundleClose.onClick.AddListener(CloseBundle);
            u.BundleBuy.onClick.AddListener(() => Iap.Buy(m_Bundle == 1 ? Iap.Deluxe : Iap.Founder));
            for (int i = 0; i < u.BundleTiles.Length; i++) { int k = i; u.BundleTiles[i].onClick.AddListener(() => { m_BundleSel = k; Sfx.Play("ui_select", 0.5f); RenderBundle(); }); }
            for (int i = 0; i < u.PackBtns.Length; i++) { var k = i; u.PackBtns[i].onClick.AddListener(() => Iap.Buy(Iap.Packs[k].id)); }
            u.RestoreBtn.onClick.AddListener(Iap.Restore);
            Iap.Changed += () => { if (u.Bundle.gameObject.activeInHierarchy) RenderBundle(); if (u.Store.gameObject.activeInHierarchy) RenderStore(); if (u.Shop.gameObject.activeInHierarchy) RenderShop(); };
            Iap.Init();
            // hesap
            u.AccBtn.onClick.AddListener(() => { m_AccFrom = u.Settings.gameObject.activeSelf ? u.Settings : u.Menu; m_DelArm = -10; u.ShowOnly(u.AccountScr); RenderAccount(); });
            u.AccBack.onClick.AddListener(() => { u.ShowOnly(m_AccFrom ? m_AccFrom : u.Menu); RenderProfile(); RenderGold(); });
            u.AccSignIn.onClick.AddListener(() => { if (Account.Linked) Account.SignOut(); else Account.SignInNative(); });
            u.AccOther.onClick.AddListener(() => { if (Account.GoogleButton) Account.SignInGoogle(); else Account.SignIn(); });
            u.AccPortal.onClick.AddListener(Account.OpenPortal);
            u.AccDelete.onClick.AddListener(() =>
            {
                if (Time.unscaledTime - m_DelArm > 5f) { m_DelArm = Time.unscaledTime; Sfx.Play("ui_error", 0.5f); RenderAccount(); return; }
                m_DelArm = -10; Account.DeleteAccount();
            });
            Account.Changed += () => { RenderAccount(); RenderProfile(); RenderGold(); };
            // Light Wars tarzı ekler: kalkan, üst menü sekmeleri, günlük hediye, sıralama, paket kaydırma, AR'da dene
            u.ShieldBtn.onClick.AddListener(UseShield);
            for (int i = 0; i < u.NavTabs.Length; i++) { int k = i; u.NavTabs[i].onClick.AddListener(() => GoTab(k)); }
            u.GiftBtn.onClick.AddListener(ClaimGift);
            u.BoardBack.onClick.AddListener(() => GoTab(0));
            u.BundlePrev.onClick.AddListener(() => { m_Bundle = (m_Bundle + 1) % 2; m_BundleSel = 0; RenderBundle(); });
            u.BundleNext.onClick.AddListener(() => { m_Bundle = (m_Bundle + 1) % 2; m_BundleSel = 0; RenderBundle(); });
            u.BundleTry.onClick.AddListener(TryInAr);
            RenderAccount();
            Account.Start();
            Economy.Changed += () => { RenderGold(); m_Gun.ApplySkins(); };
        }
        bool m_ReadyFlag; float m_EnterT;
        static string s_LastErr = "";
        static void OnLog(string msg, string st, LogType t) { if (t == LogType.Exception || t == LogType.Error || (t == LogType.Warning && msg.Contains("XR"))) s_LastErr = (msg.Length > 140 ? msg.Substring(0, 140) : msg); }

        // ---------- cephanelik ----------
        int m_ShopGun; string m_ShopSkin = "std"; bool m_StoreFromShop;
        void RenderGold()
        {
            var g = Skin.Get("ic_coin") != null ? $"{Economy.Gold:N0}" : $"ALTIN  {Economy.Gold:N0}";
            m_Ui.GoldTxt.text = g; m_Ui.ShopGold.text = g; m_Ui.StoreGold.text = g;
        }
        void OpenShop()
        {
            m_ShopGun = Mathf.Max(0, System.Array.FindIndex(Economy.Guns, g => g.key == Economy.Selected));
            m_ShopSkin = Economy.Equipped(Economy.Guns[m_ShopGun].key); m_Ui.ShopMsg.text = ""; m_Ui.ShowOnly(m_Ui.Shop); RenderShop();
        }
        void CloseShop() { m_Stage.Force(null, null); m_Ui.ShowOnly(m_Ui.Menu); RenderProfile(); RenderGold(); }

        // silah özellikleri 0..1 (çubuklar) ve yazı
        static (float v, string s)[] Stats(WeaponDef w)
        {
            int dmg = w.Torso * Mathf.Max(1, w.Pellets);
            float acc = Mathf.Clamp01(1f - w.Ads / 0.06f);
            return new[]
            {
                (Mathf.Clamp01(dmg / 280f), dmg.ToString()),
                (Mathf.Clamp01(w.Rpm / 650f), $"{w.Rpm} /dk"),
                (Mathf.Clamp01(w.Mag / 30f), w.Mag.ToString()),
                (Mathf.Clamp01(1.2f / w.Reload), $"{w.Reload:0.0} sn"),
                (acc, $"%{Mathf.RoundToInt(acc * 100)}"),
            };
        }

        void RenderShop()
        {
            var u = m_Ui; var gun = Economy.Guns[m_ShopGun].key; var owned = Economy.OwnsWeapon(gun); var eq = Economy.Equipped(gun); var sel = Economy.Get(m_ShopSkin);
            for (int i = 0; i < 4; i++)
            {
                var k = Economy.Guns[i].key; bool on = i == m_ShopGun, own = Economy.OwnsWeapon(k);
                var rc = ColorUtility.ToHtmlStringRGB(Economy.RarityColor(k));
                string state = k == Economy.Selected ? "<color=#7dff8a>✓ SEÇİLİ</color>" : own ? "<color=#ffffffaa>SENİN</color>" : $"<color=#ffd440>KİLİTLİ · {Economy.WeaponPrice(k):N0}</color>";
                u.ShopGuns[i].GetComponentInChildren<Text>().text = $"<b>{Economy.Guns[i].name}</b>\n<size=18><color=#{rc}>{Economy.Rarity(k)}</color></size>\n<size=18>{state}</size>";
                if (Skin.Get("card_sel") != null) Skin.Set(u.ShopGuns[i].GetComponent<Image>(), on ? "card_sel" : "card", own ? Color.white : new Color(0.8f, 0.8f, 0.85f, 0.85f));
                else u.ShopGuns[i].GetComponent<Image>().color = on ? new Color(Economy.RarityColor(k).r, Economy.RarityColor(k).g, Economy.RarityColor(k).b, 0.45f) : new Color(1, 1, 1, own ? 0.1f : 0.05f);
                if (u.ShopLocks[i]) u.ShopLocks[i].gameObject.SetActive(!own);
            }
            var st = Stats(Weapons.Get(gun));
            for (int i = 0; i < st.Length; i++) { var r = u.StatBars[i].rectTransform; r.anchorMax = new Vector2(Mathf.Max(0.04f, st[i].v), 1); u.StatVals[i].text = st[i].s; }
            // kaplamalar sadece sahip olunan silahta
            u.SkinTitle.gameObject.SetActive(owned);
            for (int i = 0; i < Economy.Skins.Length; i++)
            {
                var s = Economy.Skins[i]; var own = Economy.Owns(s.Id);
                u.ShopSkins[i].gameObject.SetActive(owned);
                var state = s.Id == eq ? "<color=#7dff8a>TAKILI</color>" : own ? "<color=#ffffffaa>SENİN</color>" : $"<color=#ffd440>{s.Price:N0}</color>";
                u.ShopSkins[i].GetComponentInChildren<Text>().text = s.Name + "\n" + state;
                u.ShopSwatch[i].color = Swatch(s.Id);
                if (Skin.Get("card_gold") != null) Skin.Set(u.ShopSkins[i].GetComponent<Image>(), s.Id == m_ShopSkin ? "card_gold" : "card");
                else u.ShopSkins[i].GetComponent<Image>().color = s.Id == m_ShopSkin ? new Color(1f, 0.83f, 0.25f, 0.35f) : new Color(1, 1, 1, 0.08f);
            }
            var lab = u.ShopAction.GetComponentInChildren<Text>();
            if (!owned)
            {
                u.ShopName.text = $"{Economy.Guns[m_ShopGun].name}  ·  <color=#{ColorUtility.ToHtmlStringRGB(Economy.RarityColor(gun))}>{Economy.Rarity(gun)}</color>";
                lab.text = $"SATIN AL · {Economy.WeaponPrice(gun):N0} ALTIN"; u.ShopAction.interactable = true;
                m_Stage.Force(gun, "std");
            }
            else
            {
                u.ShopName.text = sel.Name + "  ·  " + Economy.Guns[m_ShopGun].name;
                if (!Economy.Owns(sel.Id)) lab.text = $"KAPLAMA AL · {sel.Price:N0}";
                else if (sel.Id != eq) lab.text = "KAPLAMAYI TAK";
                else lab.text = gun == Economy.Selected ? "SEÇİLİ SİLAH" : "BU SİLAHLA BAŞLA";
                u.ShopAction.interactable = !(sel.Id == eq && gun == Economy.Selected);
                m_Stage.Force(gun, sel.Id);
            }
            RenderGold();
        }
        static Color Swatch(string id) => id switch
        {
            "forest" => new Color(0.3f, 0.36f, 0.2f), "desert" => new Color(0.72f, 0.62f, 0.45f), "arctic" => new Color(0.85f, 0.88f, 0.92f),
            "carbon" => new Color(0.12f, 0.12f, 0.14f), "crimson" => new Color(0.75f, 0.08f, 0.06f), "gold" => new Color(1f, 0.78f, 0.3f), _ => new Color(0.3f, 0.31f, 0.33f),
        };
        void ShopBuy()
        {
            var gun = Economy.Guns[m_ShopGun].key; var s = Economy.Get(m_ShopSkin);
            if (!Economy.OwnsWeapon(gun))
            {
                if (!Economy.BuyWeapon(gun)) { m_Ui.ShopMsg.text = $"{Economy.WeaponPrice(gun) - Economy.Gold:N0} altın eksik."; Sfx.Play("ui_error", 0.6f); OpenStore(true); return; }
                Sfx.Play("ui_buy", 0.8f); Economy.Selected = gun; Toast(Economy.Guns[m_ShopGun].name + " AÇILDI", 1.2f);
            }
            else if (!Economy.Owns(s.Id))
            {
                if (!Economy.Buy(s.Id)) { m_Ui.ShopMsg.text = $"{s.Price - Economy.Gold:N0} altın eksik."; Sfx.Play("ui_error", 0.6f); OpenStore(true); return; }
                Sfx.Play("ui_buy", 0.8f); Economy.Equip(gun, s.Id);
            }
            else if (s.Id != Economy.Equipped(gun)) { Economy.Equip(gun, s.Id); Sfx.Play("weapon_change", 1f); }
            else { Economy.Selected = gun; Sfx.Play("weapon_change", 1f); }
            m_Ui.ShopMsg.text = ""; RenderShop();
        }

        // ---------- mağaza ----------
        // ---------- paket penceresi ----------
        static readonly string[][] BundleGuns = { new[] { "ak", "shotgun" }, new[] { "ak", "shotgun", "sniper" } };
        int m_Bundle, m_BundleSel;
        void OpenBundle(int k)
        {
            m_Bundle = k; m_BundleSel = 0; Iap.Refresh(); Sfx.Play("ui_open", 0.5f);
            m_Ui.BundleMsg.text = ""; m_Stage.Showcase = true; m_Ui.ShowOnly(m_Ui.Bundle); RenderBundle();
        }
        void CloseBundle() { m_Stage.Showcase = false; m_Stage.Force(null, null); m_Ui.ShowOnly(m_Ui.Store); RenderStore(); }
        static void SetPos(Component c, Vector2 p)
        {
            var r = (RectTransform)c.transform; r.anchoredPosition = p;
            var d = r.GetComponent<Dual>(); if (d) { d.PPos = p; d.LPos = p; }
        }
        void RenderBundle()
        {
            var u = m_Ui; bool dl = m_Bundle == 1; var id = dl ? Iap.Deluxe : Iap.Founder; var skin = dl ? "gold" : "std";
            var guns = BundleGuns[m_Bundle]; int n = guns.Length + (dl ? 1 : 0);
            u.BundleTitle.text = dl ? "DELUXE PAKET" : "KURUCU PAKETİ";
            u.BundleSub.text = dl ? "AK-74M  ·  POMPALI  ·  AWP  ·  ALTIN KAPLAMA  ·  300 ALTIN" : "AK-74M  ·  POMPALI  ·  100 ALTIN";
            u.BundleCoin.text = dl ? "+300" : "+100";
            const float W = 270f; float total = n * W + 260f, x0 = -total / 2 + W / 2;
            for (int i = 0; i < u.BundleTiles.Length; i++)
            {
                bool on = i < n; u.BundleTiles[i].gameObject.SetActive(on); if (!on) continue;
                SetPos(u.BundleTiles[i], new Vector2(x0 + i * W, -252));
                bool gun = i < guns.Length;
                u.BundleIcons[i].gameObject.SetActive(gun); u.BundleSwatch[i].gameObject.SetActive(!gun);
                if (gun) { var tex = m_Stage.Icon(guns[i], skin); u.BundleIcons[i].texture = tex; u.BundleIcons[i].color = tex ? Color.white : new Color(1, 1, 1, 0); }
                u.BundleTileTxt[i].text = gun ? Weapons.Get(guns[i]).Name : "ALTIN KAPLAMA";
                u.BundleSel[i].gameObject.SetActive(i == m_BundleSel);
            }
            SetPos(u.BundleCoin, new Vector2(x0 + n * W + 60, -252));
            m_Stage.Force(guns[Mathf.Min(m_BundleSel, guns.Length - 1)], skin);
            bool owned = Economy.HasKit(id) || (!dl && Economy.HasKit(Iap.Deluxe));
            var price = Iap.Price(id);
            u.BundleBuy.GetComponentInChildren<Text>().text = owned ? "SAHİPSİN" : price != null ? $"SATIN AL   ·   {price}" : "FİYAT YÜKLENİYOR…";
            u.BundleBuy.interactable = !owned && price != null;
            u.BundleMsg.text = Iap.Message.Length > 0 ? Iap.Message : (!Iap.Ready ? "Mağazaya bağlanılıyor…" : "");
            for (int i = 0; i < u.BundleDots.Length; i++) u.BundleDots[i].color = i == m_Bundle ? Color.white : new Color(1, 1, 1, 0.3f);
        }

        void OpenStore(bool fromShop) { m_StoreFromShop = fromShop; Iap.Refresh(); Sfx.Play("ui_open", 0.5f); m_Ui.ShowOnly(m_Ui.Store); RenderStore(); }
        void CloseStore() { m_Ui.ShopMsg.text = ""; if (m_StoreFromShop) { m_Ui.ShowOnly(m_Ui.Shop); RenderShop(); } else { m_Ui.ShowOnly(m_Ui.Menu); RenderGold(); } }
        void RenderStore()
        {
            var u = m_Ui;
            string P(string id) => Iap.Price(id) ?? "…";
            bool f = Economy.HasKit(Iap.Founder), d = Economy.HasKit(Iap.Deluxe);
            u.KitBtns[0].GetComponentInChildren<Text>().text = f || d
                ? "<size=36><b>KURUCU PAKETİ</b></size>\n<color=#7dff8a>ALINDI</color>"
                : $"<size=36><b>KURUCU PAKETİ</b></size>\n<size=34><color=#ffd440>{P(Iap.Founder)}</color></size>\n<size=20>AK-74M + POMPALI + 100 ALTIN</size>";
            u.KitBtns[0].interactable = true;
            u.KitBtns[1].GetComponentInChildren<Text>().text = d
                ? "<size=36><b>DELUXE PAKET</b></size>\nALINDI"
                : $"<size=36><b>DELUXE PAKET</b></size>\n<size=34>{P(Iap.Deluxe)}</size>\n<size=20>3 SİLAH + ALTIN KAPLAMA + 300 ALTIN</size>";
            u.KitBtns[1].interactable = true;
            for (int k = 0; k < 2; k++)
                for (int j = 0; j < u.KitIcons[k].Length; j++)
                {
                    var tex = m_Stage.Icon(BundleGuns[k][j], k == 1 ? "gold" : "std");
                    u.KitIcons[k][j].texture = tex; u.KitIcons[k][j].color = tex ? Color.white : new Color(1, 1, 1, 0);
                }
            for (int i = 0; i < u.PackBtns.Length; i++)
            {
                var p = Iap.Packs[i];
                bool wk = i == Economy.WeeklyPack(Iap.Packs.Length); int bonus = wk ? Mathf.RoundToInt(p.gold * Economy.WeeklyBonus) : 0;
                u.PackBtns[i].GetComponentInChildren<Text>().text = wk
                    ? $"<size=44><b>{p.gold:N0}</b></size> <size=34><color=#7dff8a>+{bonus:N0}</color></size>  <color=#ffd440>ALTIN</color>\n<color=#9fd0ff>{P(p.id)}</color>"
                    : $"<size=44><b>{p.gold:N0}</b></size>  <color=#ffd440>ALTIN</color>\n<color=#9fd0ff>{P(p.id)}</color>";
                u.PackBtns[i].interactable = Iap.Price(p.id) != null;
            }
            u.StoreMsg.text = Iap.Message.Length > 0 ? Iap.Message : (!Iap.Ready ? "Mağazaya bağlanılıyor…" : "");
            RenderGold();
        }

        void SelectMode(int k)
        {
            m_NetMode = NetModes[k];
            for (int i = 0; i < 3; i++)
            {
                if (Skin.Get("btn_gold") != null) Skin.Set(m_Ui.Modes[i], i == k ? "btn_gold" : "btn_dark", i == k ? Ui.DarkInk : Color.white);
                else
                {
                    var img = m_Ui.Modes[i].GetComponent<UnityEngine.UI.Image>(); img.color = i == k ? Color.white : new Color(1, 1, 1, 0.08f);
                    m_Ui.Modes[i].GetComponentInChildren<UnityEngine.UI.Text>().color = i == k ? Color.black : Color.white;
                }
            }
        }

        void OpenSettings(RectTransform from) { m_SetFrom = from == m_Ui.Pause ? "pause" : "menu"; m_Ui.ShowOnly(m_Ui.Settings); }
        void CloseSettings() { PlayerPrefs.Save(); m_Ui.ShowOnly(m_SetFrom == "pause" ? m_Ui.Pause : m_Ui.Menu); }

        string MyName()
        {
            var n = m_Ui.Name.text.Trim(); if (n.Length == 0) n = "Oyuncu";
            PlayerPrefs.SetString("name", m_Ui.Name.text.Trim()); return n;
        }

        // ---------- profil ----------
        static int LevelOf(int xp) => Mathf.Min(99, 1 + Mathf.FloorToInt(Mathf.Sqrt(xp / 120f)));
        static string RankOf(int lvl) => Ranks[Mathf.Clamp((lvl - 1) / 3, 0, Ranks.Length - 1)];
        int ProfileXp { get => PlayerPrefs.GetInt("xp", 0); set => PlayerPrefs.SetInt("xp", value); }
        void AddXp(int n) => m_Xp += n;
        RectTransform m_AccFrom; float m_DelArm = -10;
        void RenderAccount()
        {
            var u = m_Ui;
            u.AccStatus.text = Account.Status;
            if (u.AccBtnLabel)
            {
                u.AccBtnLabel.text = Account.Linked ? "HESAP" : "GİRİŞ";
                var ink = Account.Linked ? Color.white : Ui.DarkInk;
                Skin.Set(u.AccBtn, Account.Linked ? "btn_dark" : "btn_gold", ink);
                var ico = u.AccBtn.transform.Find("Icon"); if (ico) ico.GetComponent<UnityEngine.UI.Image>().color = ink;
            }
            u.AccMsg.text = Account.Message;
            u.AccSignIn.GetComponentInChildren<Text>().text = Account.Linked ? "ÇIKIŞ YAP" : Account.NativeAvailable ? Account.NativeLabel : "GOOGLE / APPLE İLE GİRİŞ";
            u.AccOther.gameObject.SetActive(!Account.Linked && (Account.NativeAvailable || Account.GoogleButton));
            u.AccOther.GetComponentInChildren<Text>().text = Account.GoogleButton ? "GOOGLE İLE GİRİŞ YAP" : "DİĞER SEÇENEKLER (GOOGLE / E-POSTA)";
            u.AccOther.interactable = Account.Ready && !Account.Busy;
            Skin.Set(u.AccSignIn, Account.Linked ? "btn_dark" : "btn_gold", Account.Linked ? Color.white : Ui.DarkInk);
            u.AccSignIn.interactable = Account.Ready && !Account.Busy;
            u.AccPortal.gameObject.SetActive(Account.UnityLinked);
            bool armed = Time.unscaledTime - m_DelArm <= 5f;
            u.AccDelete.GetComponentInChildren<Text>().text = armed ? "EMİN MİSİN? SİL" : "HESABI SİL";
            u.AccDelete.interactable = Account.Ready && !Account.Busy;
            if (armed) u.AccMsg.text = "Hesabın ve sunucudaki ilerlemen kalıcı olarak silinir. Onaylamak için tekrar bas.";
        }

        void RenderProfile()
        {
            var lvl = LevelOf(ProfileXp);
            m_Ui.Profile.text = $"SEVİYE {lvl} · {RankOf(lvl)}   ·   {PlayerPrefs.GetInt("matches", 0)} maç · {PlayerPrefs.GetInt("wins", 0)} galibiyet · {PlayerPrefs.GetInt("kills", 0)} eleme";
        }

        // ---------- mod başlatma ----------
        void ResetState()
        {
            m_Inv.Clear(); foreach (var w in Weapons.All) m_Inv[w.Key] = (w.Mag, w.Mags);
            m_W = Economy.Selected; m_Gun.Want(m_W); m_Gun.Swap = 1f;
            m_Reloading = false; m_Firing = false; m_Aiming = false; m_Bloom = 0; m_Dead = false; m_Paused = false;
            m_Kills = m_EKills = m_Shots = m_Hits = m_Heads = m_Streak = m_BestStreak = m_Score = m_Xp = 0; m_DmgOut = m_DmgIn = m_Best = 0;
            m_Nade = 2; m_Flash = 2; m_EnemyDownUntil = 0; m_EAlive = true; m_Phase = "fight"; m_Role = null; m_Blind = 0;
            m_StartFwd = m_Ar.Flat(m_Ar.Cam.transform.forward);
            RemoveCrate(); m_CrateNext = Time.time + 15f; m_Drones.Clear(); m_Feed.Clear();
            m_HurtA = m_WhiteA = 0;
            m_StartTime = Time.time;
        }

        void StartSolo()
        {
            ResetState(); m_Mode = Mode.Solo; m_MaxHp = m_Hp = 300; m_EMax = m_EHp = 400; m_BotNext = Time.time + 3f;
            EnterGame(); Banner("BAŞLA!", 1.2f);
        }

        void StartRange()
        {
            ResetState(); m_Mode = Mode.Range; m_MaxHp = m_Hp = 300;
            foreach (var w in Weapons.All) m_Inv[w.Key] = (w.Mag, 5);
            m_Nade = 4; m_Flash = 2;
            EnterGame(); m_Drones.Begin(); Banner("DALGA 1", 1.5f);
        }

        async void GoOnline(bool create)
        {
            m_Ui.MenuMsg.color = Ui.Dim; m_Ui.MenuMsg.text = "Sunucuya bağlanıyor…";
            if (!create && m_Ui.Code.text.Trim().Length != 4) { m_Ui.MenuMsg.color = Ui.Red; m_Ui.MenuMsg.text = "4 haneli oda kodunu yaz."; return; }
            if (!await m_Net.Connect()) { m_Ui.MenuMsg.color = Ui.Red; m_Ui.MenuMsg.text = "Sunucuya bağlanılamadı. İnternetini kontrol et."; return; }
            var lvl = LevelOf(ProfileXp);
            if (create) m_Net.Send("create", ("mode", m_NetMode), ("name", MyName()), ("lvl", lvl));
            else m_Net.Send("join", ("code", m_Ui.Code.text.Trim()), ("name", MyName()), ("lvl", lvl));
        }

        void EnterGame()
        {
            m_Ui.ShowOnly(null); m_Ui.Hud.gameObject.SetActive(true);
            m_Running = true; m_Pose.Running = true; m_EnterT = Time.unscaledTime;
            m_Shadow.Reanchor();
        }

        void ToMenu()
        {
            if (m_HasRoom || m_Mode == Mode.Net) m_Net.Send("leave");
            m_HasRoom = false; m_Mode = Mode.None; m_Running = false; m_Dead = false; Fx.ClearHoles();
            m_Drones.Clear(); RemoveCrate();
            m_Ui.Hud.gameObject.SetActive(false); m_Ui.ShowOnly(m_Ui.Menu); m_Ui.MenuMsg.text = "";
            m_Pose.Running = false; Time.timeScale = 1;
            RenderProfile(); RenderGold();
            m_ShieldUntil = m_FoeShieldUntil = 0; m_ShieldReady = 0;
            if (Economy.DailyAvailable) { m_Ui.MenuMsg.color = Ui.Accent; m_Ui.MenuMsg.text = "GÜNLÜK HEDİYEN HAZIR · SAĞ ÜSTTEKİ SANDIĞA BAS"; }
            if (m_Trial) { m_Trial = false; m_Gun.ApplySkins(); OpenStore(false); OpenBundle(m_TrialKit); }
        }

        void Again()
        {
            if (m_Mode == Mode.Solo) StartSolo();
            else if (m_Mode == Mode.Range) StartRange();
            else if (m_Mode == Mode.Net && m_HasRoom) { m_Ui.ShowOnly(m_Ui.Lobby); m_Ui.Hud.gameObject.SetActive(false); m_ReadyFlag = true; m_Net.Send("ready", ("v", true)); }
            else ToMenu();
        }

        void SetPause(bool p)
        {
            if (m_Mode == Mode.Net && p) { m_Ui.ShowOnly(m_Ui.Pause); return; }     // çevrim içi maç durmaz
            m_Paused = p; Time.timeScale = p && m_Mode != Mode.Net ? 0 : 1;
            m_Ui.ShowOnly(p ? m_Ui.Pause : null);
        }

        // ---------- silah ----------
        WeaponDef W => Weapons.Get(m_W);
        bool Alive => !m_Dead && m_Hp > 0;
        bool CanShoot => !(m_Mode == Mode.Net && (m_Phase == "hide" || m_Role == "hider"));

        Vector2 AimPoint => new Vector2(Screen.width / 2f, Screen.height / 2f) + m_Gun.AimPx;

        float SpreadPx()
        {
            var w = W; bool ads = m_Gun.Ads > 0.5f;
            return Mathf.Min(Screen.width, Screen.height) * ((ads ? w.Ads : w.Hip) + m_Bloom * (ads ? 0.3f : 1f));
        }

        void TryFire()
        {
            if (!m_Running || m_Paused || m_Reloading || !Alive || m_Gun.Swap > 0.05f || !CanShoot) return;
            var w = W; var inv = m_Inv[m_W];
            if (Time.time - m_LastShot < w.Interval) return;
            if (inv.ammo <= 0) { m_LastShot = Time.time; Sfx.Play("bolt", 0.5f, 1.6f); if (inv.mags > 0) Reload(); return; }
            m_LastShot = Time.time; m_Inv[m_W] = (inv.ammo - 1, inv.mags); m_Shots++;
            m_Body.Build(m_Pose);
            var c = AimPoint;   // artı işaretinin olduğu yer (silah yaylanınca/geri tepince kayar)
            var hits = new List<string>(); Vector2 first = c; bool crateHit = false;
            bool canHitPerson = m_Mode == Mode.Net ? m_EAlive : m_Mode == Mode.Solo && Time.time > m_EnemyDownUntil;
            for (int i = 0; i < w.Pellets; i++)
            {
                var pt = Bodycam.ToSource(c + Random.insideUnitCircle * SpreadPx());   // lens/sarsıntı sonrası gerçek nişan noktası
                if (i == 0) first = pt;
                var ray = m_Ar.Cam.ScreenPointToRay(pt);
                if (m_Crate && m_Crate.GetComponent<Collider>().Raycast(ray, out _, 20f)) crateHit = true;
                if (m_Mode == Mode.Range)
                {
                    var d = m_Drones.Raycast(ray, out var hp);
                    if (d != null) { m_Drones.Damage(d, w.Torso, hp); m_Hits++; HitMarker(false, false); }
                    else BulletHole(pt, w);
                    continue;
                }
                var z = canHitPerson ? m_Body.Test(pt) : Zone.None;
                if (z != Zone.None) hits.Add(z == Zone.Head ? "head" : z == Zone.Torso ? "torso" : "limb");
                else BulletHole(pt, w);
            }
            m_Bloom = Mathf.Min(0.035f, m_Bloom + 0.006f * w.Kick);
            Sfx.Shot(w); m_Gun.Fire(); Sfx.Vibrate(w.Kick > 2f);
            var far = m_Ar.Cam.ScreenPointToRay(first).GetPoint(14f);
            Fx.Tracer(m_Gun.Muzzle, far);
            if (hits.Count > 0)
            {
                m_Hits++;
                bool head = hits.Contains("head"); int total = hits.Sum(h => w.Dmg(h == "head" ? Zone.Head : h == "torso" ? Zone.Torso : Zone.Limb));
                m_DmgOut += total; m_Best = Mathf.Max(m_Best, total); if (head) m_Heads++;
                AddXp(head ? 15 : 5); HitMarker(head, false);
                Sfx.Play("body_hit", 0.5f, head ? 1.3f : 1f);
                if (m_Mode == Mode.Solo) { if (Time.time < m_FoeShieldUntil) { Toast("KALKAN!", 0.6f); Sfx.Play("ui_select", 0.8f, 0.7f); } else { m_EHp -= total; if (m_EHp <= 0) BotDown(); } }
            }
            if (m_Mode == Mode.Net) m_Net.Send(new Dictionary<string, object> { ["t"] = "shot", ["w"] = m_W, ["hits"] = hits });
            if (crateHit) CollectCrate();
            var after = m_Inv[m_W]; if (after.ammo == 0 && after.mags > 0) Invoke(nameof(Reload), 0.26f);
        }

        /// <summary>Iska giden mermi gerçek duvara/zemine iz bırakır (saçma tanesi daha küçük).</summary>
        void BulletHole(Vector2 pt, WeaponDef w)
        {
            if (m_Ar.SurfaceHit(pt, out var p, out var n)) Fx.BulletHole(p, n, w.Pellets > 1 ? 0.04f : w.Key == "sniper" ? 0.085f : 0.07f);
        }

        void Reload()
        {
            var w = W; var inv = m_Inv[m_W];
            if (m_Reloading || !Alive || inv.ammo == w.Mag || inv.mags <= 0 || m_Gun.Swap > 0.05f) return;
            m_Reloading = true; m_Firing = false; m_ReloadEnd = Time.time + w.Reload;
            m_Gun.ReloadAnim(w.Reload);
            Sfx.Play("reload_mag", 0.9f);
            Invoke(nameof(RackSound), Mathf.Max(0.1f, w.Reload - 0.3f));
        }
        void RackSound() => Sfx.Play(m_W == "sniper" ? "bolt" : "rack", 0.9f);

        /// <summary>Editörden test için (DuelloCommands "dbg ...").</summary>
        public void DebugCmd(string c)
        {
            var a = c.Split(' ');
            if (a[0] == "shop") { OpenShop(); if (a.Length > 1) { m_ShopGun = int.Parse(a[1]); m_ShopSkin = Economy.Equipped(Economy.Guns[m_ShopGun].key); RenderShop(); } }
            else if (a[0] == "range") { StartRange(); if (a.Length > 1) { m_W = a[1]; m_Gun.Want(m_W); m_Gun.Swap = 1f; } }
            else if (a[0] == "menu") ToMenu();
            else if (a[0] == "aim") m_Aiming = a.Length < 2 || a[1] == "1";
            else if (a[0] == "ar") { var rig = m_Ar.transform.Find("AR Rig"); UnityEngine.Debug.Log($"[Duello] AR {UnityEngine.XR.ARFoundation.ARSession.state} kare {m_Ar.Frames} feed {(m_Ar.Feed ? m_Ar.Feed.Frames : -1)} kök {(rig ? rig.gameObject.activeSelf : false)}"); }
            else if (a[0] == "skin" && a.Length > 1) { m_ShopSkin = a[1]; RenderShop(); }
            else if (a[0] == "store") OpenStore(false);
            else if (a[0] == "board") OpenBoard();
            else if (a[0] == "solo") StartSolo();
            else if (a[0] == "hurt") Hurt(15, false, a.Length > 1 ? float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture) : 0);
            else if (a[0] == "shield") UseShield();
            else if (a[0] == "ehp") m_EHp = m_EMax * 0.4f;
            else if (a[0] == "stage") UnityEngine.Debug.Log("[Duello] sahne " + m_Stage.DebugInfo());
            else if (a[0] == "chroma") Chroma(a.Length < 2 || a[1] == "1");
            else if (a[0] == "dpose") m_Drones.Showcase();
            else if (a[0] == "rlist") { var sb = new System.Text.StringBuilder(); foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.enabled && r.gameObject.activeInHierarchy && (m_Ar.Cam.cullingMask & (1 << r.gameObject.layer)) != 0 && (r.bounds.size.magnitude > 1.5f || Vector3.Distance(r.bounds.center, m_Ar.Cam.transform.position) < 3f)) sb.Append($"{r.name}<{(r.transform.parent ? r.transform.parent.name : "-")}> L{r.gameObject.layer} {r.bounds.size} sc={r.gameObject.scene.name}\n"); UnityEngine.Debug.Log("[Duello] rlist\n" + sb); }
            else if (a[0] == "vlist") { var sb = new System.Text.StringBuilder(); foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.enabled && r.gameObject.activeInHierarchy && r.gameObject.layer == ArRig.ViewLayer) sb.Append($"{r.name}<{(r.transform.parent ? r.transform.parent.name : "-")}> {r.GetType().Name} {r.bounds.size} mat={(r.sharedMaterial ? r.sharedMaterial.name : "-")}\n"); UnityEngine.Debug.Log("[Duello] vlist\n" + sb); }
            else if (a[0] == "hide" && a.Length > 1) { foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.name.StartsWith(a[1], System.StringComparison.OrdinalIgnoreCase) || (r.transform.parent && r.transform.parent.name.StartsWith(a[1], System.StringComparison.OrdinalIgnoreCase))) r.enabled = false; }
            else if (a[0] == "bg" && a.Length > 1 && ColorUtility.TryParseHtmlString("#" + a[1], out var bgc)) m_Ar.Cam.backgroundColor = bgc;
            else if (a[0] == "freeze") Time.timeScale = a.Length > 1 && a[1] == "0" ? 1f : 0f;
            else if (a[0] == "fire") { m_Firing = true; TryFire(); Invoke(nameof(StopFire), 0.12f); }
            else if (a[0] == "bundle") { OpenStore(false); OpenBundle(a.Length > 1 ? int.Parse(a[1]) : 1); if (a.Length > 2) { m_BundleSel = int.Parse(a[2]); RenderBundle(); } }
        }

        void StopFire() => m_Firing = false;

        /// <summary>Mağaza görseli için: kamera görüntüsü yerine düz yeşil (sonradan gerçek oda fotoğrafıyla birleştirilir).</summary>
        bool m_Chroma;
        void Chroma(bool on)
        {
            m_Chroma = on;
            var cam = m_Ar.Cam;
            if (m_Ar.Background) m_Ar.Background.enabled = !on;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = on ? new Color(0f, 1f, 0f, 1f) : Color.black;
            const int sim = (1 << 30) | (1 << 31);
            if (on) cam.cullingMask &= ~sim; else cam.cullingMask |= sim;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.gameObject.scene.name != null && r.gameObject.scene.name.Contains("Simulation")) r.enabled = !on;
            foreach (var pl in FindObjectsByType<UnityEngine.XR.ARFoundation.ARPlane>(FindObjectsSortMode.None))
                foreach (var r in pl.GetComponentsInChildren<Renderer>(true)) r.enabled = !on;
            var pm = FindFirstObjectByType<UnityEngine.XR.ARFoundation.ARPlaneManager>(); if (pm) pm.enabled = !on;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.name.StartsWith("Shadow Catcher") || (r.sharedMaterial && r.sharedMaterial.name.StartsWith("Simulation"))) r.enabled = !on;
            UnityEngine.Debug.Log("[Duello] chroma3 " + on + " mask " + cam.cullingMask);
        }

        void SwapWeapon()
        {
            if (m_Reloading || !Alive || m_Gun.Swap > 0.05f) return;
            var own = System.Array.FindAll(Weapons.All, x => Economy.OwnsWeapon(x.Key) || (m_Trial && System.Array.IndexOf(m_TrialGuns, x.Key) >= 0));
            if (own.Length < 2) { Toast("Başka silahın yok · CEPHANELİK'ten aç", 1.2f); return; }
            var i = System.Array.FindIndex(own, x => x.Key == m_W);
            m_W = own[(i + 1) % own.Length].Key; m_Gun.Want(m_W); m_Gun.Swap = 1f; m_Firing = false; m_Bloom = 0;
            Sfx.Play("weapon_change", 0.8f); Toast(W.Name, 0.9f);
        }

        void Throw(bool flash)
        {
            if (!m_Running || m_Paused || !Alive || !CanShoot) return;
            if (flash) { if (m_Flash <= 0) return; m_Flash--; } else { if (m_Nade <= 0) return; m_Nade--; }
            m_Nades.Throw(flash);
        }

        void OnExplode(Vector3 p, float R, bool flash)
        {
            var cam = m_Ar.Cam;
            var dist = Vector3.Distance(p, cam.transform.position);
            if (flash)
            {
                // kendi flaşına bakarsan sen de kör olursun
                var sp = cam.WorldToViewportPoint(p);
                if (sp.z > 0 && sp.x > -0.1f && sp.x < 1.1f && sp.y > -0.1f && sp.y < 1.1f && dist < 8f) m_WhiteA = Mathf.Lerp(1f, 0.4f, dist / 8f);
                if (m_Mode == Mode.Net) m_Net.Send("flash");
                return;
            }
            if (dist < 1.4f) Hurt(Mathf.Lerp(60, 15, dist / 1.4f), false, AngleOf(p));
            if (m_Mode == Mode.Range) { m_Drones.Explosion(p, R, 250); return; }
            // insan rakip: patlamanın ekrandaki dairesi gövdeye değiyor mu
            var s = cam.WorldToScreenPoint(p);
            if (s.z <= 0) return;
            var rPx = Mathf.Clamp(R / (Mathf.Max(0.5f, s.z) * 2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * Screen.height, Mathf.Min(Screen.width, Screen.height) * 0.2f, Mathf.Min(Screen.width, Screen.height) * 0.55f);
            m_Body.Build(m_Pose);
            if (!m_Body.InCircle(s, rPx)) return;
            HitMarker(true, false); m_DmgOut += Weapons.GrenadeDmg;
            if (m_Mode == Mode.Solo) { m_EHp -= Weapons.GrenadeDmg; if (m_EHp <= 0) BotDown(); }
            if (m_Mode == Mode.Net) m_Net.Send(new Dictionary<string, object> { ["t"] = "shot", ["w"] = "grenade", ["hits"] = new List<string> { "torso" } });
        }

        void Hurt(float d, bool penalty = false, float? ang = null)
        {
            if (m_Mode != Mode.Net && !penalty && Time.time < m_ShieldUntil) { ShieldBlocked(); return; }
            if (!penalty) Arc(ang ?? FoeAngle());
            if (m_Mode != Mode.Net) { if (!Alive) return; m_Hp -= d; }
            m_DmgIn += Mathf.Max(0, d);
            m_HurtA = Mathf.Min(1f, 0.7f + d / 90f);
            Sfx.Play("body_hit", 1f); Sfx.Vibrate(true);
            m_Gun.Kick = Mathf.Min(2.6f, m_Gun.Kick + 1.6f);
            if (penalty) Toast("KAÇIŞ CEZASI · KAMERAYI AÇIK TUT", 1.5f);
            if (m_Mode != Mode.Net && m_Hp <= 0)
            {
                var acc = m_Shots > 0 ? Mathf.RoundToInt(100f * m_Hits / m_Shots) : 0;
                Finish("VURULDUN", m_Mode == Mode.Range ? $"Dalga {m_Drones.Wave} · Skor {m_Score}" : $"Eleme: {m_Kills} · İsabet: %{acc}", false);
            }
        }

        void BotDown()
        {
            m_Kills++; m_Streak++; AddXp(40); Feed("SEN > BOT");
            foreach (var k in m_Inv.Keys.ToList()) { var v = m_Inv[k]; m_Inv[k] = (v.ammo, v.mags + 1); }
            m_EnemyDownUntil = Time.time + 3f; Sfx.Play("enemy_destroy", 0.8f);
            Banner(m_Streak >= 3 ? "SERİ x" + m_Streak : "ELEDİN", 1.4f); Toast("+1 ŞARJÖR", 2f); HitMarker(true, true);
            Invoke(nameof(BotBack), 3f);
        }
        void BotBack() => m_EHp = m_EMax;

        void BotTick()
        {
            if (m_Dead || Time.time < m_EnemyDownUntil) return;
            if (!m_Pose.HasPose) { m_BotNext = Mathf.Max(m_BotNext, Time.time + 0.9f); return; }
            if (m_EHp < m_EMax * 0.45f && Time.time > m_BotShieldReady) { m_FoeShieldUntil = Time.time + 3f; m_BotShieldReady = Time.time + 25f; Toast("GÖLGE KALKAN AÇTI", 1.2f); Sfx.Play("weapon_change", 0.7f, 1.5f); }
            if (Time.time < m_BotNext) return;
            m_BotNext = Time.time + 1.3f + Random.value * 1.7f;
            Sfx.Play("enemy_attack", 0.5f);
            if (Random.value < 0.6f) Hurt(18 + Random.Range(0, 30));
        }

        // ---------- kutular: odada gerçek bir yere konur, yanına yürüyünce alınır ----------
        void SpawnCrate(int id, string kind, float yaw, float pitch)
        {
            RemoveCrate();
            m_CrateId = id; m_CrateKind = kind;
            var dir = Quaternion.Euler(0, yaw, 0) * m_StartFwd;
            var dist = Random.Range(1.8f, 3.2f);
            var p = m_Ar.Cam.transform.position + dir * dist; p.y = m_Ar.FloorY + 0.25f;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "Crate";
            go.transform.position = p; go.transform.localScale = Vector3.one * 0.3f;
            var mat = new Material(Shader.Find("Unlit/Color")) { color = kind == "hp" ? new Color(0.25f, 0.85f, 0.35f) : new Color(1f, 0.8f, 0.2f) };
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var cross = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(cross.GetComponent<Collider>());
            cross.transform.SetParent(go.transform, false); cross.transform.localScale = new Vector3(1.02f, 0.25f, 1.02f);
            cross.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Unlit/Color")) { color = Color.white };
            m_Crate = go;
            Toast(kind == "hp" ? "CAN KUTUSU ÇIKTI · YANINA YÜRÜ" : "MERMİ KUTUSU ÇIKTI · YANINA YÜRÜ", 2.2f);
            Sfx.Play("weapon_change", 0.6f, 0.8f);
        }

        void RemoveCrate() { if (m_Crate) Destroy(m_Crate); m_Crate = null; }

        void CollectCrate()
        {
            if (!m_Crate) return;
            if (m_Mode == Mode.Net) { m_Net.Send("pickup", ("id", m_CrateId)); return; }
            Grant(m_CrateKind, true); RemoveCrate(); m_CrateNext = Time.time + 25f;
        }

        void Grant(string kind, bool mine)
        {
            if (!mine) { Toast(kind == "hp" ? "RAKİP CAN ALDI" : "RAKİP MERMİ ALDI", 1.4f); return; }
            if (kind == "hp") { if (m_Mode != Mode.Net) m_Hp = Mathf.Min(m_MaxHp, m_Hp + 150); Toast("+150 CAN", 1.6f); }
            else { foreach (var k in m_Inv.Keys.ToList()) { var v = m_Inv[k]; m_Inv[k] = (v.ammo, v.mags + 2); } m_Nade++; Toast("+2 ŞARJÖR · +1 BOMBA", 1.6f); }
            Sfx.Play("shell_in", 1f); AddXp(10);
        }

        // ---------- bitiş ----------
        void Finish(string title, string msg, bool won, bool counted = true)
        {
            m_Dead = true; m_Firing = false; m_Aiming = false; m_Running = false;
            var acc = m_Shots > 0 ? Mathf.RoundToInt(100f * m_Hits / m_Shots) : 0;
            m_Ui.EndTitle.text = title; m_Ui.EndMsg.text = msg;
            string xpLine = "";
            if (counted)
            {
                if (m_Mode == Mode.Net) AddXp(50 + (won ? 100 : 0));
                var before = LevelOf(ProfileXp); ProfileXp += m_Xp;
                PlayerPrefs.SetInt("matches", PlayerPrefs.GetInt("matches", 0) + 1);
                if (won) PlayerPrefs.SetInt("wins", PlayerPrefs.GetInt("wins", 0) + 1);
                PlayerPrefs.SetInt("kills", PlayerPrefs.GetInt("kills", 0) + m_Kills); PlayerPrefs.Save();
                var after = LevelOf(ProfileXp);
                var gold = Economy.MatchReward(m_Score, m_Kills, m_Heads, won, m_Mode == Mode.Net); Economy.AddGold(gold);
                xpLine = $"\n\n+{m_Xp} XP · +{gold} ALTIN · SEVİYE {after} · {RankOf(after)}" + (after > before ? " · SEVİYE ATLADIN!" : "");
            }
            m_Ui.EndStats.text = $"ELEME  {m_Kills}     İSABET  %{acc}     KAFA  {m_Heads}\nVERİLEN HASAR  {Mathf.RoundToInt(m_DmgOut)}     ALINAN  {Mathf.RoundToInt(m_DmgIn)}\nEN İYİ ATIŞ  {Mathf.RoundToInt(m_Best)}     EN UZUN SERİ  {m_BestStreak}" + xpLine;
            m_Ui.Again.GetComponentInChildren<UnityEngine.UI.Text>().text = m_Mode == Mode.Net ? "RÖVANŞ" : "TEKRAR OYNA";
            m_Xp = 0; Time.timeScale = 1; m_Paused = false;
            m_Ui.ShowOnly(m_Ui.End);
            if (counted) _ = Leaderboard.Submit(MyName());
        }

        // ---------- kare döngüsü ----------
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            Account.Tick();
            if (m_DelArm > 0 && Time.unscaledTime - m_DelArm > 5f) { m_DelArm = -10; if (m_Ui.AccountScr.gameObject.activeSelf) RenderAccount(); }
            UpdateFx(dt);
            if (m_Ui.Settings.gameObject.activeSelf)
            {
                var bg = m_Ar.Background; var mat = bg ? bg.material : null;
                var bgTxt = m_Ar.Feed ? $"özel çizici {m_Ar.Feed.Frames}" : $"{(bg && bg.enabled ? "açık" : "kapalı")} {(mat ? mat.shader.name : "-")} {(mat && mat.shader.isSupported ? "" : "DESTEKSİZ")}";
                m_Ui.SetInfo.text = $"AR {UnityEngine.XR.ARFoundation.ARSession.state} · {UnityEngine.XR.ARFoundation.ARSession.notTrackingReason} · kare {m_Ar.Frames} · arka plan {bgTxt} · v{Application.version}" + (s_LastErr.Length > 0 ? "\nSon hata: " + s_LastErr : "");
            }
            if (!m_Running || m_Paused) return;
            var w = W;
            m_Gun.Ads = Mathf.MoveTowards(m_Gun.Ads, m_Aiming && !m_Reloading ? 1 : 0, dt * 6f);
            m_Gun.Hidden = w.Scope && m_Gun.Ads > 0.6f;
            m_Bloom = Mathf.Max(0, m_Bloom - dt * 0.05f);
            if (m_Firing && w.Auto) TryFire();
            if (m_Reloading && Time.time >= m_ReloadEnd) { m_Reloading = false; var inv = m_Inv[m_W]; m_Inv[m_W] = (w.Mag, inv.mags - 1); }
            m_BestStreak = Mathf.Max(m_BestStreak, m_Streak);
            if (m_Mode == Mode.Solo) BotTick();
            if (m_Mode != Mode.Net && !m_Crate && Time.time > m_CrateNext) { m_CrateNext = Time.time + 25f; SpawnCrate(0, Random.value < 0.5f ? "hp" : "ammo", Random.Range(-80f, 80f), 0); }
            if (m_Crate)
            {
                m_Crate.transform.Rotate(0, 70f * Time.deltaTime, 0, Space.World);
                var a = m_Crate.transform.position; var b = m_Ar.Cam.transform.position; a.y = b.y = 0;
                if (Vector3.Distance(a, b) < 0.75f) CollectCrate();
            }
            if (m_Mode == Mode.Net) m_Left = Mathf.Max(0, m_Left - Time.deltaTime);
            RenderHud();
        }

        void UpdateFx(float dt)
        {
            m_HurtA = Mathf.Max(0, m_HurtA - dt * 1.2f);
            m_WhiteA = Mathf.Max(0, m_WhiteA - dt * 0.45f);
            m_Ui.Hurt.color = new Color(0.85f, 0, 0, m_HurtA);
            m_Ui.White.color = new Color(1, 1, 1, m_WhiteA);
            if (m_BannerT > 0) { m_BannerT -= dt; if (m_BannerT <= 0) m_Ui.Banner.text = ""; }
            if (m_ToastT > 0) { m_ToastT -= dt; if (m_ToastT <= 0) m_Ui.Toast.text = ""; }
            for (int i = 0; i < m_ArcT.Length; i++) { if (m_ArcT[i] > 0) m_ArcT[i] -= dt; var ac = m_Ui.Arcs[i].color; ac.a = Mathf.Clamp01(m_ArcT[i] / 1.2f) * 0.95f; m_Ui.Arcs[i].color = ac; }
            { float t = Time.time, sa = 0;
              if (t < m_ShieldUntil) sa = (0.5f + 0.2f * Mathf.Sin(t * 7f)) * Mathf.Clamp01((m_ShieldUntil - t) / 0.4f);
              m_ShieldHitT = Mathf.Max(0, m_ShieldHitT - dt * 3f); sa = Mathf.Min(1f, sa + m_ShieldHitT * 0.5f);
              var sc2 = m_Ui.ShieldFx.color; sc2.a = sa; m_Ui.ShieldFx.color = sc2;
              bool ready = t >= m_ShieldReady; m_Ui.ShieldTxt.text = ready ? "KALKAN" : $"KALKAN\n{Mathf.CeilToInt(m_ShieldReady - t)}";
              m_Ui.ShieldBtn.GetComponent<UnityEngine.UI.Image>().color = new Color(0.35f, 0.85f, 1f, ready ? 0.35f : 0.1f); }
            if (m_NavMsgT > 0) { m_NavMsgT -= dt; if (m_NavMsgT <= 0) m_Ui.NavMsg.text = ""; }
            if (m_Ui.Nav.gameObject.activeSelf) m_Ui.GiftBadge.gameObject.SetActive(Economy.DailyAvailable);
            if (m_Ui.Store.gameObject.activeSelf && Time.unscaledTime > m_NextStoreTick) { m_NextStoreTick = Time.unscaledTime + 1f; RenderOffer(); }
            if (m_HitT > 0) { m_HitT -= dt; var c = m_Ui.HitMark.color; c.a = Mathf.Clamp01(m_HitT / 0.25f); m_Ui.HitMark.color = c; }
        }

        void RenderHud()
        {
            var u = m_Ui; var w = W; var inv = m_Inv[m_W];
            u.Ammo.text = m_Reloading ? "···" : $"{inv.ammo}<size=34> / {inv.mags * w.Mag}</size>";
            u.Ammo.supportRichText = true;
            u.WName.text = w.Name;
            u.HpFill.rectTransform.anchorMax = new Vector2(1, Mathf.Clamp01(m_Hp / Mathf.Max(1, m_MaxHp)));
            u.HpFill.color = m_Hp / Mathf.Max(1, m_MaxHp) < 0.3f ? Ui.Red : Color.white;
            u.HpText.text = Mathf.Max(0, Mathf.RoundToInt(m_Hp)).ToString();
            u.NadeTxt.text = $"BOMBA\n{m_Nade}"; u.FlashTxt.text = $"FLAŞ\n{m_Flash}";
            // rakip adı + can çubuğu (kırmızı iz gecikmeli iner)
            bool bar = m_Mode == Mode.Solo || m_Mode == Mode.Net;
            u.EBar.gameObject.SetActive(bar);
            SetPos(u.Score, new Vector2(0, bar ? -118 : -70));
            if (bar)
            {
                float frac = Mathf.Clamp01(m_EHp / Mathf.Max(1, m_EMax));
                m_ETrail = frac >= m_ETrail ? frac : Mathf.MoveTowards(m_ETrail, frac, Time.unscaledDeltaTime * 0.45f);
                u.EFill.rectTransform.anchorMax = new Vector2(frac, 1); u.ETrail.rectTransform.anchorMax = new Vector2(m_ETrail, 1);
                u.EFill.color = Time.time < m_FoeShieldUntil ? new Color(0.45f, 0.9f, 1f) : new Color(1, 1, 1, 0.95f);
                u.EName.text = m_Mode == Mode.Solo ? "GÖLGE" : m_Foe.ToUpperInvariant();
            }
            RenderAmmoSegs(w, inv);
            RenderFoeShield();
            switch (m_Mode)
            {
                case Mode.Solo: u.Score.text = $"ELEME {m_Kills}"; u.Timer.text = ""; break;
                case Mode.Range: u.Score.text = $"DALGA {m_Drones.Wave}  ·  SKOR {m_Score}  ·  KALAN {m_Drones.List.Count}"; u.Timer.text = ""; break;
                case Mode.Net:
                    u.Score.text = $"SEN {m_Kills} - {m_EKills} {m_Foe.ToUpperInvariant()}";
                    var s = Mathf.CeilToInt(m_Left); u.Timer.text = (m_Phase == "hide" ? (m_Role == "hider" ? "SAKLAN " : "BEKLE ") : "") + $"{s / 60}:{s % 60:00}"; break;
            }
            // kamera görüntüsü gelmiyorsa nedenini göster (AR oturumu durumu)
            bool noFeed = m_Ar.Frames == 0 && Time.unscaledTime - m_EnterT > 3f;
            if (noFeed) u.ScanHint.text = $"Kamera görüntüsü gelmiyor · AR: {UnityEngine.XR.ARFoundation.ARSession.state} · {UnityEngine.XR.ARFoundation.ARSession.notTrackingReason}" + (s_LastErr.Length > 0 ? "\n" + s_LastErr : "");
            else if (u.ScanHint.text.StartsWith("Kamera")) u.ScanHint.text = "Telefonu yavaşça gezdir, zemini tarıyorum…";
            u.ScanHint.gameObject.SetActive(!m_Chroma && (noFeed || ((m_Mode == Mode.Range || m_Crate) && !m_Ar.HasFloor)));
            // nişangâh: dağılma kadar açılır
            var spread = SpreadPx() / Mathf.Max(1, Screen.height) * 1920f;
            for (int i = 0; i < 4; i++)
            {
                var b = (RectTransform)u.Cross.GetChild(i);
                var g = 18 + spread * 0.7f;
                b.anchoredPosition = i == 0 ? new Vector2(0, g) : i == 1 ? new Vector2(0, -g) : i == 2 ? new Vector2(g, 0) : new Vector2(-g, 0);
            }
            u.Cross.gameObject.SetActive(m_Gun.Ads < 0.6f && m_Gun.Low < 0.6f);   // nişan alırken gez-arpacık / dürbün kullanılır
            // artı işareti silahla birlikte kayar ve yatar
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)u.Cross.parent, AimPoint, null, out var lp))
            {
                u.Cross.anchoredPosition = lp; u.HitMark.rectTransform.anchoredPosition = lp;
            }
            u.Cross.localRotation = Quaternion.Euler(0, 0, m_Gun.AimRoll);
            var sc = u.Scope.color; sc.a = w.Scope ? Mathf.Clamp01((m_Gun.Ads - 0.6f) / 0.25f) : 0; u.Scope.color = sc;
            // tehdit oku: ateş etmeye hazırlanan drone ekran dışındaysa
            var th = m_Mode == Mode.Range ? m_Drones.Charging() : null;
            var tc = u.Threat.color; tc.a = 0;
            if (th != null)
            {
                var vp = m_Ar.Cam.WorldToViewportPoint(th.Go.transform.position);
                bool off = vp.z < 0 || vp.x < 0 || vp.x > 1;
                if (off) { var right = vp.z < 0 ? vp.x < 0.5f : vp.x > 0.5f; u.Threat.rectTransform.anchorMin = u.Threat.rectTransform.anchorMax = new Vector2(right ? 0.96f : 0.04f, 0.5f); u.Threat.rectTransform.anchoredPosition = Vector2.zero; tc.a = Mathf.PingPong(Time.time * 4, 1); }
            }
            u.Threat.color = tc;
        }

        // ---------- Light Wars tarzı ekler ----------
        float m_ETrail = 1, m_ShieldUntil, m_ShieldReady, m_FoeShieldUntil, m_BotShieldReady, m_ShieldHitT, m_LastFoeAng, m_NavMsgT, m_NextStoreTick;
        readonly float[] m_ArcT = new float[4]; int m_ArcI, m_SegN = -1;
        bool m_Trial; int m_TrialKit; string[] m_TrialGuns = new string[0];

        /// <summary>Dünyadaki noktanın oyuncuya göre yönü (0 = önde, 90 = sağda).</summary>
        float AngleOf(Vector3 world) { var v = m_Ar.Cam.transform.InverseTransformPoint(world); return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; }
        /// <summary>Rakip kamerada görünüyorsa ekrandaki yönü, görünmüyorsa son bilinen yön.</summary>
        float FoeAngle()
        {
            if (m_Pose.HasPose && m_Pose.Screen != null && m_Pose.Screen.Length > 12)
            {
                var pt = (m_Pose.Screen[11] + m_Pose.Screen[12]) * 0.5f;
                m_LastFoeAng = Mathf.Atan2(pt.x - Screen.width * 0.5f, pt.y - Screen.height * 0.5f) * Mathf.Rad2Deg;
                return m_LastFoeAng;
            }
            return m_LastFoeAng + Random.Range(-25f, 25f);
        }
        void Arc(float ang) { int i = m_ArcI++ % m_ArcT.Length; m_Ui.Arcs[i].rectTransform.localRotation = Quaternion.Euler(0, 0, -ang); m_ArcT[i] = 1.2f; }

        void UseShield()
        {
            if (!m_Running || m_Paused || !Alive || Time.time < m_ShieldReady) return;
            m_ShieldReady = Time.time + 25f; m_ShieldUntil = Time.time + 4f;
            Sfx.Play("weapon_change", 0.9f, 1.6f); Banner("KALKAN", 0.8f); Sfx.Vibrate(false);
            if (m_Mode == Mode.Net) m_Net.Send("shield");
        }
        void ShieldBlocked() { m_ShieldHitT = 1f; Sfx.Play("ui_select", 0.9f, 0.7f); Toast("KALKAN ENGELLEDİ", 0.8f); }

        void RenderAmmoSegs(WeaponDef w, (int ammo, int mags) inv)
        {
            var box = m_Ui.AmmoSegs; int n = Mathf.Clamp(w.Mag, 1, 40);
            if (n != m_SegN)
            {
                m_SegN = n;
                for (int i = box.childCount - 1; i >= 0; i--) Destroy(box.GetChild(i).gameObject);
                float H = box.rect.height > 10 ? box.rect.height : 300f, gap = n <= 15 ? 5 : n <= 30 ? 3 : 2, sh = (H - gap * (n - 1)) / n;
                for (int i = 0; i < n; i++)
                {
                    var img = Ui.Img("seg", box, Color.white); var r = img.rectTransform;
                    r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(0.5f, 1);
                    r.offsetMin = new Vector2(0, 0); r.offsetMax = new Vector2(0, 0); r.sizeDelta = new Vector2(0, sh); r.anchoredPosition = new Vector2(0, -i * (sh + gap));
                }
            }
            int full = m_Reloading ? Mathf.FloorToInt(n * Mathf.Clamp01(1f - (m_ReloadEnd - Time.time) / Mathf.Max(0.1f, w.Reload))) : Mathf.CeilToInt(inv.ammo * n / (float)Mathf.Max(1, w.Mag));
            bool low = !m_Reloading && inv.ammo <= Mathf.Max(1, w.Mag / 4);
            for (int i = 0; i < box.childCount; i++)
            {
                bool on = (n - 1 - i) < full;   // alttan dolar, üstten boşalır
                box.GetChild(i).GetComponent<UnityEngine.UI.Image>().color = on ? (low ? new Color(1f, 0.35f, 0.3f, 0.95f) : new Color(1, 1, 1, 0.92f)) : new Color(1, 1, 1, 0.16f);
            }
        }

        void RenderFoeShield()
        {
            var fs = m_Ui.FoeShield; var c = fs.color; c.a = 0;
            if (Time.time < m_FoeShieldUntil && m_Pose.HasPose && m_Pose.Screen != null && m_Pose.Screen.Length > 24)
            {
                var s = m_Pose.Screen; var top = s[0]; var hip = (s[23] + s[24]) * 0.5f; var mid = (top + hip) * 0.5f;
                float px = Mathf.Max(220f, Vector2.Distance(top, hip) * 2.1f);
                var parent = (RectTransform)fs.transform.parent;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, mid, null, out var lp) &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, mid + new Vector2(px, 0), null, out var lp2))
                {
                    fs.rectTransform.anchorMin = fs.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    fs.rectTransform.anchoredPosition = lp; float sz = Mathf.Abs(lp2.x - lp.x); fs.rectTransform.sizeDelta = new Vector2(sz, sz);
                    c.a = (0.65f + 0.2f * Mathf.Sin(Time.time * 6f)) * Mathf.Clamp01((m_FoeShieldUntil - Time.time) / 0.4f);
                }
            }
            fs.color = c;
        }

        // üst menü sekmeleri
        void GoTab(int i)
        {
            m_Stage.Showcase = false;
            switch (i)
            {
                case 0: m_Stage.Force(null, null); m_Ui.ShowOnly(m_Ui.Menu); RenderProfile(); RenderGold(); break;
                case 1: OpenShop(); break;
                case 2: OpenBoard(); break;
                case 3: OpenStore(false); break;
            }
        }

        void ClaimGift()
        {
            var (g, day) = Economy.ClaimDaily();
            if (g > 0) { m_Ui.NavMsg.text = $"GÜNLÜK HEDİYE · {day}. GÜN · +{g} ALTIN"; Sfx.Play("shell_in", 1f); Sfx.Play("ui_buy", 0.6f); RenderGold(); if (m_Ui.MenuMsg.text.StartsWith("GÜNLÜK")) m_Ui.MenuMsg.text = ""; }
            else { m_Ui.NavMsg.text = "Bugünkü hediyeni aldın · yarın yine gel"; Sfx.Play("ui_error", 0.5f); }
            m_NavMsgT = 3f;
        }

        // sıralama
        async void OpenBoard()
        {
            var u = m_Ui; m_Stage.Force(null, null); u.ShowOnly(u.Board);
            for (int i = 0; i < 11; i++) { u.BoardRank[i].text = u.BoardName[i].text = u.BoardLvl[i].text = u.BoardWins[i].text = u.BoardXp[i].text = ""; }
            u.BoardMsg.text = "Yükleniyor…"; u.BoardTotal.text = "";
            await Leaderboard.Submit(MyName());
            bool ok = await Leaderboard.Fetch();
            if (!u.Board.gameObject.activeSelf) return;
            RenderBoard(ok);
        }
        void RenderBoard(bool ok)
        {
            var u = m_Ui; var top = Leaderboard.Top;
            u.BoardMsg.text = !ok ? Leaderboard.Error : top.Count == 0 ? "Henüz kimse yok · ilk sen ol!" : "";
            u.BoardTotal.text = ok ? $"{Leaderboard.Total:N0} OYUNCU" : "";
            void Fill(int i, Leaderboard.Row r)
            {
                var col = r.Me ? Ui.Accent : Color.white;
                u.BoardRank[i].text = r.Rank <= 3 ? $"<color=#ffd440>{r.Rank}</color>" : r.Rank.ToString(); u.BoardRank[i].supportRichText = true;
                u.BoardName[i].text = r.Me ? r.Name + "  (SEN)" : r.Name; u.BoardName[i].color = col;
                u.BoardLvl[i].text = r.Lvl.ToString(); u.BoardWins[i].text = r.Wins.ToString(); u.BoardXp[i].text = r.Xp.ToString("N0");
                u.BoardRowBg[i].color = r.Me ? new Color(1f, 0.83f, 0.25f, 0.16f) : (i % 2 == 0 && i < 10 ? new Color(1, 1, 1, 0.045f) : new Color(1, 1, 1, 0));
            }
            for (int i = 0; i < 10; i++) if (i < top.Count) Fill(i, top[i]);
            if (Leaderboard.Mine is { } me) Fill(10, me);
            else if (ok) { u.BoardName[10].text = "Bir maç oyna, sıralamaya gir"; u.BoardName[10].color = Ui.Dim; }
        }

        // haftanın fırsatı
        void RenderOffer()
        {
            var u = m_Ui; int wk = Economy.WeeklyPack(Iap.Packs.Length); var left = Economy.WeeklyLeft();
            string tl = left.TotalDays >= 1 ? $"{(int)left.TotalDays}G {left.Hours}S" : $"{left.Hours}S {left.Minutes}D";
            for (int i = 0; i < u.PackTag.Length; i++)
            {
                u.PackTag[i].transform.parent.gameObject.SetActive(i == wk);
                if (i == wk) u.PackTag[i].text = $"HAFTANIN FIRSATI +%50 · {tl}";
            }
        }

        // AR'da dene: paketteki silahlarla drone savaşı
        void TryInAr()
        {
            m_Trial = true; m_TrialKit = m_Bundle; m_TrialGuns = BundleGuns[m_Bundle]; var skin = m_Bundle == 1 ? "gold" : "std";
            m_Stage.Showcase = false; m_Stage.Force(null, null);
            StartRange();
            m_W = m_TrialGuns[Mathf.Min(m_BundleSel, m_TrialGuns.Length - 1)]; m_Gun.Want(m_W); m_Gun.Swap = 1f;
            foreach (var g in m_TrialGuns) m_Gun.ApplySkin(g, skin);
            Banner("DENEME", 1.6f); Toast("Paketteki silahları dene · SİLAH tuşuyla değiştir", 3f);
        }

        void Banner(string t, float s) { m_Ui.Banner.text = t; m_BannerT = s; }
        void Toast(string t, float s = 1.4f) { m_Ui.Toast.text = t; m_ToastT = s; }
        void Feed(string t) { m_Feed.Insert(0, t); if (m_Feed.Count > 4) m_Feed.RemoveAt(4); m_Ui.Feed.text = string.Join("\n", m_Feed); }
        void HitMarker(bool head, bool kill)
        {
            m_HitT = 0.25f; m_Ui.HitMark.color = kill ? Ui.Red : head ? Ui.Accent : Color.white;
            m_Ui.HitMark.rectTransform.sizeDelta = Vector2.one * (kill ? 90 : head ? 75 : 60);
        }

        void OnApplicationPause(bool p)
        {
            if (m_Mode == Mode.Net) m_Net.Send("away", ("v", p));
            else if (p && m_Running && !m_Paused) SetPause(true);
        }
    }
}
