// Sıralama: oyuncunun toplam XP / galibiyet / elemesini sunucuya yollar, ilk 20'yi ve kendi sırasını alır.
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Duello
{
    public static class Leaderboard
    {
        public struct Row { public int Rank, Lvl, Xp, Wins, Kills; public string Name; public bool Me; }
        public static List<Row> Top = new(); public static Row? Mine; public static int Total; public static string Error = "";
        static string Base => Net.Url.Replace("wss://", "https://").Replace("ws://", "http://").Replace("/ws", "");

        /// <summary>Hesap girişliyse Unity oyuncu kimliği, değilse cihaza özel rastgele kimlik.</summary>
        public static string Pid
        {
            get
            {
                var id = Account.PlayerId; if (!string.IsNullOrEmpty(id)) return id;
                var p = PlayerPrefs.GetString("board_pid", "");
                if (p.Length < 8) { p = "d" + Guid.NewGuid().ToString("N"); PlayerPrefs.SetString("board_pid", p); PlayerPrefs.Save(); }
                return p;
            }
        }

        static async Task<string> Http(string method, string path, string body = null)
        {
            using var req = new UnityWebRequest(Base + path, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = 8 };
            if (body != null) { req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)); req.SetRequestHeader("Content-Type", "application/json"); }
            var op = req.SendWebRequest();
            while (!op.isDone) await Task.Yield();
            if (req.result != UnityWebRequest.Result.Success) throw new Exception(req.error);
            return req.downloadHandler.text;
        }

        static string Esc(string s) => (s ?? "").Replace("\\", "").Replace("\"", "");

        public static async Task Submit(string name)
        {
            try
            {
                var b = $"{{\"pid\":\"{Esc(Pid)}\",\"name\":\"{Esc(name)}\",\"xp\":{PlayerPrefs.GetInt("xp", 0)},\"wins\":{PlayerPrefs.GetInt("wins", 0)},\"kills\":{PlayerPrefs.GetInt("kills", 0)}}}";
                await Http("POST", "/api/score", b);
            }
            catch (Exception e) { Debug.LogWarning("[Duello] sıralama gönderilemedi: " + e.Message); }
        }

        public static async Task<bool> Fetch()
        {
            try
            {
                var txt = await Http("GET", "/api/top?pid=" + UnityWebRequest.EscapeURL(Pid));
                if (Json.Read(txt) is not Dictionary<string, object> m) { Error = "Sıralama okunamadı."; return false; }
                Top.Clear();
                foreach (var o in m.L("top") ?? new List<object>()) if (o is Dictionary<string, object> r) Top.Add(ToRow(r));
                Mine = m.TryGetValue("me", out var me) && me is Dictionary<string, object> md ? ToRow(md) : null;
                Total = m.I("total"); Error = ""; return true;
            }
            catch (Exception e) { Error = "Sunucuya bağlanılamadı."; Debug.LogWarning("[Duello] sıralama alınamadı: " + e.Message); return false; }
        }

        static Row ToRow(Dictionary<string, object> r) => new()
        { Rank = r.I("rank"), Name = r.S("name") ?? "?", Lvl = r.I("lvl", 1), Xp = r.I("xp"), Wins = r.I("wins"), Kills = r.I("kills"), Me = r.B("me") };
    }
}
