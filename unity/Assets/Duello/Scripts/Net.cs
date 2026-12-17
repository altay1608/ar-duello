// Oyun sunucusuna (web sürümüyle aynı) WebSocket bağlantısı. Mesajlar ana iş parçacığında işlenir.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Duello
{
    public class Net : MonoBehaviour
    {
        public const string Url = "wss://ar.89-28-202-112.sslip.io/ws";
        public event Action<Dictionary<string, object>> OnMessage;
        public event Action<string> OnClosed;
        public bool Connected => m_Ws != null && m_Ws.State == WebSocketState.Open;

        ClientWebSocket m_Ws; CancellationTokenSource m_Cts;
        readonly ConcurrentQueue<string> m_In = new();
        readonly ConcurrentQueue<string> m_Events = new();

        public async Task<bool> Connect()
        {
            if (Connected) return true;
            Close();
            m_Ws = new ClientWebSocket(); m_Cts = new CancellationTokenSource();
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(m_Cts.Token); timeout.CancelAfter(8000);
                await m_Ws.ConnectAsync(new Uri(Url), timeout.Token);
                _ = Task.Run(() => Receive(m_Ws, m_Cts.Token));
                return true;
            }
            catch (Exception e) { Debug.LogWarning("[Duello] bağlantı: " + e.Message); return false; }
        }

        async Task Receive(ClientWebSocket ws, CancellationToken ct)
        {
            var buf = new byte[8192]; var sb = new StringBuilder();
            try
            {
                while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
                {
                    var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), ct);
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    sb.Append(Encoding.UTF8.GetString(buf, 0, r.Count));
                    if (r.EndOfMessage) { m_In.Enqueue(sb.ToString()); sb.Clear(); }
                }
            }
            catch (Exception e) { if (!ct.IsCancellationRequested) m_Events.Enqueue(e.Message); return; }
            if (!ct.IsCancellationRequested) m_Events.Enqueue("kapandı");
        }

        public void Send(Dictionary<string, object> m)
        {
            if (!Connected) return;
            var bytes = Encoding.UTF8.GetBytes(Json.Write(m));
            _ = m_Ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, m_Cts.Token);
        }

        public void Send(string t, params (string, object)[] kv)
        {
            var m = new Dictionary<string, object> { ["t"] = t };
            foreach (var (k, v) in kv) m[k] = v;
            Send(m);
        }

        void Update()
        {
            while (m_In.TryDequeue(out var s))
            {
                if (Json.Read(s) is Dictionary<string, object> m) { try { OnMessage?.Invoke(m); } catch (Exception e) { Debug.LogException(e); } }
            }
            while (m_Events.TryDequeue(out var e)) OnClosed?.Invoke(e);
        }

        public void Close()
        {
            try { m_Cts?.Cancel(); } catch { }
            try { m_Ws?.Dispose(); } catch { }
            m_Ws = null;
        }

        void OnDestroy() => Close();
    }

    /// <summary>Küçük JSON okuyucu/yazıcı (sunucu mesajları için yeterli).</summary>
    public static class Json
    {
        public static object Read(string s) { int i = 0; try { return Val(s, ref i); } catch { return null; } }

        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static object Val(string s, ref int i)
        {
            Ws(s, ref i);
            var c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>(); i++; Ws(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i); var k = Str(s, ref i); Ws(s, ref i); i++; // :
                    d[k] = Val(s, ref i); Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    i++; return d;
                }
            }
            if (c == '[')
            {
                var l = new List<object>(); i++; Ws(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Val(s, ref i)); Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    i++; return l;
                }
            }
            if (c == '"') return Str(s, ref i);
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
        }

        static string Str(string s, ref int i)
        {
            var sb = new StringBuilder(); i++;
            while (s[i] != '"')
            {
                var c = s[i++];
                if (c != '\\') { sb.Append(c); continue; }
                var e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                    default: sb.Append(e); break;
                }
            }
            i++; return sb.ToString();
        }

        public static string Write(object o)
        {
            var sb = new StringBuilder(); W(sb, o); return sb.ToString();
        }

        static void W(StringBuilder sb, object o)
        {
            switch (o)
            {
                case null: sb.Append("null"); break;
                case string s:
                    sb.Append('"');
                    foreach (var c in s)
                    {
                        if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                        else if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                    }
                    sb.Append('"'); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case int n: sb.Append(n.ToString(CultureInfo.InvariantCulture)); break;
                case float f: sb.Append(f.ToString(CultureInfo.InvariantCulture)); break;
                case double d: sb.Append(d.ToString(CultureInfo.InvariantCulture)); break;
                case IDictionary<string, object> dict:
                    sb.Append('{'); var first = true;
                    foreach (var kv in dict) { if (!first) sb.Append(','); first = false; W(sb, kv.Key); sb.Append(':'); W(sb, kv.Value); }
                    sb.Append('}'); break;
                case System.Collections.IEnumerable list:
                    sb.Append('['); var f2 = true;
                    foreach (var x in list) { if (!f2) sb.Append(','); f2 = false; W(sb, x); }
                    sb.Append(']'); break;
                default: W(sb, o.ToString()); break;
            }
        }

        public static string S(this Dictionary<string, object> m, string k) => m.TryGetValue(k, out var v) && v != null ? v.ToString() : null;
        public static double N(this Dictionary<string, object> m, string k, double def = 0) => m.TryGetValue(k, out var v) && v is double d ? d : def;
        public static int I(this Dictionary<string, object> m, string k, int def = 0) => m.TryGetValue(k, out var v) && v is double d ? (int)d : def;
        public static bool B(this Dictionary<string, object> m, string k) => m.TryGetValue(k, out var v) && v is bool b && b;
        public static List<object> L(this Dictionary<string, object> m, string k) => m.TryGetValue(k, out var v) ? v as List<object> : null;
    }
}
