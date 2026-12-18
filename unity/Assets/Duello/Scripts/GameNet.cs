// Sunucu mesajları: web sürümüyle aynı protokol, böylece Unity ve web oyuncuları birbirine karşı oynayabilir.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Duello
{
    public partial class Game
    {
        Dictionary<string, object> Me(List<object> ps) => ps?.OfType<Dictionary<string, object>>().FirstOrDefault(p => p.I("id") == m_Me);
        Dictionary<string, object> Foe(List<object> ps) => ps?.OfType<Dictionary<string, object>>().FirstOrDefault(p => p.I("id") != m_Me);

        void Sync(List<object> ps)
        {
            var me = Me(ps); var fo = Foe(ps);
            if (me != null) { m_Hp = (float)me.N("hp"); m_Kills = me.I("kills"); m_Role = me.S("role"); }
            if (fo != null) { m_EHp = (float)fo.N("hp"); m_EKills = fo.I("kills"); m_EAlive = fo.B("alive"); m_Foe = fo.S("name") ?? "RAKİP"; }
        }

        void OnNet(Dictionary<string, object> m)
        {
            switch (m.S("t"))
            {
                case "hello": m_Me = m.I("id"); break;
                case "err": m_Ui.MenuMsg.color = Ui.Red; m_Ui.MenuMsg.text = m.S("msg"); break;
                case "room": OnRoom(m); break;
                case "peerLeft":
                    if (m_Ui.End.gameObject.activeSelf) { m_Ui.EndMsg.text += " Rakip odadan çıktı."; }
                    break;
                case "countdown": m_Ui.LobbyMsg.text = "Maç başlıyor…"; Sfx.Play("weapon_change", 0.7f, 1.2f); break;
                case "start":
                    ResetState(); m_Mode = Mode.Net; m_MaxHp = m_EMax = (float)m.N("hp", 500); m_Left = (float)m.N("left") / 1000f; m_Phase = m.S("phase") ?? "fight";
                    Sync(m.L("players")); EnterGame();
                    Banner(m.S("mode") == "hunt" ? (m_Role == "hider" ? "SAKLAN!" : "GÖZLERİNİ KAPAT") : "BAŞLA!", 1.5f);
                    break;
                case "state":
                    m_Left = (float)m.N("left") / 1000f;
                    var ph = m.S("phase");
                    if (ph != null && ph != m_Phase) { m_Phase = ph; if (ph == "seek") Banner(m_Role == "seeker" ? "AV BAŞLADI" : "AVCI GELİYOR", 1.6f); }
                    Sync(m.L("players")); break;
                case "shot":
                    if (m.S("w") == "grenade") Sfx.Play("explosion", 0.6f);
                    else Sfx.Play(Weapons.Get(m.S("w")).Shot, 0.35f, 0.9f);    // rakibin silah sesi uzaktan
                    break;
                case "flash": m_WhiteA = 1f; Sfx.Play("flashbang", 0.9f); break;
                case "hit":
                    if (m.I("to") == m_Me) { var d = m_Hp - (float)m.N("hp"); m_Hp = (float)m.N("hp"); Hurt(d > 0 ? d : (float)m.N("dmg"), m.S("zone") == "penalty"); }
                    else m_EHp = (float)m.N("hp");
                    break;
                case "kill":
                    Sync(m.L("players"));
                    if (m.I("victim") == m_Me) { m_Firing = false; m_Streak = 0; Feed($"{m_Foe.ToUpperInvariant()} > SEN"); if (m_NetMode == "timed") Banner("ELENDİN · 3 SN", 2.6f); }
                    else
                    {
                        m_Streak++; AddXp(40); Feed($"SEN > {m_Foe.ToUpperInvariant()}"); HitMarker(true, true); Sfx.Play("enemy_destroy", 0.8f);
                        Banner(m_Streak >= 3 ? "SERİ x" + m_Streak : "ELEDİN", 1.4f);
                        foreach (var k in m_Inv.Keys.ToList()) { var v = m_Inv[k]; m_Inv[k] = (v.ammo, v.mags + 1); }
                        Toast("+1 ŞARJÖR", 2f);
                    }
                    break;
                case "respawn":
                    if (m.I("id") == m_Me) { m_Hp = (float)m.N("hp"); m_Dead = false; foreach (var w in Weapons.All) m_Inv[w.Key] = (w.Mag, w.Mags); Banner("GERİ DÖNDÜN", 1f); }
                    else { m_EHp = (float)m.N("hp"); m_EAlive = true; }
                    break;
                case "crate": SpawnCrate(m.I("id"), m.S("kind"), (float)m.N("yaw"), (float)m.N("pitch")); break;
                case "crateGone":
                    if (m.I("id") == m_CrateId) RemoveCrate();
                    if (m.I("by") == m_Me) m_Hp = (float)m.N("hp"); else if (m.S("kind") == "hp") m_EHp = (float)m.N("hp");
                    Grant(m.S("kind"), m.I("by") == m_Me); break;
                case "shield":
                    if (m.I("id") == m_Me) m_ShieldUntil = Time.time + (float)m.N("ms", 4000) / 1000f;
                    else { m_FoeShieldUntil = Time.time + (float)m.N("ms", 4000) / 1000f; Toast($"{m_Foe.ToUpperInvariant()} KALKAN AÇTI", 1.2f); Sfx.Play("weapon_change", 0.7f, 1.5f); }
                    break;
                case "blocked":
                    if (m.I("to") == m_Me) ShieldBlocked(); else { Toast("KALKAN!", 0.6f); Sfx.Play("ui_select", 0.8f, 0.7f); }
                    break;
                case "end": OnEnd(m); break;
            }
        }

        void OnRoom(Dictionary<string, object> m)
        {
            m_Me = m.I("you"); m_HasRoom = true;
            m_NetMode = m.S("mode") ?? m_NetMode;
            var ps = m.L("players")?.OfType<Dictionary<string, object>>().ToList() ?? new List<Dictionary<string, object>>();
            var st = m.S("state");
            if (st == "playing") return;
            if (m_Running && st == "ended") return;     // bitiş ekranı açık kalsın
            m_Ui.Hud.gameObject.SetActive(false);
            if (!m_Ui.End.gameObject.activeSelf) m_Ui.ShowOnly(m_Ui.Lobby);
            m_Ui.LobbyCode.text = m.S("code");
            string mode = m_NetMode == "onelife" ? "TEK CAN" : m_NetMode == "hunt" ? "SAKLAMBAÇ" : "SÜRELİ 3 DK";
            m_Ui.LobbyPlayers.text = mode + "\n\n" + string.Join("\n", ps.Select(p => (p.I("id") == m_Me ? "> " : "") + p.S("name") + "  ·  Sv " + p.I("lvl", 1) + (p.B("ready") ? "  · HAZIR" : "")));
            m_ReadyFlag = Me(m.L("players"))?.B("ready") ?? false;
            m_Ui.Ready.GetComponentInChildren<UnityEngine.UI.Text>().text = m_ReadyFlag ? "BEKLENİYOR…" : "HAZIRIM";
            m_Ui.LobbyMsg.text = ps.Count < 2 ? "Arkadaşın bu kodla katılsın." : "İkiniz de HAZIRIM'a basın.";
        }

        void OnEnd(Dictionary<string, object> m)
        {
            Sync(m.L("players"));
            bool won = m.ContainsKey("winner") && m["winner"] != null && m.I("winner") == m_Me, draw = !m.ContainsKey("winner") || m["winner"] == null;
            var reason = m.S("reason");
            string why = reason switch { "time" => "Süre doldu.", "elim" => won ? "Rakibi eledin." : "Elendin.", "found" => won ? "Saklananı buldun." : "Avcı seni buldu.", "left" => "Rakip maçtan ayrıldı.", _ => "" };
            var acc = m_Shots > 0 ? Mathf.RoundToInt(100f * m_Hits / m_Shots) : 0;
            Finish(draw ? "BERABERE" : won ? "KAZANDIN" : "KAYBETTİN", $"{why} Skor {m_Kills} - {m_EKills} · İsabet %{acc}", won);
            Sfx.Play(won ? "shell_in" : "enemy_destroy", 0.9f);
        }
    }
}
