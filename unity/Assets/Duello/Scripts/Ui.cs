// Arayüz kodla kurulur (uGUI). Web sürümüyle aynı düzen: sade, büyük dokunma alanları, Türkçe.
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Duello
{
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Action Down, Up; public bool Held;
        public void OnPointerDown(PointerEventData e) { Held = true; Down?.Invoke(); }
        public void OnPointerUp(PointerEventData e) { if (!Held) return; Held = false; Up?.Invoke(); }
        public void OnPointerExit(PointerEventData e) { }
    }

    public class Ui
    {
        public static Font F;
        public static readonly Color DarkInk = new Color(0.16f, 0.09f, 0.0f);
        public static readonly Color Accent = new(1f, 0.83f, 0.25f), Red = new(1f, 0.25f, 0.2f), Dim = new(1, 1, 1, 0.55f), Panel = new(0, 0, 0, 0.55f);

        public RectTransform Root, Menu, Lobby, Hud, Pause, End, Settings, Shop, Store, AccountScr, Bundle;
        public Text BundleTitle, BundleSub, BundleCoin, BundleMsg; public Button BundleClose, BundleBuy; public Button[] BundleTiles = new Button[5];
        public RawImage[] BundleIcons = new RawImage[5]; public Image[] BundleSel = new Image[5], BundleSwatch = new Image[5]; public Text[] BundleTileTxt = new Text[5];
        public RawImage[][] KitIcons = new RawImage[2][]; public Text[] KitTitle = new Text[2];
        // oyun içi (Light Wars tarzı)
        public RectTransform EBar, AmmoSegs; public Text EName, ShieldTxt; public Image EFill, ETrail, ShieldFx, FoeShield; public Image[] Arcs = new Image[4]; public Button ShieldBtn;
        // sıralama
        public RectTransform Board; public Text BoardMsg, BoardTotal; public Button BoardBack; public Image[] BoardRowBg = new Image[11];
        public Text[] BoardRank = new Text[11], BoardName = new Text[11], BoardLvl = new Text[11], BoardWins = new Text[11], BoardXp = new Text[11];
        // üst menü çubuğu
        public RectTransform Nav; public Button[] NavTabs = new Button[4]; public Image NavLine; public Button GiftBtn; public Image GiftBadge; public Text NavMsg;
        // mağaza ve paket ekleri
        public Text[] PackTag; public Button BundlePrev, BundleNext, BundleTry; public Image[] BundleDots = new Image[2];
        public Text AccStatus, AccMsg, AccBtnLabel; public Button AccBtn, AccSignIn, AccOther, AccDelete, AccBack, AccPortal;
        // mağaza
        public Text GoldTxt, ShopGold, ShopName, ShopMsg, SkinTitle, StoreGold, StoreMsg; public Button ShopBtn, StoreBtn, ShopAction, ShopBack, BuyGoldBtn, StoreBack, RestoreBtn; public Button[] KitBtns, PackBtns; public Image[] StatBars; public Image[] ShopLocks = new Image[4]; public Text[] StatVals; public Button[] ShopGuns = new Button[4], ShopSkins; public Image[] ShopSwatch;
        // menü
        public InputField Name, Code; public Text MenuGun, MenuMsg, Profile; public Button Solo, Range, Create, Join, SetBtn; public Button[] Modes = new Button[3];
        // lobi
        public Text LobbyCode, LobbyPlayers, LobbyMsg; public Button Ready, Leave;
        // oyun
        public Text Ammo, WName, Score, Timer, Banner, Toast, HpText, ScanHint, NadeTxt, FlashTxt, Feed;
        public Image HpFill, Hurt, White, HitMark, Scope, Threat; public RectTransform Cross;
        public HoldButton Fire, Aim; public Button Reload, Swap, Nade, Flash, PauseBtn;
        // duraklat / bitiş / ayarlar
        public Button Resume, Quit, Again, EndMenu, SetBack, PauseSet; public Text EndTitle, EndMsg, EndStats; public Slider Volume; public Toggle Vibrate, Bodycam, Shadows, Occl; public Text SetInfo; public Button PrivacyBtn, SupportBtn, SetRestoreBtn;

        public static Ui Build(Transform parent)
        {
            F = Skin.Font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var u = new Ui();
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem"); es.transform.SetParent(parent, false);
                es.AddComponent<EventSystem>(); es.AddComponent<InputSystemUIInputModule>();
            }
            var cgo = new GameObject("UI"); cgo.transform.SetParent(parent, false);
            var canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var sc = cgo.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1080, 1920); sc.matchWidthOrHeight = 0.5f;
            cgo.AddComponent<GraphicRaycaster>();
            u.Root = cgo.GetComponent<RectTransform>();
            var safe = Rect("Safe", u.Root); Stretch(safe); safe.gameObject.AddComponent<SafeArea>();

            u.BuildHud(safe); u.BuildMenu(safe); u.BuildLobby(safe); u.BuildPause(safe); u.BuildEnd(safe); u.BuildSettings(safe); u.BuildShop(safe); u.BuildStore(safe); u.BuildBundle(safe); u.BuildAccount(safe); u.BuildBoard(safe); u.BuildNav(safe);
            // hasar kırmızısı ve flaş beyazı güvenli alana değil tüm ekrana yayılır (çentik kenarları dahil)
            var fx = Rect("ScreenFx", u.Root); Stretch(fx); fx.SetSiblingIndex(0);
            u.Hurt.transform.SetParent(fx, false); u.White.transform.SetParent(fx, false);
            foreach (var scr in new[] { u.Settings, u.Pause, u.End, u.Lobby, u.Store, u.AccountScr, u.Board }) Skin.Grid(scr, 0.9f);
            cgo.AddComponent<Orient>();
            return u;
        }

        // ---------- yardımcılar ----------
        public static RectTransform Rect(string n, Transform p) { var g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(p, false); return (RectTransform)g.transform; }
        public static void Stretch(RectTransform r, float l = 0, float b = 0, float rr = 0, float t = 0) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-rr, -t); }
        public static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = size;
            var d = r.GetComponent<Dual>() ?? r.gameObject.AddComponent<Dual>();
            d.PA = anchor; d.PPos = pos; d.PSize = size;
            if (!d.HasL) { d.LA = anchor; d.LPos = pos; d.LSize = size; }
        }

        /// <summary>Yatay tutuşta bu öğenin yeri (verilmezse dikeydeki yeri kullanılır).</summary>
        public static void Land(Component c, Vector2 anchor, Vector2 pos, Vector2? size = null)
        {
            var r = (RectTransform)c.transform;
            var d = r.GetComponent<Dual>() ?? r.gameObject.AddComponent<Dual>();
            d.HasL = true; d.LA = anchor; d.LPos = pos; d.LSize = size ?? d.PSize;
        }

        public static Image Img(string n, Transform p, Color c, Sprite s = null)
        {
            var r = Rect(n, p); var i = r.gameObject.AddComponent<Image>(); i.color = c; i.sprite = s; i.raycastTarget = false; return i;
        }

        public static Text Txt(string n, Transform p, string s, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter, FontStyle st = FontStyle.Bold)
        {
            var r = Rect(n, p); var t = r.gameObject.AddComponent<Text>(); t.font = F; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.fontStyle = st;
            t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
        }

        public static Button Btn(string label, Transform p, Vector2 anchor, Vector2 pos, Vector2 size, bool primary = false, int font = 38)
        {
            var r = Rect("Btn " + label, p); Place(r, anchor, pos, size);
            var img = r.gameObject.AddComponent<Image>(); img.sprite = Round; img.type = Image.Type.Sliced; img.color = primary ? Color.white : new Color(1, 1, 1, 0.08f);
            bool skinned = Skin.Get("btn_dark") != null;
            if (skinned) Skin.Set(img, primary ? "btn_gold" : "btn_dark");
            else { var o = r.gameObject.AddComponent<Outline>(); o.effectColor = new Color(1, 1, 1, primary ? 0 : 0.5f); o.effectDistance = new Vector2(2, -2); }
            var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img;
            var cb = b.colors; cb.pressedColor = new Color(0.75f, 0.85f, 1f); cb.highlightedColor = Color.white; cb.disabledColor = new Color(0.55f, 0.55f, 0.6f, 0.6f); b.colors = cb;
            var t = Txt("Label", r, label, font, primary ? DarkInk : Color.white); Stretch((RectTransform)t.transform, 12, 0, 12, 0);
            b.onClick.AddListener(() => Sfx.Play(label == "GERİ" ? "ui_back" : "ui_click", 0.55f));
            return b;
        }

        public static HoldButton Round2(string label, Transform p, Vector2 anchor, Vector2 pos, float d, out Text t)
        {
            var r = Rect("Hold " + label, p); Place(r, anchor, pos, new Vector2(d, d));
            var img = r.gameObject.AddComponent<Image>(); img.sprite = Circle; img.color = new Color(1, 1, 1, 0.12f);
            var o = r.gameObject.AddComponent<Outline>(); o.effectColor = new Color(1, 1, 1, 0.6f); o.effectDistance = new Vector2(2, -2);
            t = Txt("Label", r, label, Mathf.RoundToInt(d * 0.2f), Color.white); Stretch((RectTransform)t.transform);
            return r.gameObject.AddComponent<HoldButton>();
        }

        public static Button RoundBtn(string label, Transform p, Vector2 anchor, Vector2 pos, float d, out Text t)
        {
            var r = Rect("Btn " + label, p); Place(r, anchor, pos, new Vector2(d, d));
            var img = r.gameObject.AddComponent<Image>(); img.sprite = Circle; img.color = new Color(1, 1, 1, 0.12f);
            var o = r.gameObject.AddComponent<Outline>(); o.effectColor = new Color(1, 1, 1, 0.6f); o.effectDistance = new Vector2(2, -2);
            var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img;
            t = Txt("Label", r, label, Mathf.RoundToInt(d * 0.22f), Color.white); Stretch((RectTransform)t.transform);
            return b;
        }

        public static InputField Field(string placeholder, Transform p, Vector2 anchor, Vector2 pos, Vector2 size, int limit)
        {
            var r = Rect("Field", p); Place(r, anchor, pos, size);
            var img = r.gameObject.AddComponent<Image>(); img.sprite = Round; img.type = Image.Type.Sliced; img.color = new Color(1, 1, 1, 0.1f);
            Skin.Set(img, "card");
            var f = r.gameObject.AddComponent<InputField>();
            var t = Txt("Text", r, "", 38, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal); Stretch((RectTransform)t.transform, 20, 0, 20, 0); t.raycastTarget = false;
            var ph = Txt("Placeholder", r, placeholder, 38, Dim, TextAnchor.MiddleCenter, FontStyle.Normal); Stretch((RectTransform)ph.transform, 20, 0, 20, 0);
            f.textComponent = t; f.placeholder = ph; f.characterLimit = limit; f.targetGraphic = img;
            return f;
        }

        static Sprite s_Round, s_Circle, s_Radial, s_Ring;
        public static Sprite Round => s_Round ? s_Round : (s_Round = MakeRound(64, 22));
        public static Sprite Circle => s_Circle ? s_Circle : (s_Circle = MakeRound(128, 64));
        static Sprite MakeRound(int n, int rad)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, rad, n - rad), cy = Mathf.Clamp(y + 0.5f, rad, n - rad);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(rad - d + 0.5f)));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(rad, rad, rad, rad));
        }
        /// <summary>Kenarlardan içe doğru solan doku (hasar kızarıklığı, flaş).</summary>
        public static Sprite Radial => s_Radial ? s_Radial : (s_Radial = MakeRadial());
        static Sprite MakeRadial()
        {
            const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x - N / 2f) / (N / 2f), dy = (y - N / 2f) / (N / 2f);
                float r = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) * 0.6f + Mathf.Sqrt(dx * dx + dy * dy) * 0.4f;
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Lerp(0.28f, 1f, Mathf.SmoothStep(0, 1, (r - 0.25f) / 0.75f))));   // tüm ekran kızarır, kenarlar koyu
            }
            tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
        }
        public static Sprite Ring => s_Ring ? s_Ring : (s_Ring = MakeRing());
        static Sprite MakeRing()
        {
            const int N = 256; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                tex.SetPixel(x, y, new Color(0, 0, 0, d < 0.92f ? 0 : 1));
            }
            tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
        }

        // ---------- ekranlar ----------
        void BuildMenu(RectTransform root)
        {
            Menu = Rect("Menu", root); Stretch(Menu);
            // arkada 3B menü sahnesi görünsün: yatayda sağa, dikeyde aşağı doğru koyulaşan perde
            var bg = Img("bg", Menu, Color.white); Stretch(bg.rectTransform); bg.raycastTarget = true; bg.gameObject.AddComponent<MenuShade>();
            var C = new Vector2(0.5f, 0.5f);
            var title = Txt("Title", Menu, "D Ü E L L O", 110, Color.white); Place(title.rectTransform, C, new Vector2(0, 700), new Vector2(1000, 140));
            var sub = Txt("Sub", Menu, "AR LAZER SAVAŞI", 34, Dim); Place(sub.rectTransform, C, new Vector2(0, 610), new Vector2(1000, 50));
            var how = Txt("How", Menu, "Telefonu kaldır, kamerayı rakibine çevir ve ateş et. Kafa en çok, kol ve bacak en az hasarı verir.", 32, new Color(1, 1, 1, 0.8f), TextAnchor.MiddleCenter, FontStyle.Normal);
            Place(how.rectTransform, C, new Vector2(0, 520), new Vector2(900, 100));
            Profile = Txt("Profile", Menu, "", 30, Accent); Place(Profile.rectTransform, C, new Vector2(0, 440), new Vector2(1000, 50));
            Name = Field("Adın", Menu, C, new Vector2(-130, 330), new Vector2(560, 110), 14);
            SetBtn = Btn("AYARLAR", Menu, C, new Vector2(330, 330), new Vector2(280, 110));
            Solo = Btn("ANTRENMAN (BOT)", Menu, C, new Vector2(0, 180), new Vector2(760, 130), true, 42);
            Range = Btn("DRONE SAVAŞI", Menu, C, new Vector2(0, 30), new Vector2(760, 120));
            string[] mn = { "SÜRELİ 3 DK", "TEK CAN", "SAKLAMBAÇ" };
            for (int i = 0; i < 3; i++) Modes[i] = Btn(mn[i], Menu, C, new Vector2(-260 + i * 260, -120), new Vector2(250, 90), i == 0, 28);
            Create = Btn("ODA KUR", Menu, C, new Vector2(-300, -250), new Vector2(300, 110));
            Code = Field("KOD", Menu, C, new Vector2(0, -250), new Vector2(260, 110), 4);
            Code.contentType = InputField.ContentType.IntegerNumber;
            Join = Btn("KATIL", Menu, C, new Vector2(300, -250), new Vector2(300, 110));
            MenuMsg = Txt("Msg", Menu, "", 32, Red); Place(MenuMsg.rectTransform, C, new Vector2(0, -370), new Vector2(950, 90));
            var cr = Txt("Credits", Menu, "Kamera görüntüsü telefondan çıkmaz, her şey cihazda işlenir.\nModeller (CC BY 4.0): Cransh · M37_R, DjMaesen, MaximDedyuchev (AWP) · joopjp67 · Tiago Lopes · LeroyCake · Sesler CC0", 22, new Color(1, 1, 1, 0.4f), TextAnchor.MiddleCenter, FontStyle.Normal);
            Place(cr.rectTransform, C, new Vector2(0, -560), new Vector2(950, 120));

            // silahın adı (sahnenin önünde) ve geliştirici imzası
            MenuGun = Txt("Gun", Menu, "", 40, Color.white, TextAnchor.LowerLeft); MenuGun.supportRichText = true;
            MenuGun.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
            Place(MenuGun.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -230), new Vector2(900, 120)); MenuGun.alignment = TextAnchor.MiddleCenter;
            var credit = Txt("Credit", Menu, "© 2026 · Geliştirici <b>YALDUZ Web</b>", 24, new Color(1, 1, 1, 0.75f), TextAnchor.MiddleRight, FontStyle.Normal); credit.supportRichText = true;
            Place(credit.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(900, 40)); credit.alignment = TextAnchor.MiddleCenter;
            // dikey: üstte sahne görünsün diye menü aşağı kayar
            // uzun telefonlarda boşluk üstte kalsın: menü bloğu alt kenara yaslı
            foreach (Transform ch in Menu) if (ch.TryGetComponent<Dual>(out var d) && ch != MenuGun.transform && ch != credit.transform && d.PA == C) { d.PPos.y += 960 - 220; d.PA = new Vector2(0.5f, 0); }

            // yatay: solda 3B sahne, sağda başlık ve tuşlar
            const float RX = 450;
            Land(title, C, new Vector2(RX, 362), new Vector2(820, 110));
            Land(sub, C, new Vector2(RX, 300), new Vector2(820, 44));
            Land(how, C, new Vector2(5000, 0), new Vector2(10, 10));
            Land(Profile, C, new Vector2(RX, 255), new Vector2(820, 44));
            Land(Name, C, new Vector2(RX - 140, 180), new Vector2(520, 90));
            Land(SetBtn, C, new Vector2(RX + 270, 180), new Vector2(260, 90));
            Land(Solo, C, new Vector2(RX, 72), new Vector2(800, 106));
            Land(Range, C, new Vector2(RX, -38), new Vector2(800, 96));
            for (int i = 0; i < 3; i++) Land(Modes[i], C, new Vector2(RX - 270 + i * 270, -140), new Vector2(260, 82));
            Land(Create, C, new Vector2(RX - 270, -238), new Vector2(260, 90));
            Land(Code, C, new Vector2(RX, -238), new Vector2(240, 90));
            Land(Join, C, new Vector2(RX + 270, -238), new Vector2(260, 90));
            Land(MenuMsg, C, new Vector2(RX, -318), new Vector2(800, 60));
            Land(cr, C, new Vector2(RX, -400), new Vector2(820, 84));
            Land(MenuGun, new Vector2(0, 0), new Vector2(300, 130), new Vector2(520, 120));
            Land(credit, new Vector2(1, 0), new Vector2(-270, 30), new Vector2(520, 40));

            // mağaza tuşu ve altın
            ShopBtn = Btn("CEPHANELİK", Menu, new Vector2(0, 1), new Vector2(170, -80), new Vector2(290, 90), false, 30);
            Skin.Icon((RectTransform)ShopBtn.transform, "ic_target", 46, 22);
            StoreBtn = Btn("MAĞAZA", Menu, new Vector2(0, 1), new Vector2(470, -80), new Vector2(270, 90), false, 30);
            if (Skin.Get("btn_gold") != null) Skin.Set(StoreBtn, "btn_gold", DarkInk);
            else { StoreBtn.GetComponent<Image>().color = new Color(1f, 0.83f, 0.25f, 0.9f); StoreBtn.GetComponentInChildren<Text>().color = Color.black; }
            Skin.Icon((RectTransform)StoreBtn.transform, "ic_shoppingCart", 44, 22, true, DarkInk);
            Land(StoreBtn, new Vector2(0, 1), new Vector2(450, -70), new Vector2(250, 85));
            GoldTxt = Txt("Gold", Menu, "", 34, Accent, TextAnchor.MiddleRight); Place(GoldTxt.rectTransform, new Vector2(1, 1), new Vector2(-170, -80), new Vector2(300, 60));
            GoldTxt.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
            Land(ShopBtn, new Vector2(0, 1), new Vector2(170, -70), new Vector2(290, 85));
            Land(GoldTxt, new Vector2(0, 1), new Vector2(740, -70), new Vector2(300, 60));
            GoldTxt.alignment = TextAnchor.MiddleLeft;
            CoinBadge(GoldTxt);
            // hesap / giriş tuşu: ikon + altında "GİRİŞ" yazısı (giriş yapılmamışsa altın renkte, dikkat çeksin)
            AccBtn = Btn("GİRİŞ", Menu, new Vector2(1, 1), new Vector2(-80, -80), new Vector2(120, 100), true, 22);
            AccBtnLabel = AccBtn.GetComponentInChildren<Text>();
            var alr = AccBtnLabel.rectTransform; alr.anchorMin = new Vector2(0, 0); alr.anchorMax = new Vector2(1, 0.45f); alr.offsetMin = new Vector2(6, 6); alr.offsetMax = new Vector2(-6, 0);
            var ai = Skin.Icon((RectTransform)AccBtn.transform, "ic_singleplayer", 40, 0, false, DarkInk);
            if (ai) { var air = ai.rectTransform; air.anchorMin = air.anchorMax = new Vector2(0.5f, 0.68f); air.pivot = new Vector2(0.5f, 0.5f); air.anchoredPosition = Vector2.zero; }
            Land(AccBtn, new Vector2(1, 1), new Vector2(-75, -70), new Vector2(120, 95));
            ((RectTransform)GoldTxt.transform).GetComponent<Dual>().PPos = new Vector2(-255, -80);
            Skin.Icon((RectTransform)SetBtn.transform, "ic_gear", 46, 20);
            Skin.Icon((RectTransform)Solo.transform, "ic_singleplayer", 60, 40, false, DarkInk);
            Skin.Icon((RectTransform)Range.transform, "ic_target", 56, 40, false);
            Skin.Icon((RectTransform)Create.transform, "ic_multiplayer", 46, 20);
        }

        /// <summary>Altın yazısının soluna sikke ikonu (yazı sağa ya da sola hizalı olabilir).</summary>
        static void CoinBadge(Text t)
        {
            var s = Skin.Get("ic_coin"); if (s == null) return;
            var r = new GameObject("Coin", typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(t.transform, false); r.sizeDelta = new Vector2(t.fontSize * 1.25f, t.fontSize * 1.25f);
            var img = r.gameObject.AddComponent<Image>(); img.sprite = s; img.raycastTarget = false;
            t.gameObject.AddComponent<CoinFollow>().Coin = r;
        }

        // ---------- CEPHANELİK: silahlar (kilit / satın al / seç), özellikler ve kaplamalar ----------
        void BuildShop(RectTransform root)
        {
            Shop = Rect("Shop", root); Stretch(Shop);
            var bg = Img("bg", Shop, Color.white); Stretch(bg.rectTransform); bg.raycastTarget = true; bg.gameObject.AddComponent<MenuShade>();
            var C = new Vector2(0.5f, 0.5f);
            var t = Txt("T", Shop, "CEPHANELİK", 60, Color.white); Place(t.rectTransform, C, new Vector2(-230, 150), new Vector2(560, 90));
            ShopGold = Txt("Gold", Shop, "", 34, Accent, TextAnchor.MiddleRight); Place(ShopGold.rectTransform, C, new Vector2(170, 150), new Vector2(300, 60));
            BuyGoldBtn = Btn("+", Shop, C, new Vector2(385, 150), new Vector2(90, 80), false, 50);
            if (Skin.Get("btn_gold") != null) Skin.Set(BuyGoldBtn, "btn_gold", DarkInk);
            else { BuyGoldBtn.GetComponent<Image>().color = new Color(1f, 0.83f, 0.25f, 0.95f); BuyGoldBtn.GetComponentInChildren<Text>().color = Color.black; }
            CoinBadge(ShopGold);
            // silah kartları
            for (int i = 0; i < 4; i++)
            {
                var b = Btn("", Shop, C, new Vector2(-375 + i * 250, 40), new Vector2(240, 120), false, 26); ShopGuns[i] = b;
                var lk = Skin.Icon((RectTransform)b.transform, "ic_locked", 30, 0, false, new Color(1f, 0.83f, 0.3f));
                if (lk) { var lr2 = lk.rectTransform; lr2.anchorMin = lr2.anchorMax = new Vector2(1, 1); lr2.pivot = new Vector2(1, 1); lr2.anchoredPosition = new Vector2(-12, -10); }
                ShopLocks[i] = lk;
                var lab = b.GetComponentInChildren<Text>(); lab.supportRichText = true; lab.lineSpacing = 0.9f;
            }
            // özellik çubukları
            string[] sl = { "HASAR", "ATIŞ HIZI", "ŞARJÖR", "DOLUM", "İSABET" };
            StatBars = new Image[sl.Length]; StatVals = new Text[sl.Length];
            var statRoot = Rect("Stats", Shop); Place(statRoot, C, new Vector2(0, -175), new Vector2(980, 250));
            var statPanel = Img("Panel", statRoot, Color.white); Skin.Set(statPanel, "panel"); var sp = statPanel.rectTransform; sp.anchorMin = Vector2.zero; sp.anchorMax = Vector2.one; sp.offsetMin = new Vector2(-30, -22); sp.offsetMax = new Vector2(30, 22);
            if (statPanel.sprite == null) statPanel.color = Color.clear;
            for (int i = 0; i < sl.Length; i++)
            {
                float y = 100 - i * 50;
                var l = Txt("L", statRoot, sl[i], 24, Dim, TextAnchor.MiddleLeft); Place(l.rectTransform, C, new Vector2(-370, y), new Vector2(220, 40));
                var back = Img("bar", statRoot, new Color(1, 1, 1, 0.12f)); Place(back.rectTransform, C, new Vector2(40, y), new Vector2(560, 16)); Skin.Set(back, "bar_bg");
                var fill = Img("fill", back.transform, new Color(0.35f, 0.85f, 1f)); Skin.Set(fill, "bar_fill"); var fr = fill.rectTransform; fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(0.5f, 1); fr.offsetMin = fr.offsetMax = Vector2.zero;
                StatBars[i] = fill;
                StatVals[i] = Txt("V", statRoot, "", 26, Color.white, TextAnchor.MiddleRight); Place(StatVals[i].rectTransform, C, new Vector2(400, y), new Vector2(180, 40));
            }
            // kaplamalar
            SkinTitle = Txt("SkinT", Shop, "KAPLAMALAR", 26, Dim, TextAnchor.MiddleLeft); Place(SkinTitle.rectTransform, C, new Vector2(-280, -335), new Vector2(420, 40));
            int n = Economy.Skins.Length; ShopSkins = new Button[n]; ShopSwatch = new Image[n];
            for (int i = 0; i < n; i++)
            {
                float x = -420 + i * 140;
                var b = Btn("", Shop, C, new Vector2(x, -430), new Vector2(130, 140), false, 18); ShopSkins[i] = b;
                var sw = Img("Swatch", b.transform, Color.white, Round); sw.type = Image.Type.Sliced;
                var sr = sw.rectTransform; sr.anchorMin = new Vector2(0, 0.45f); sr.anchorMax = new Vector2(1, 1); sr.offsetMin = new Vector2(10, 0); sr.offsetMax = new Vector2(-10, -10);
                ShopSwatch[i] = sw;
                var lab = b.GetComponentInChildren<Text>(); var lr = lab.rectTransform; lr.anchorMin = Vector2.zero; lr.anchorMax = new Vector2(1, 0.45f); lr.offsetMin = new Vector2(3, 2); lr.offsetMax = new Vector2(-3, 0);
                lab.supportRichText = true; lab.lineSpacing = 0.85f; lab.resizeTextForBestFit = true; lab.resizeTextMinSize = 12; lab.resizeTextMaxSize = 18;
            }
            ShopName = Txt("Name", Shop, "", 34, Color.white); Place(ShopName.rectTransform, C, new Vector2(0, -545), new Vector2(980, 50));
            ShopName.supportRichText = true;
            ShopAction = Btn("SEÇ", Shop, C, new Vector2(150, -650), new Vector2(560, 120), true, 38);
            ShopAction.GetComponentInChildren<Text>().supportRichText = true;
            ShopBack = Btn("GERİ", Shop, C, new Vector2(-310, -650), new Vector2(280, 120));
            ShopMsg = Txt("Msg", Shop, "", 26, Red); Place(ShopMsg.rectTransform, C, new Vector2(0, -750), new Vector2(980, 50));

            const float RX = 450;
            Land(t, C, new Vector2(RX - 200, 440), new Vector2(520, 90));
            Land(ShopGold, C, new Vector2(RX + 200, 440), new Vector2(260, 60));
            Land(BuyGoldBtn, C, new Vector2(RX + 380, 440), new Vector2(80, 72));
            for (int i = 0; i < 4; i++) Land(ShopGuns[i], C, new Vector2(RX - 309 + i * 206, 320), new Vector2(196, 110));
            Land(statRoot, C, new Vector2(RX - 10, 120), new Vector2(980, 250));
            statRoot.localScale = Vector3.one; // dikeyde ve yatayda aynı boy
            Land(SkinTitle, C, new Vector2(RX - 180, -40), new Vector2(420, 40));
            for (int i = 0; i < n; i++) Land(ShopSkins[i], C, new Vector2(RX - 345 + i * 115, -125), new Vector2(108, 125));
            Land(ShopName, new Vector2(0, 0), new Vector2(330, 130), new Vector2(620, 50));
            Land(ShopAction, C, new Vector2(RX + 120, -290), new Vector2(560, 110));
            Land(ShopBack, C, new Vector2(RX - 330, -290), new Vector2(240, 110));
            Land(ShopMsg, new Vector2(0, 0), new Vector2(330, 75), new Vector2(620, 44));
        }

        // ---------- MAĞAZA: altın paketleri ve silah paketleri ----------
        static readonly string[] PackIcons = { "ic_coin", "ic_coins2", "ic_coins3", "ic_coins4", "ic_chest" };
        void BuildStore(RectTransform root)
        {
            Store = Rect("Store", root); Stretch(Store);
            var bg = Img("bg", Store, new Color(0.03f, 0.05f, 0.1f, 1f)); Stretch(bg.rectTransform); bg.raycastTarget = true;
            var glow = Img("glow", Store, new Color(0.15f, 0.3f, 0.75f, 0.35f)); var gr = glow.rectTransform; gr.anchorMin = new Vector2(0, 0.55f); gr.anchorMax = Vector2.one; gr.offsetMin = gr.offsetMax = Vector2.zero;
            var C = new Vector2(0.5f, 0.5f);
            var t = Txt("T", Store, "MAĞAZA", 64, Color.white); Place(t.rectTransform, C, new Vector2(-190, 760), new Vector2(460, 90));
            StoreGold = Txt("Gold", Store, "", 36, Accent, TextAnchor.MiddleRight); CoinBadge(StoreGold); Place(StoreGold.rectTransform, C, new Vector2(220, 760), new Vector2(380, 60));
            var kt = Txt("KT", Store, "SİLAH PAKETLERİ", 28, Dim, TextAnchor.MiddleLeft); Place(kt.rectTransform, C, new Vector2(-190, 660), new Vector2(460, 40));
            KitBtns = new Button[2];
            for (int i = 0; i < 2; i++)
            {
                var b = Btn("", Store, C, new Vector2(0, 545 - i * 215), new Vector2(860, 195), i == 1, 30); KitBtns[i] = b;
                var lab = b.GetComponentInChildren<Text>(); lab.supportRichText = true; lab.lineSpacing = 0.95f; lab.alignment = TextAnchor.MiddleLeft;
                var lr = (RectTransform)lab.transform; lr.offsetMin = new Vector2(34, 0); lr.offsetMax = new Vector2(-470, 0);
                if (Skin.Get("btn_blue") != null) Skin.Set(b, i == 1 ? "btn_gold" : "btn_blue", i == 1 ? DarkInk : Color.white);
                else if (i == 1) { b.GetComponent<Image>().color = new Color(1f, 0.78f, 0.25f); lab.color = Color.black; }
                else b.GetComponent<Image>().color = new Color(0.16f, 0.3f, 0.6f, 0.95f);
                // içerikteki silahların resimleri (sağda, üst üste binerek)
                int n = i == 1 ? 3 : 2; KitIcons[i] = new RawImage[n];
                for (int j = 0; j < n; j++)
                {
                    var ir = Rect("Gun" + j, b.transform); ir.anchorMin = ir.anchorMax = new Vector2(1, 0.5f); ir.pivot = new Vector2(1, 0.5f);
                    ir.sizeDelta = new Vector2(230, 108); ir.anchoredPosition = new Vector2(-22 - (n - 1 - j) * 140, (j % 2 == 0 ? 14 : -18));
                    var ri = ir.gameObject.AddComponent<RawImage>(); ri.raycastTarget = false; ri.color = new Color(1, 1, 1, 0); KitIcons[i][j] = ri;
                }
                var tag = Txt("Tag", b.transform, "İNCELE ›", 20, i == 1 ? DarkInk : new Color(1, 1, 1, 0.8f), TextAnchor.LowerRight);
                var tr = tag.rectTransform; tr.anchorMin = tr.anchorMax = new Vector2(1, 0); tr.pivot = new Vector2(1, 0); tr.anchoredPosition = new Vector2(-24, 12); tr.sizeDelta = new Vector2(200, 30);
            }
            var pt = Txt("PT", Store, "ALTIN", 28, Dim, TextAnchor.MiddleLeft); Place(pt.rectTransform, C, new Vector2(-190, 210), new Vector2(460, 40));
            PackBtns = new Button[Iap.Packs.Length];
            for (int i = 0; i < PackBtns.Length; i++)
            {
                int col = i % 2, row = i / 2; float x = PackBtns.Length % 2 == 1 && i == PackBtns.Length - 1 ? 0 : (col == 0 ? -218 : 218);
                var b = Btn("", Store, C, new Vector2(x, 105 - row * 175), new Vector2(i == PackBtns.Length - 1 && PackBtns.Length % 2 == 1 ? 860 : 424, 160), false, 30); PackBtns[i] = b;
                b.GetComponent<Image>().color = new Color(0.13f, 0.2f, 0.36f, 0.95f);
                if (Skin.Get("card") != null) { Skin.Set(b.GetComponent<Image>(), i == PackBtns.Length - 1 ? "card_gold" : "card"); Skin.Icon((RectTransform)b.transform, PackIcons[Mathf.Min(i, PackIcons.Length - 1)], 104, 18); }
                var lab = b.GetComponentInChildren<Text>(); lab.supportRichText = true; lab.lineSpacing = 0.95f;
            }
            PackTag = new Text[PackBtns.Length];
            for (int i = 0; i < PackBtns.Length; i++)
            {
                var tg = Img("Tag", PackBtns[i].transform, new Color(0.9f, 0.2f, 0.25f, 1f), Round); tg.type = Image.Type.Sliced;
                var tr = tg.rectTransform; tr.anchorMin = tr.anchorMax = new Vector2(1, 1); tr.pivot = new Vector2(1, 0.5f); tr.anchoredPosition = new Vector2(-14, 0); tr.sizeDelta = new Vector2(300, 34);
                PackTag[i] = Txt("T", tg.transform, "", 18, Color.white); Stretch(PackTag[i].rectTransform, 8, 0, 8, 0); tg.gameObject.SetActive(false);
            }
            RestoreBtn = Btn("SATIN ALIMLARI GERİ YÜKLE", Store, C, new Vector2(0, -470), new Vector2(860, 90), false, 26);
            StoreBack = Btn("GERİ", Store, C, new Vector2(0, -590), new Vector2(500, 120), true);
            StoreMsg = Txt("Msg", Store, "", 28, Accent); Place(StoreMsg.rectTransform, C, new Vector2(0, -700), new Vector2(860, 50));
            var legal = Txt("Legal", Store, "Satın alımlar Apple / Google hesabından ödenir. Altın ve silahlar bu cihazda saklanır.", 20, Dim, TextAnchor.MiddleCenter, FontStyle.Normal); Place(legal.rectTransform, C, new Vector2(0, -785), new Vector2(860, 70));

            Land(t, C, new Vector2(-640, 450), new Vector2(500, 90));
            Land(StoreGold, C, new Vector2(620, 450), new Vector2(400, 60));
            Land(kt, C, new Vector2(-640, 365), new Vector2(500, 40));
            for (int i = 0; i < 2; i++) Land(KitBtns[i], C, new Vector2(-460, 240 - i * 220), new Vector2(880, 200));
            Land(pt, C, new Vector2(180, 365), new Vector2(500, 40));
            for (int i = 0; i < PackBtns.Length; i++)
            {
                int col = i % 2, row = i / 2; bool last = i == PackBtns.Length - 1 && PackBtns.Length % 2 == 1;
                Land(PackBtns[i], C, new Vector2(last ? 460 : (col == 0 ? 245 : 675), 270 - row * 165), new Vector2(last ? 860 : 420, 150));
            }
            Land(RestoreBtn, C, new Vector2(-460, -230), new Vector2(880, 90));
            Land(StoreBack, C, new Vector2(460, -350), new Vector2(420, 110));
            Land(StoreMsg, C, new Vector2(-460, -330), new Vector2(880, 44));
            Land(legal, C, new Vector2(0, -470), new Vector2(1700, 40));
        }

        void BuildLobby(RectTransform root)
        {
            Lobby = Rect("Lobby", root); Stretch(Lobby);
            var bg = Img("bg", Lobby, new Color(0.03f, 0.03f, 0.04f, 0.94f)); Stretch(bg.rectTransform); bg.raycastTarget = true;
            var C = new Vector2(0.5f, 0.5f);
            var l = Txt("L", Lobby, "ODA KODU", 34, Dim); Place(l.rectTransform, C, new Vector2(0, 520), new Vector2(800, 50));
            LobbyCode = Txt("Code", Lobby, "----", 170, Accent); Place(LobbyCode.rectTransform, C, new Vector2(0, 390), new Vector2(900, 200));
            LobbyPlayers = Txt("Players", Lobby, "", 40, Color.white); Place(LobbyPlayers.rectTransform, C, new Vector2(0, 170), new Vector2(900, 200));
            LobbyMsg = Txt("Msg", Lobby, "Arkadaşın bu kodla katılsın.", 32, Dim, TextAnchor.MiddleCenter, FontStyle.Normal); Place(LobbyMsg.rectTransform, C, new Vector2(0, 20), new Vector2(900, 80));
            Ready = Btn("HAZIRIM", Lobby, C, new Vector2(0, -130), new Vector2(700, 130), true, 44);
            Leave = Btn("ODADAN ÇIK", Lobby, C, new Vector2(0, -290), new Vector2(500, 100));

            Land(l, C, new Vector2(-440, 200));
            Land(LobbyCode, C, new Vector2(-440, 60));
            Land(LobbyMsg, C, new Vector2(-440, -100), new Vector2(800, 80));
            Land(LobbyPlayers, C, new Vector2(440, 150), new Vector2(800, 200));
            Land(Ready, C, new Vector2(440, -40), new Vector2(640, 125));
            Land(Leave, C, new Vector2(440, -190), new Vector2(480, 100));
        }

        void BuildHud(RectTransform root)
        {
            Hud = Rect("Hud", root); Stretch(Hud);
            Hurt = Img("Hurt", Hud, new Color(0.85f, 0, 0, 0), Radial); Stretch(Hurt.rectTransform);
            White = Img("White", Hud, new Color(1, 1, 1, 0)); Stretch(White.rectTransform);
            Scope = Img("Scope", Hud, new Color(1, 1, 1, 0), Ring); Place(Scope.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2400, 2400));
            Scope.preserveAspect = true;
            var C = new Vector2(0.5f, 0.5f);
            Cross = Rect("Cross", Hud); Place(Cross, C, Vector2.zero, new Vector2(80, 80));
            for (int i = 0; i < 4; i++)
            {
                var b = Img("bar", Cross, Color.white); var rt = b.rectTransform;
                var v = i < 2; rt.sizeDelta = v ? new Vector2(5, 22) : new Vector2(22, 5);
                rt.anchoredPosition = i == 0 ? new Vector2(0, 26) : i == 1 ? new Vector2(0, -26) : i == 2 ? new Vector2(26, 0) : new Vector2(-26, 0);
                b.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            }
            var dot = Img("dot", Cross, Color.white); dot.rectTransform.sizeDelta = new Vector2(6, 6);
            HitMark = Img("Hit", Hud, new Color(1, 1, 1, 0)); Place(HitMark.rectTransform, C, Vector2.zero, new Vector2(70, 70));
            HitMark.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            HitMark.sprite = null;
            Threat = Img("Threat", Hud, new Color(1, 0.2f, 0.15f, 0)); Place(Threat.rectTransform, C, Vector2.zero, new Vector2(18, 140));

            // üst bilgi
            var top = new Vector2(0.5f, 1f);
            PauseBtn = Btn("II", Hud, new Vector2(0, 1), new Vector2(80, -80), new Vector2(110, 110), false, 40);
            Score = Txt("Score", Hud, "", 34, Color.white); Place(Score.rectTransform, top, new Vector2(0, -70), new Vector2(700, 60));
            Timer = Txt("Timer", Hud, "", 40, Accent); Place(Timer.rectTransform, top, new Vector2(0, -125), new Vector2(400, 60));
            Feed = Txt("Feed", Hud, "", 28, Color.white, TextAnchor.UpperRight); Place(Feed.rectTransform, new Vector2(1, 1), new Vector2(-260, -110), new Vector2(480, 200));
            Banner = Txt("Banner", Hud, "", 84, Color.white); Place(Banner.rectTransform, C, new Vector2(0, 330), new Vector2(1000, 140));
            Banner.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            Toast = Txt("Toast", Hud, "", 34, Accent); Place(Toast.rectTransform, C, new Vector2(0, 220), new Vector2(1000, 60));
            Toast.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            ScanHint = Txt("Scan", Hud, "Telefonu yavaşça gezdir, zemini tarıyorum…", 32, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal); Place(ScanHint.rectTransform, C, new Vector2(0, -260), new Vector2(900, 60));

            // can (solda dikey)
            var hpBg = Img("HpBg", Hud, new Color(1, 1, 1, 0.22f)); Place(hpBg.rectTransform, new Vector2(0, 0.5f), new Vector2(40, 60), new Vector2(12, 560));
            HpFill = Img("Hp", hpBg.rectTransform, Color.white); var hr = HpFill.rectTransform; hr.anchorMin = Vector2.zero; hr.anchorMax = new Vector2(1, 1); hr.offsetMin = hr.offsetMax = Vector2.zero; hr.pivot = new Vector2(0.5f, 0);
            HpText = Txt("HpTxt", Hud, "", 30, Color.white); Place(HpText.rectTransform, new Vector2(0, 0.5f), new Vector2(60, 380), new Vector2(120, 50));

            // mermi (sağda)
            WName = Txt("WName", Hud, "", 28, Dim, TextAnchor.MiddleRight); Place(WName.rectTransform, new Vector2(1, 0.5f), new Vector2(-190, 380), new Vector2(340, 50));
            Ammo = Txt("Ammo", Hud, "", 64, Color.white, TextAnchor.MiddleRight); Place(Ammo.rectTransform, new Vector2(1, 0.5f), new Vector2(-190, 310), new Vector2(340, 90));

            // tuşlar
            Fire = Round2("ATEŞ", Hud, new Vector2(1, 0), new Vector2(-160, 190), 230, out _);
            Aim = Round2("NİŞAN", Hud, new Vector2(0, 0), new Vector2(150, 180), 180, out _);
            Reload = RoundBtn("ŞARJÖR", Hud, new Vector2(1, 0), new Vector2(-370, 300), 120, out _);
            Swap = RoundBtn("SİLAH", Hud, new Vector2(1, 0), new Vector2(-160, 420), 120, out _);
            Nade = RoundBtn("BOMBA", Hud, new Vector2(0, 0), new Vector2(110, 400), 120, out NadeTxt);
            Flash = RoundBtn("FLAŞ", Hud, new Vector2(0, 0), new Vector2(110, 540), 120, out FlashTxt);

            // yatay: sağ başparmak ateş/şarjör/silah, sol başparmak nişan/bomba/flaş
            var BR = new Vector2(1, 0); var BL = new Vector2(0, 0);
            Land(Fire, BR, new Vector2(-210, 230), new Vector2(240, 240));
            Land(Reload, BR, new Vector2(-430, 150));
            Land(Swap, BR, new Vector2(-200, 450));
            Land(Aim, BL, new Vector2(200, 220), new Vector2(190, 190));
            Land(Nade, BL, new Vector2(170, 430));
            Land(Flash, BL, new Vector2(330, 540));
            Land(hpBg, new Vector2(0, 0.5f), new Vector2(40, 40), new Vector2(12, 420));
            Land(HpText, new Vector2(0, 0.5f), new Vector2(60, 290));
            Land(WName, new Vector2(1, 0.5f), new Vector2(-190, 330));
            Land(Ammo, new Vector2(1, 0.5f), new Vector2(-190, 260));
            Land(Banner, C, new Vector2(0, 240));
            Land(Toast, C, new Vector2(0, 140));
            Land(ScanHint, C, new Vector2(0, -330));

            // --- kalkan efekti (tüm ekran, altıgen ağ) ve rakibin kalkanı ---
            ShieldFx = Img("ShieldFx", Hud, new Color(0.35f, 0.85f, 1f, 0), HexScreen()); Stretch(ShieldFx.rectTransform); ShieldFx.transform.SetSiblingIndex(2);
            FoeShield = Img("FoeShield", Hud, new Color(0.4f, 0.85f, 1f, 0), HexBubble()); Place(FoeShield.rectTransform, C, Vector2.zero, new Vector2(400, 400)); FoeShield.preserveAspect = true;
            // --- hasarın geldiği yön: merkez etrafında kırmızı yay ---
            for (int i = 0; i < Arcs.Length; i++) { Arcs[i] = Img("Arc" + i, Hud, new Color(1f, 0.12f, 0.08f, 0), ArcSprite()); Place(Arcs[i].rectTransform, C, Vector2.zero, new Vector2(620, 620)); }
            // --- rakip adı ve can çubuğu (üstte) ---
            EBar = Rect("EBar", Hud); Place(EBar, top, new Vector2(60, -64), new Vector2(560, 16));
            var ebg = Img("bg", EBar, new Color(1, 1, 1, 0.22f)); Stretch(ebg.rectTransform);
            ETrail = Img("trail", EBar, new Color(1f, 0.25f, 0.2f, 0.95f)); var trr = ETrail.rectTransform; trr.anchorMin = Vector2.zero; trr.anchorMax = Vector2.one; trr.offsetMin = trr.offsetMax = Vector2.zero;
            EFill = Img("fill", EBar, new Color(1, 1, 1, 0.95f)); var efr = EFill.rectTransform; efr.anchorMin = Vector2.zero; efr.anchorMax = Vector2.one; efr.offsetMin = efr.offsetMax = Vector2.zero;
            EName = Txt("EName", EBar, "", 34, Color.white, TextAnchor.MiddleRight, FontStyle.BoldAndItalic);
            var enr = EName.rectTransform; enr.anchorMin = enr.anchorMax = new Vector2(0, 0.5f); enr.pivot = new Vector2(1, 0.5f); enr.anchoredPosition = new Vector2(-18, 0); enr.sizeDelta = new Vector2(360, 50);
            EName.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            // --- şarjör: dilimli dikey çubuk (her mermi bir dilim) ---
            AmmoSegs = Rect("AmmoSegs", Hud); Place(AmmoSegs, new Vector2(1, 0.5f), new Vector2(-48, 40), new Vector2(24, 300));
            Land(AmmoSegs, new Vector2(1, 0.5f), new Vector2(-48, 50), new Vector2(24, 300));
            // --- kalkan tuşu ---
            ShieldBtn = RoundBtn("KALKAN", Hud, new Vector2(0, 0), new Vector2(300, 400), 120, out ShieldTxt);
            Land(ShieldBtn, BL, new Vector2(400, 330));
            ShieldBtn.GetComponent<Image>().color = new Color(0.35f, 0.85f, 1f, 0.25f);
        }

        // ---------- yordamsal dokular ----------
        static Sprite s_Arc, s_HexS, s_HexB;
        /// <summary>Üstte ~70 derecelik kırmızı yay (dışı keskin, içe doğru sönük).</summary>
        static Sprite ArcSprite()
        {
            if (s_Arc) return s_Arc;
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "arc" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1, r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Abs(Mathf.Atan2(dx, dy)) * Mathf.Rad2Deg;
                float a = Mathf.Clamp01((36f - ang) / 12f) * Mathf.Clamp01((r - 0.78f) / 0.1f) * Mathf.Clamp01((0.97f - r) / 0.025f);
                a *= Mathf.Lerp(0.55f, 1f, Mathf.Clamp01((r - 0.78f) / 0.17f));
                px[y * N + x] = new Color(1, 1, 1, a);
            }
            t.SetPixels32(px); t.Apply(false, true);
            return s_Arc = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100);
        }

        static float HexEdge(float x, float y, float size)
        {
            // altıgen ızgarada en yakın kenara uzaklık (0 = kenar)
            float q = (Mathf.Sqrt(3f) / 3f * x - 1f / 3f * y) / size, rr = (2f / 3f * y) / size;
            float cx = q, cz = rr, cy = -cx - cz;
            float rx = Mathf.Round(cx), ry = Mathf.Round(cy), rz = Mathf.Round(cz);
            float ddx = Mathf.Abs(rx - cx), ddy = Mathf.Abs(ry - cy), ddz = Mathf.Abs(rz - cz);
            if (ddx > ddy && ddx > ddz) rx = -ry - rz; else if (ddy > ddz) ry = -rx - rz; else rz = -rx - ry;
            float hx = size * Mathf.Sqrt(3f) * (rx + rz / 2f), hy = size * 1.5f * rz;
            float px = Mathf.Abs(x - hx), py = Mathf.Abs(y - hy);
            float d = Mathf.Max(px, px * 0.5f + py * 0.8660254f);   // sivri tepeli altıgenin iç yarıçapına göre
            return size * 0.8660254f - d;
        }
        /// <summary>Ekranı saran altıgen kalkan ağı: kenarlarda ve altta yoğun, ortası boş.</summary>
        static Sprite HexScreen()
        {
            if (s_HexS) return s_HexS;
            const int W = 640, H = 360; var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "hex screen" };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float e = HexEdge(x, y, 22f);
                float line = Mathf.Clamp01(1 - e / 1.6f), glow = Mathf.Clamp01(1 - e / 9f) * 0.25f;
                float u = x / (float)W * 2 - 1, v = y / (float)H * 2 - 1;
                float mask = Mathf.Clamp01((Mathf.Max(Mathf.Abs(u) * 1.0f, 0f) - 0.55f) / 0.4f);
                mask = Mathf.Max(mask, Mathf.Clamp01((-v - 0.35f) / 0.5f));                 // alt bölge
                mask = Mathf.Max(mask, Mathf.Clamp01((u * u + v * v - 0.75f) / 0.6f));
                float a = (line * 0.9f + glow + 0.06f) * mask;
                px[y * W + x] = new Color(1, 1, 1, Mathf.Clamp01(a));
            }
            t.SetPixels32(px); t.Apply(false, true);
            return s_HexS = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100);
        }
        /// <summary>Rakibin etrafında altıgen kalkan küresi.</summary>
        static Sprite HexBubble()
        {
            if (s_HexB) return s_HexB;
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "hex bubble" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1, r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r > 1) { px[y * N + x] = new Color32(0, 0, 0, 0); continue; }
                float z = Mathf.Sqrt(1 - r * r);                          // küre üzerinde: kenarda ağ sıklaşır
                float e = HexEdge(dx / (z + 0.35f) * 60f, dy / (z + 0.35f) * 60f, 9f);
                float line = Mathf.Clamp01(1 - e / 1.2f) * 0.8f, rim = Mathf.Pow(r, 6) * 0.9f;
                float a = Mathf.Clamp01(line * (0.35f + 0.65f * r) + rim + 0.08f) * Mathf.Clamp01((1 - r) / 0.03f);
                px[y * N + x] = new Color(1, 1, 1, a);
            }
            t.SetPixels32(px); t.Apply(false, true);
            return s_HexB = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100);
        }

        void BuildPause(RectTransform root)
        {
            Pause = Rect("Pause", root); Stretch(Pause);
            var bg = Img("bg", Pause, new Color(0, 0, 0, 0.75f)); Stretch(bg.rectTransform); bg.raycastTarget = true;
            var C = new Vector2(0.5f, 0.5f);
            var t = Txt("T", Pause, "DURAKLATILDI", 70, Color.white); Place(t.rectTransform, C, new Vector2(0, 260), new Vector2(900, 100));
            Resume = Btn("DEVAM", Pause, C, new Vector2(0, 80), new Vector2(560, 120), true);
            PauseSet = Btn("AYARLAR", Pause, C, new Vector2(0, -60), new Vector2(560, 110));
            Quit = Btn("MENÜYE DÖN", Pause, C, new Vector2(0, -200), new Vector2(560, 110));
        }

        void BuildEnd(RectTransform root)
        {
            End = Rect("End", root); Stretch(End);
            var bg = Img("bg", End, new Color(0, 0, 0, 0.82f)); Stretch(bg.rectTransform); bg.raycastTarget = true;
            var C = new Vector2(0.5f, 0.5f);
            EndTitle = Txt("T", End, "", 96, Color.white); Place(EndTitle.rectTransform, C, new Vector2(0, 520), new Vector2(1000, 130));
            EndMsg = Txt("M", End, "", 34, Dim, TextAnchor.MiddleCenter, FontStyle.Normal); Place(EndMsg.rectTransform, C, new Vector2(0, 410), new Vector2(950, 90));
            EndStats = Txt("S", End, "", 38, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal); Place(EndStats.rectTransform, C, new Vector2(0, 150), new Vector2(950, 380));
            Again = Btn("TEKRAR OYNA", End, C, new Vector2(0, -150), new Vector2(620, 130), true, 42);
            EndMenu = Btn("MENÜ", End, C, new Vector2(0, -300), new Vector2(460, 110));

            Land(EndTitle, C, new Vector2(0, 410), new Vector2(1000, 120));
            Land(EndMsg, C, new Vector2(0, 320), new Vector2(1000, 70));
            Land(EndStats, C, new Vector2(0, 110), new Vector2(1000, 300));
            Land(Again, C, new Vector2(-290, -200), new Vector2(560, 125));
            Land(EndMenu, C, new Vector2(290, -200), new Vector2(440, 110));
        }

        // ---------- HESAP: Apple / Google / e-posta ile giriş, bulut kaydı, hesap silme ----------
        // ---------- PAKET PENCERESİ (Light Wars tarzı): büyük 3B silah, içerik kutucukları, satın al ----------
        void BuildBundle(RectTransform root)
        {
            Bundle = Rect("Bundle", root); Stretch(Bundle);
            var C = new Vector2(0.5f, 0.5f);
            var block = Img("block", Bundle, new Color(0, 0, 0, 0)); Stretch(block.rectTransform); block.raycastTarget = true;   // arkaya dokunmayı engelle
            // üst ve alt koyu şeritler (orta boş: 3B silah görünür)
            var top = Img("top", Bundle, new Color(0.03f, 0.06f, 0.12f, 0.0f)); Place(top.rectTransform, C, new Vector2(0, 470), new Vector2(3200, 160));
            var line = Img("line", Bundle, new Color(0.35f, 0.75f, 1f, 0.9f)); Place(line.rectTransform, C, new Vector2(0, 372), new Vector2(1720, 4));
            var bot = Img("bot", Bundle, new Color(0.035f, 0.06f, 0.12f, 0.96f)); Place(bot.rectTransform, C, new Vector2(0, -360), new Vector2(3200, 400));
            var bline = Img("bline", Bundle, new Color(1f, 0.83f, 0.25f, 0.55f)); Place(bline.rectTransform, C, new Vector2(0, -160), new Vector2(3200, 3));
            BundleTitle = Txt("T", Bundle, "DELUXE PAKET", 68, Accent, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic); Place(BundleTitle.rectTransform, C, new Vector2(-300, 448), new Vector2(1200, 96));
            BundleSub = Txt("S", Bundle, "", 26, Dim, TextAnchor.MiddleLeft, FontStyle.Bold); Place(BundleSub.rectTransform, C, new Vector2(-300, 395), new Vector2(1200, 40));
            BundleMsg = Txt("M", Bundle, "", 26, Accent, TextAnchor.MiddleRight); Place(BundleMsg.rectTransform, C, new Vector2(560, 395), new Vector2(560, 40));
            BundleClose = Btn("X", Bundle, C, new Vector2(800, 448), new Vector2(110, 100), false, 46);
            for (int i = 0; i < 5; i++)
            {
                var b = Btn("", Bundle, C, new Vector2(-560 + i * 270, -252), new Vector2(255, 150), false, 20); BundleTiles[i] = b;
                if (Skin.Get("card") != null) Skin.Set(b.GetComponent<Image>(), "card"); else b.GetComponent<Image>().color = new Color(0.1f, 0.16f, 0.3f, 1f);
                var sw = Img("Swatch", b.transform, Color.white, GoldPlate()); Stretch(sw.rectTransform, 74, 40, 74, 14); BundleSwatch[i] = sw;
                var ir = Rect("Gun", b.transform); Stretch(ir, 6, 18, 6, 4);
                var ri = ir.gameObject.AddComponent<RawImage>(); ri.raycastTarget = false; BundleIcons[i] = ri;
                var lab = b.GetComponentInChildren<Text>(); lab.alignment = TextAnchor.LowerLeft; lab.color = new Color(1, 1, 1, 0.7f);
                var lr2 = (RectTransform)lab.transform; lr2.offsetMin = new Vector2(14, 8); lr2.offsetMax = new Vector2(-10, 0); BundleTileTxt[i] = lab;
                var sel = Img("Sel", b.transform, new Color(0.3f, 0.6f, 1f, 1f), Skin.Get("card_sel")); sel.type = Image.Type.Sliced; Stretch(sel.rectTransform, -4, -4, -4, -4); sel.transform.SetAsFirstSibling(); BundleSel[i] = sel;
                if (sel.sprite == null) { sel.color = new Color(0.3f, 0.6f, 1f, 0.35f); }
            }
            BundleCoin = Txt("Coin", Bundle, "+300", 52, Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic); CoinBadge(BundleCoin);
            Place(BundleCoin.rectTransform, C, new Vector2(800, -252), new Vector2(260, 80));
            BundleBuy = Btn("SATIN AL", Bundle, C, new Vector2(0, -420), new Vector2(1600, 118), true, 44);
            BundlePrev = Btn("<", Bundle, C, new Vector2(-860, 90), new Vector2(90, 150), false, 60);
            BundleNext = Btn(">", Bundle, C, new Vector2(860, 90), new Vector2(90, 150), false, 60);
            for (int i = 0; i < 2; i++) { BundleDots[i] = Img("Dot" + i, Bundle, Color.white, Circle); Place(BundleDots[i].rectTransform, C, new Vector2(-14 + i * 28, -130), new Vector2(14, 14)); }
            BundleTry = Btn("AR'DA DENE", Bundle, C, new Vector2(700, -105), new Vector2(300, 72), false, 28);
            Skin.Icon((RectTransform)BundleTry.transform, "ic_target", 40, 18);
            if (Skin.Get("btn_blue") != null) Skin.Set(BundleBuy, "btn_blue", Color.white);
            Bundle.gameObject.SetActive(false);
        }

        /// <summary>Altın kaplama örneği: fırçalanmış altın plaka, çapraz parlama.</summary>
        static Sprite s_Gold;
        static Sprite GoldPlate()
        {
            if (s_Gold) return s_Gold;
            const int W = 128, H = 128; var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "gold plate" };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = x / (float)W, v = y / (float)H;
                float g = Mathf.Lerp(0.72f, 1.0f, v) * (0.94f + 0.06f * Mathf.PerlinNoise(x * 0.9f, y * 0.04f));   // fırça izi
                float d = Mathf.Abs((u - v) - 0.18f); float sheen = Mathf.Clamp01(1 - d / 0.05f) * 0.55f + Mathf.Clamp01(1 - Mathf.Abs((u - v) + 0.25f) / 0.015f) * 0.35f;
                var c = new Color(0.86f * g, 0.62f * g, 0.22f * g) + new Color(1f, 0.9f, 0.6f) * sheen;
                float e = Mathf.Min(Mathf.Min(x, W - 1 - x), Mathf.Min(y, H - 1 - y)); if (e < 2) c *= 0.6f;
                c.a = 1; px[y * W + x] = c;
            }
            t.SetPixels32(px); t.Apply(false, true);
            return s_Gold = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100);
        }

        // ---------- SIRALAMA ----------
        void BuildBoard(RectTransform root)
        {
            Board = Rect("Board", root); Stretch(Board);
            var bg = Img("bg", Board, new Color(0.03f, 0.05f, 0.1f, 1f)); Stretch(bg.rectTransform); bg.raycastTarget = true;
            var glow = Img("glow", Board, new Color(0.15f, 0.3f, 0.75f, 0.35f)); var gr = glow.rectTransform; gr.anchorMin = new Vector2(0, 0.55f); gr.anchorMax = Vector2.one; gr.offsetMin = gr.offsetMax = Vector2.zero;
            var C = new Vector2(0.5f, 0.5f);
            var t = Txt("T", Board, "SIRALAMA", 60, Accent, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic); Place(t.rectTransform, C, new Vector2(-500, 360), new Vector2(700, 80));
            BoardTotal = Txt("Total", Board, "", 26, Dim, TextAnchor.MiddleRight); Place(BoardTotal.rectTransform, C, new Vector2(520, 360), new Vector2(560, 50));
            var panel = Img("panel", Board, Color.white, Skin.Get("panel")); panel.type = Image.Type.Sliced; Place(panel.rectTransform, C, new Vector2(0, -10), new Vector2(1500, 680));
            if (panel.sprite == null) panel.color = new Color(0, 0, 0, 0.4f);
            float[] cx = { -640, -330, 140, 360, 600 }; float[] cw = { 110, 520, 200, 220, 220 };
            string[] hd = { "#", "OYUNCU", "SEVİYE", "GALİBİYET", "XP" };
            TextAnchor[] al = { TextAnchor.MiddleCenter, TextAnchor.MiddleLeft, TextAnchor.MiddleCenter, TextAnchor.MiddleCenter, TextAnchor.MiddleRight };
            for (int c = 0; c < 5; c++) { var h = Txt("H" + c, Board, hd[c], 24, Dim, al[c]); Place(h.rectTransform, C, new Vector2(cx[c], 285), new Vector2(cw[c], 40)); }
            for (int i = 0; i < 11; i++)
            {
                float y = i < 10 ? 235 - i * 50 : -300;
                var rb = Img("Row" + i, Board, i % 2 == 0 ? new Color(1, 1, 1, 0.045f) : new Color(1, 1, 1, 0)); Place(rb.rectTransform, C, new Vector2(0, y), new Vector2(1420, 46)); BoardRowBg[i] = rb;
                int fs = i < 10 ? 28 : 30;
                BoardRank[i] = Txt("R", Board, "", fs, Color.white, al[0]); Place(BoardRank[i].rectTransform, C, new Vector2(cx[0], y), new Vector2(cw[0], 46));
                BoardName[i] = Txt("N", Board, "", fs, Color.white, al[1]); Place(BoardName[i].rectTransform, C, new Vector2(cx[1], y), new Vector2(cw[1], 46));
                BoardLvl[i] = Txt("L", Board, "", fs, Color.white, al[2]); Place(BoardLvl[i].rectTransform, C, new Vector2(cx[2], y), new Vector2(cw[2], 46));
                BoardWins[i] = Txt("W", Board, "", fs, Color.white, al[3]); Place(BoardWins[i].rectTransform, C, new Vector2(cx[3], y), new Vector2(cw[3], 46));
                BoardXp[i] = Txt("X", Board, "", fs, Accent, al[4]); Place(BoardXp[i].rectTransform, C, new Vector2(cx[4], y), new Vector2(cw[4], 46));
            }
            var sep = Img("sep", Board, new Color(1f, 0.83f, 0.25f, 0.6f)); Place(sep.rectTransform, C, new Vector2(0, -262), new Vector2(1420, 2));
            BoardMsg = Txt("Msg", Board, "", 30, Dim); Place(BoardMsg.rectTransform, C, new Vector2(0, 0), new Vector2(1200, 60));
            BoardBack = Btn("GERİ", Board, C, new Vector2(0, -425), new Vector2(420, 100), true);
            Board.gameObject.SetActive(false);
        }

        // ---------- ÜST MENÜ ÇUBUĞU: ANA SAYFA / CEPHANELİK / SIRALAMA / MAĞAZA + günlük hediye ----------
        void BuildNav(RectTransform root)
        {
            Nav = Rect("Nav", root); Stretch(Nav);
            var TL = new Vector2(0, 1);
            string[] tabs = { "ANA SAYFA", "CEPHANELİK", "SIRALAMA", "MAĞAZA" }; float[] w = { 200, 230, 210, 180 };
            float x = 60;
            for (int i = 0; i < 4; i++)
            {
                var b = Btn(tabs[i], Nav, TL, new Vector2(x + w[i] / 2, -58), new Vector2(w[i], 70), false, 30); NavTabs[i] = b;
                b.GetComponent<Image>().color = new Color(1, 1, 1, 0); b.GetComponent<Image>().sprite = null;
                var lab = b.GetComponentInChildren<Text>(); lab.fontStyle = FontStyle.BoldAndItalic; lab.color = Dim;
                x += w[i] + 14;
            }
            NavLine = Img("Line", Nav, new Color(0.35f, 0.8f, 1f, 1f)); Place(NavLine.rectTransform, TL, new Vector2(160, -96), new Vector2(160, 5));
            var hair = Img("Hair", Nav, new Color(1, 1, 1, 0.12f)); Place(hair.rectTransform, TL, new Vector2(500, -99), new Vector2(880, 2));
            // günlük hediye (sağ üstte, altının solunda)
            GiftBtn = Btn("", Nav, new Vector2(1, 1), new Vector2(-520, -70), new Vector2(96, 90), false, 20);
            Skin.Icon((RectTransform)GiftBtn.transform, "ic_chest", 64, 0, false);
            var gi = GiftBtn.transform.Find("Icon") as RectTransform; if (gi) { gi.anchorMin = gi.anchorMax = new Vector2(0.5f, 0.5f); gi.pivot = new Vector2(0.5f, 0.5f); gi.anchoredPosition = Vector2.zero; }
            GiftBadge = Img("Badge", GiftBtn.transform, new Color(0.2f, 0.72f, 0.38f, 1f), Round); GiftBadge.type = Image.Type.Sliced;
            var gbr = GiftBadge.rectTransform; gbr.anchorMin = gbr.anchorMax = new Vector2(0.5f, 1); gbr.pivot = new Vector2(0.5f, 0.5f); gbr.anchoredPosition = new Vector2(0, 2); gbr.sizeDelta = new Vector2(118, 30);
            var gbt = Txt("T", GiftBadge.transform, "ÜCRETSİZ", 18, Color.white); Stretch(gbt.rectTransform);
            NavMsg = Txt("NavMsg", Nav, "", 34, Accent); Place(NavMsg.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(1100, 56));
            NavMsg.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
            // sekmelerin yerine geçtiği eski tuşlar ve ekran başlıkları
            if (ShopBtn) ShopBtn.gameObject.SetActive(false);
            if (StoreBtn) StoreBtn.gameObject.SetActive(false);
            var gd = GoldTxt.GetComponent<Dual>(); if (gd) { gd.LA = new Vector2(1, 1); gd.LPos = new Vector2(-300, -70); }
            GoldTxt.alignment = TextAnchor.MiddleRight;
            foreach (var scr in new[] { Store, Shop }) { var tt = scr.Find("T"); if (tt) tt.gameObject.SetActive(false); }
            Nav.gameObject.SetActive(false);
        }

        public void SetTab(int i)
        {
            for (int k = 0; k < 4; k++) NavTabs[k].GetComponentInChildren<Text>().color = k == i ? Color.white : Dim;
            var r = (RectTransform)NavTabs[i].transform; var lr = NavLine.rectTransform;
            lr.anchoredPosition = new Vector2(r.anchoredPosition.x, -96); lr.sizeDelta = new Vector2(r.sizeDelta.x - 30, 5);
            var d = lr.GetComponent<Dual>(); if (d) { d.PPos = d.LPos = lr.anchoredPosition; d.PSize = d.LSize = lr.sizeDelta; }
        }

        void BuildAccount(RectTransform root)
        {
            AccountScr = Rect("Account", root); Stretch(AccountScr);
            var bg = Img("bg", AccountScr, new Color(0.03f, 0.04f, 0.07f, 0.97f)); Stretch(bg.rectTransform); bg.raycastTarget = true;
            var C = new Vector2(0.5f, 0.5f);
            var pan = Img("Panel", AccountScr, Color.clear); Skin.Set(pan, "panel");
            Place(pan.rectTransform, C, new Vector2(0, 90), new Vector2(900, 760));
            var t = Txt("T", AccountScr, "HESAP", 70, Color.white); Place(t.rectTransform, C, new Vector2(0, 560), new Vector2(900, 100));
            var ic = Img("Icon", AccountScr, Color.white, Skin.Get("ic_singleplayer")); ic.preserveAspect = true; Place(ic.rectTransform, C, new Vector2(0, 380), new Vector2(130, 130));
            if (ic.sprite == null) ic.color = Color.clear;
            AccStatus = Txt("Status", AccountScr, "", 36, Accent); Place(AccStatus.rectTransform, C, new Vector2(0, 260), new Vector2(820, 90));
            var info = Txt("Info", AccountScr, "Giriş yapınca altının, silahların ve kaplamaların hesabına kaydedilir. Telefon değişse ya da oyunu silip yeniden kursan da kaybolmaz.\n\nApple, Google ya da e-posta ile giriş yapabilirsin.", 28, new Color(1, 1, 1, 0.85f), TextAnchor.MiddleCenter, FontStyle.Normal);
            Place(info.rectTransform, C, new Vector2(0, 110), new Vector2(800, 220));
            AccSignIn = Btn("GİRİŞ YAP", AccountScr, C, new Vector2(0, -60), new Vector2(760, 130), true, 36);
            AccOther = Btn("DİĞER SEÇENEKLER (GOOGLE / E-POSTA)", AccountScr, C, new Vector2(0, -200), new Vector2(760, 95), false, 26);
            AccPortal = Btn("HESAP AYARLARI", AccountScr, C, new Vector2(-185, -330), new Vector2(350, 95), false, 26);
            AccDelete = Btn("HESABI SİL", AccountScr, C, new Vector2(185, -330), new Vector2(350, 95), false, 26);
            if (Skin.Get("btn_red") != null) Skin.Set(AccDelete, "btn_red", Color.white);
            AccMsg = Txt("Msg", AccountScr, "", 28, Accent); Place(AccMsg.rectTransform, C, new Vector2(0, -440), new Vector2(860, 80));
            AccBack = Btn("GERİ", AccountScr, C, new Vector2(0, -580), new Vector2(500, 120), false);

            Land(pan, C, new Vector2(0, 30), new Vector2(1500, 720));
            Land(t, C, new Vector2(0, 450));
            Land(ic, C, new Vector2(-520, 200), new Vector2(150, 150));
            Land(AccStatus, C, new Vector2(-520, 80), new Vector2(580, 100));
            Land(info, C, new Vector2(-520, -120), new Vector2(580, 260));
            Land(AccSignIn, C, new Vector2(330, 235), new Vector2(720, 120));
            Land(AccOther, C, new Vector2(330, 115), new Vector2(720, 90));
            Land(AccPortal, C, new Vector2(145, 5), new Vector2(350, 95));
            Land(AccDelete, C, new Vector2(515, 5), new Vector2(350, 95));
            Land(AccMsg, C, new Vector2(330, -100), new Vector2(760, 80));
            Land(AccBack, C, new Vector2(330, -225), new Vector2(460, 110));
        }

        void BuildSettings(RectTransform root)
        {
            Settings = Rect("Settings", root); Stretch(Settings);
            var bg = Img("bg", Settings, new Color(0.03f, 0.03f, 0.04f, 0.96f)); Stretch(bg.rectTransform); bg.raycastTarget = true;
            var C = new Vector2(0.5f, 0.5f);
            var pan = Img("Panel", Settings, Color.clear); Skin.Set(pan, "panel");
            Place(pan.rectTransform, C, new Vector2(0, 15), new Vector2(900, 740));
            var t = Txt("T", Settings, "AYARLAR", 70, Color.white); Place(t.rectTransform, C, new Vector2(0, 520), new Vector2(900, 100));
            var vl = Txt("VL", Settings, "SES", 34, Dim); Place(vl.rectTransform, C, new Vector2(0, 330), new Vector2(700, 50));
            Volume = MakeSlider(Settings, C, new Vector2(0, 260), new Vector2(700, 60));
            Vibrate = MakeToggle(Settings, "TİTREŞİM", C, new Vector2(0, 100));
            Bodycam = MakeToggle(Settings, "VÜCUT KAMERASI", C, new Vector2(0, -30));
            Shadows = MakeToggle(Settings, "GÖLGELER", C, new Vector2(0, -160));
            Occl = MakeToggle(Settings, "DERİNLİK (LIDAR)", C, new Vector2(0, -290));
            PrivacyBtn = Btn("GİZLİLİK", Settings, C, new Vector2(-290, -400), new Vector2(270, 80), false, 24);
            SupportBtn = Btn("DESTEK", Settings, C, new Vector2(0, -400), new Vector2(270, 80), false, 24);
            SetRestoreBtn = Btn("GERİ YÜKLE", Settings, C, new Vector2(290, -400), new Vector2(270, 80), false, 24);
            SetBack = Btn("GERİ", Settings, C, new Vector2(0, -530), new Vector2(500, 120), true);

            Land(pan, C, new Vector2(0, 145), new Vector2(1420, 410));
            Land(t, C, new Vector2(0, 420));
            Land(vl, C, new Vector2(0, 300));
            Land(Volume, C, new Vector2(0, 240));
            Land(Vibrate, C, new Vector2(-330, 120), new Vector2(600, 100));
            Land(Bodycam, C, new Vector2(330, 120), new Vector2(600, 100));
            Land(Shadows, C, new Vector2(-330, -10), new Vector2(600, 100));
            Land(Occl, C, new Vector2(330, -10), new Vector2(600, 100));
            Land(PrivacyBtn, C, new Vector2(-440, -110), new Vector2(400, 75));
            Land(SupportBtn, C, new Vector2(0, -110), new Vector2(400, 75));
            Land(SetRestoreBtn, C, new Vector2(440, -110), new Vector2(400, 75));
            Land(SetBack, C, new Vector2(0, -225));
            SetInfo = Txt("Info", Settings, "", 22, Dim, TextAnchor.MiddleCenter, FontStyle.Normal); Place(SetInfo.rectTransform, C, new Vector2(0, -620), new Vector2(1000, 90));
            Land(SetInfo, C, new Vector2(0, -330), new Vector2(1700, 100));
        }

        static Slider MakeSlider(Transform p, Vector2 a, Vector2 pos, Vector2 size)
        {
            var r = Rect("Slider", p); Place(r, a, pos, size);
            var bg = Img("bg", r, new Color(1, 1, 1, 0.2f)); bg.rectTransform.anchorMin = new Vector2(0, 0.4f); bg.rectTransform.anchorMax = new Vector2(1, 0.6f); bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;
            var fa = Rect("Fill Area", r); fa.anchorMin = new Vector2(0, 0.4f); fa.anchorMax = new Vector2(1, 0.6f); fa.offsetMin = fa.offsetMax = Vector2.zero;
            var fill = Img("Fill", fa, Accent); fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var ha = Rect("Handle Area", r); Stretch(ha);
            var h = Img("Handle", ha, Color.white, Circle); h.rectTransform.sizeDelta = new Vector2(60, 0); h.raycastTarget = true;
            var s = r.gameObject.AddComponent<Slider>(); s.fillRect = fill.rectTransform; s.handleRect = h.rectTransform; s.targetGraphic = h; s.minValue = 0; s.maxValue = 1;
            return s;
        }

        static Toggle MakeToggle(Transform p, string label, Vector2 a, Vector2 pos)
        {
            var r = Rect("Toggle", p); Place(r, a, pos, new Vector2(700, 100));
            var box = Img("Box", r, new Color(1, 1, 1, 0.15f), Round); box.type = Image.Type.Sliced; box.raycastTarget = true; Skin.Set(box, "box");
            box.rectTransform.anchorMin = box.rectTransform.anchorMax = new Vector2(0, 0.5f); box.rectTransform.sizeDelta = new Vector2(90, 90); box.rectTransform.anchoredPosition = new Vector2(45, 0);
            var check = Img("Check", box.rectTransform, Accent, Round); check.type = Image.Type.Sliced; Skin.Set(check, "box_on"); check.rectTransform.anchorMin = Vector2.zero; check.rectTransform.anchorMax = Vector2.one; check.rectTransform.offsetMin = new Vector2(14, 14); check.rectTransform.offsetMax = new Vector2(-14, -14);
            var t = Txt("L", r, label, 38, Color.white, TextAnchor.MiddleLeft); var tr = t.rectTransform; tr.anchorMin = new Vector2(0, 0); tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(130, 0); tr.offsetMax = Vector2.zero;
            var tg = r.gameObject.AddComponent<Toggle>(); tg.targetGraphic = box; tg.graphic = check;
            tg.onValueChanged.AddListener(_ => Sfx.Play("ui_toggle", 0.5f));
            return tg;
        }

        public void ShowOnly(RectTransform s)
        {
            foreach (var x in new[] { Menu, Lobby, Pause, End, Settings, Shop, Store, AccountScr, Bundle, Board }) x.gameObject.SetActive(x == s);
            int tab = s == Menu ? 0 : s == Shop ? 1 : s == Board ? 2 : s == Store ? 3 : -1;
            if (Nav) { Nav.gameObject.SetActive(tab >= 0); if (tab >= 0) SetTab(tab); }
        }
    }

    /// <summary>Çentik ve alt çubuğun altında tuş kalmasın.</summary>
    /// <summary>Menü perdesi: yatayda soldan sağa, dikeyde yukarıdan aşağıya koyulaşır; sahne açıkta kalır.</summary>
    public class MenuShade : MonoBehaviour
    {
        static Sprite s_H, s_V; Image m_I; int m_Last = -1;
        void Awake() { m_I = GetComponent<Image>(); m_I.color = Color.white; }
        void Update()
        {
            int land = Screen.width >= Screen.height ? 1 : 0;
            if (land == m_Last) return; m_Last = land;
            m_I.sprite = land == 1 ? (s_H ??= Make(true)) : (s_V ??= Make(false));
        }
        static Sprite Make(bool horiz)
        {
            const int N = 256; var t = new Texture2D(horiz ? N : 1, horiz ? 1 : N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < N; i++)
            {
                float u = i / (N - 1f);
                float a = horiz ? (u < 0.36f ? 0.05f * u / 0.36f : u < 0.58f ? Mathf.Lerp(0.05f, 0.78f, (u - 0.36f) / 0.22f) : Mathf.Lerp(0.78f, 0.9f, (u - 0.58f) / 0.42f))
                                : (1 - u < 0.3f ? 0.1f : 1 - u < 0.5f ? Mathf.Lerp(0.1f, 0.82f, (1 - u - 0.3f) / 0.2f) : Mathf.Lerp(0.82f, 0.92f, (1 - u - 0.5f) / 0.5f));
                var c = new Color(0.016f, 0.024f, 0.035f, a);
                if (horiz) t.SetPixel(i, 0, c); else t.SetPixel(0, i, c);
            }
            t.Apply(); return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
        }
    }

    /// <summary>Öğenin dikey ve yatay tutuştaki yeri.</summary>
    public class Dual : MonoBehaviour
    {
        public Vector2 PA, PPos, PSize, LA, LPos, LSize; public bool HasL;
        public void Apply(bool land)
        {
            var r = (RectTransform)transform;
            r.anchorMin = r.anchorMax = land ? LA : PA;
            r.anchoredPosition = land ? LPos : PPos;
            r.sizeDelta = land ? LSize : PSize;
        }
    }

    /// <summary>Telefon döndürülünce ekran düzenini değiştirir.</summary>
    public class Orient : MonoBehaviour
    {
        CanvasScaler m_Sc; int m_Last = -1;
        void Awake() { m_Sc = GetComponent<CanvasScaler>(); Apply(); }
        void Update() { Apply(); }
        void Apply()
        {
            int land = Screen.width > Screen.height ? 1 : 0;
            int key = land * 100000 + Screen.width + Screen.height * 3;
            if (key == m_Last) return;
            m_Last = key;
            m_Sc.referenceResolution = land == 1 ? new Vector2(1920, 1080) : new Vector2(1080, 1920);
            // uzun telefonlarda kısa kenara, tablet gibi kare ekranlarda uzun kenara göre ölçekle: 16:9 düzen her ekrana sığar
            float ratio = Mathf.Max(Screen.width, Screen.height) / (float)Mathf.Max(1, Mathf.Min(Screen.width, Screen.height));
            bool shortSide = ratio >= 16f / 9f;
            m_Sc.matchWidthOrHeight = land == 1 ? (shortSide ? 1f : 0f) : (shortSide ? 0f : 1f);
            foreach (var d in GetComponentsInChildren<Dual>(true)) d.Apply(land == 1);
        }
    }

    public class SafeArea : MonoBehaviour
    {
        Rect m_Last; RectTransform m_R;
        void Awake() { m_R = (RectTransform)transform; Apply(); }
        void Update() { if (Screen.safeArea != m_Last) Apply(); }
        void Apply()
        {
            m_Last = Screen.safeArea; if (Screen.width <= 0) return;
            var min = m_Last.position; var max = m_Last.position + m_Last.size;
            min.x /= Screen.width; min.y /= Screen.height; max.x /= Screen.width; max.y /= Screen.height;
            m_R.anchorMin = min; m_R.anchorMax = max; m_R.offsetMin = m_R.offsetMax = Vector2.zero;
        }
    }

    /// <summary>Altın yazısının hemen soluna sikke ikonunu taşır (yazı uzunluğu ve hizası değişse de).</summary>
    public class CoinFollow : MonoBehaviour
    {
        public RectTransform Coin; Text m_T;
        void LateUpdate()
        {
            if (!Coin) return;
            m_T ??= GetComponent<Text>();
            var r = (RectTransform)transform; float w = Mathf.Min(m_T.preferredWidth, r.rect.width), sz = Coin.sizeDelta.x;
            Coin.gameObject.SetActive(m_T.text.Length > 0);
            Coin.anchorMin = Coin.anchorMax = new Vector2(0.5f, 0.5f);
            var a = m_T.alignment; float x;
            if (a == TextAnchor.MiddleLeft || a == TextAnchor.UpperLeft || a == TextAnchor.LowerLeft) { x = -r.rect.width * 0.5f - sz * 0.5f - 6; }
            else if (a == TextAnchor.MiddleRight || a == TextAnchor.UpperRight || a == TextAnchor.LowerRight) x = r.rect.width * 0.5f - w - sz * 0.5f - 8;
            else x = -w * 0.5f - sz * 0.5f - 8;
            Coin.anchoredPosition = new Vector2(x, 0);
        }
    }
}
