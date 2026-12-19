using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace DuApiCodexZh
{
    internal static class CdpBridge
    {
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer
        {
            MaxJsonLength = 16 * 1024 * 1024
        };

        private static int _nextCommandId = 100;

        public static async Task<List<CdpTarget>> ListTargetsAsync(int port, int timeoutMs)
        {
            string url = string.Format("http://127.0.0.1:{0}/json/list", port);
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Proxy = null; // Critical: never send localhost CDP through Clash/VPN system proxy
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.KeepAlive = false;

            Task<WebResponse> responseTask = req.GetResponseAsync();
            Task completed = await Task.WhenAny(responseTask, Task.Delay(timeoutMs)).ConfigureAwait(false);
            if (completed != responseTask)
            {
                try { req.Abort(); } catch { }
                throw new TimeoutException("CDP /json/list 请求超时");
            }

            using (WebResponse resp = await responseTask.ConfigureAwait(false))
            using (Stream stream = resp.GetResponseStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                string json = await reader.ReadToEndAsync().ConfigureAwait(false);
                return ParseTargets(json);
            }
        }

        public static async Task<List<CdpTarget>> WaitForTargetsAsync(int port, Func<CdpTarget, bool> predicate, int timeoutMs)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                try
                {
                    List<CdpTarget> all = await ListTargetsAsync(port, 1500).ConfigureAwait(false);
                    List<CdpTarget> matched = new List<CdpTarget>();
                    for (int i = 0; i < all.Count; i++)
                    {
                        CdpTarget t = all[i];
                        if (!string.IsNullOrWhiteSpace(t.WebSocketDebuggerUrl) && (predicate == null || predicate(t)))
                        {
                            matched.Add(t);
                        }
                    }
                    if (matched.Count > 0)
                    {
                        return matched;
                    }
                }
                catch
                {
                }
                await Task.Delay(250).ConfigureAwait(false);
            }
            return new List<CdpTarget>();
        }

        public static async Task<Dictionary<string, object>> SendCommandAsync(
            string wsUrl,
            string method,
            Dictionary<string, object> parameters,
            int timeoutMs)
        {
            int cmdId = Interlocked.Increment(ref _nextCommandId);
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["id"] = cmdId;
            payload["method"] = method;
            if (parameters != null)
            {
                payload["params"] = parameters;
            }

            string jsonOut = Serializer.Serialize(payload);
            byte[] outBytes = Encoding.UTF8.GetBytes(jsonOut);

            using (ClientWebSocket ws = new ClientWebSocket())
            using (CancellationTokenSource cts = new CancellationTokenSource(timeoutMs))
            {
                try { ws.Options.Proxy = null; } catch { }
                await ws.ConnectAsync(new Uri(wsUrl), cts.Token).ConfigureAwait(false);
                await ws.SendAsync(new ArraySegment<byte>(outBytes), WebSocketMessageType.Text, true, cts.Token).ConfigureAwait(false);

                while (ws.State == WebSocketState.Open && !cts.IsCancellationRequested)
                {
                    string text = await ReceiveFullMessageAsync(ws, cts.Token).ConfigureAwait(false);
                    if (string.IsNullOrEmpty(text))
                    {
                        continue;
                    }
                    Dictionary<string, object> msg = null;
                    try
                    {
                        msg = Serializer.Deserialize<Dictionary<string, object>>(text);
                    }
                    catch
                    {
                        continue;
                    }
                    if (msg == null)
                    {
                        continue;
                    }

                    object idObj;
                    if (msg.TryGetValue("id", out idObj) && idObj != null && Convert.ToInt32(idObj) == cmdId)
                    {
                        try
                        {
                            await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None).ConfigureAwait(false);
                        }
                        catch
                        {
                        }
                        return msg;
                    }
                }
            }

            throw new TimeoutException("CDP 指令超时: " + method);
        }

        public static async Task InstallNewDocumentScriptAsync(string wsUrl, string scriptSource, int timeoutMs)
        {
            try
            {
                await SendCommandAsync(wsUrl, "Page.enable", new Dictionary<string, object>(), timeoutMs).ConfigureAwait(false);
            }
            catch
            {
            }

            Dictionary<string, object> param = new Dictionary<string, object>();
            param["source"] = scriptSource;
            await SendCommandAsync(wsUrl, "Page.addScriptToEvaluateOnNewDocument", param, timeoutMs).ConfigureAwait(false);
        }

        public static async Task<string> EvaluateStringAsync(string wsUrl, string expression, bool awaitPromise, int timeoutMs)
        {
            Dictionary<string, object> param = new Dictionary<string, object>();
            param["expression"] = expression;
            param["returnByValue"] = true;
            param["awaitPromise"] = awaitPromise;

            Dictionary<string, object> resp = await SendCommandAsync(wsUrl, "Runtime.evaluate", param, timeoutMs).ConfigureAwait(false);
            return ExtractEvaluationValue(resp);
        }

        private static string ExtractEvaluationValue(Dictionary<string, object> response)
        {
            if (response == null)
            {
                return string.Empty;
            }

            object errObj;
            if (response.TryGetValue("error", out errObj) && errObj != null)
            {
                throw new InvalidOperationException("CDP error: " + Serializer.Serialize(errObj));
            }

            object resObj;
            if (!response.TryGetValue("result", out resObj))
            {
                return string.Empty;
            }

            Dictionary<string, object> resDict = resObj as Dictionary<string, object>;
            if (resDict == null)
            {
                return string.Empty;
            }

            object excObj;
            if (resDict.TryGetValue("exceptionDetails", out excObj) && excObj != null)
            {
                throw new InvalidOperationException("JS exception: " + Serializer.Serialize(excObj));
            }

            object innerObj;
            if (!resDict.TryGetValue("result", out innerObj))
            {
                return string.Empty;
            }

            Dictionary<string, object> innerDict = innerObj as Dictionary<string, object>;
            if (innerDict == null)
            {
                return string.Empty;
            }

            object valObj;
            if (innerDict.TryGetValue("value", out valObj) && valObj != null)
            {
                return Convert.ToString(valObj);
            }
            return string.Empty;
        }

        private static async Task<string> ReceiveFullMessageAsync(ClientWebSocket ws, CancellationToken ct)
        {
            byte[] buffer = new byte[16384];
            using (MemoryStream ms = new MemoryStream())
            {
                while (true)
                {
                    WebSocketReceiveResult r = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct).ConfigureAwait(false);
                    if (r.MessageType == WebSocketMessageType.Close)
                    {
                        return string.Empty;
                    }
                    if (r.Count > 0)
                    {
                        ms.Write(buffer, 0, r.Count);
                    }
                    if (r.EndOfMessage)
                    {
                        break;
                    }
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        private static List<CdpTarget> ParseTargets(string json)
        {
            List<CdpTarget> list = new List<CdpTarget>();
            if (string.IsNullOrWhiteSpace(json))
            {
                return list;
            }

            object[] rawItems = Serializer.Deserialize<object[]>(json);
            if (rawItems == null)
            {
                return list;
            }

            for (int i = 0; i < rawItems.Length; i++)
            {
                Dictionary<string, object> d = rawItems[i] as Dictionary<string, object>;
                if (d == null)
                {
                    continue;
                }
                list.Add(new CdpTarget
                {
                    Id = GetStr(d, "id"),
                    Type = GetStr(d, "type"),
                    Title = GetStr(d, "title"),
                    Url = GetStr(d, "url"),
                    WebSocketDebuggerUrl = GetStr(d, "webSocketDebuggerUrl")
                });
            }
            return list;
        }

        private static string GetStr(Dictionary<string, object> dict, string key)
        {
            object v;
            if (dict != null && dict.TryGetValue(key, out v) && v != null)
            {
                return Convert.ToString(v);
            }
            return string.Empty;
        }
    }
}
