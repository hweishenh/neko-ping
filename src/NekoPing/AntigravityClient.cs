using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace NekoPing
{
    /// <summary>
    /// Connects to Antigravity's documented local ConversationService HTTP+JSON API
    /// (using the in-memory LS address & CSRF token passed by Antigravity hooks),
    /// tracks local 5h/weekly turn activity, and reads optional external quota.json telemetry.
    /// </summary>
    public class AntigravityClient
    {
        private readonly object _lock = new object();
        private string _lsAddress = "";
        private string _csrfToken = "";
        private readonly Dictionary<string, ConversationEntry> _hookTracked = new Dictionary<string, ConversationEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, bool> _subagentCache = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private QuotaSnapshot _cachedAgyQuota;
        private DateTime _cachedAgyQuotaAtUtc = DateTime.MinValue;
        private DateTime _lastAgyAttemptAtUtc = DateTime.MinValue;
        private volatile bool _isRefreshingQuota = false;
        private volatile bool _hasLiveSyncThisSession = false;

        public event Action<QuotaSnapshot> QuotaRefreshed;

        public bool IsRefreshingQuota { get { return _isRefreshingQuota; } }
        public bool HasLiveSyncThisSession { get { return _hasLiveSyncThisSession; } }

        private static string UsageLogPath
        {
            get { return Path.Combine(ConfigManager.UserDataDir, "usage-log.json"); }
        }

        private static string ExternalQuotaPath
        {
            get { return Path.Combine(ConfigManager.UserDataDir, "quota.json"); }
        }

        private static string QuotaCachePath
        {
            get { return Path.Combine(ConfigManager.UserDataDir, "quota-cache.json"); }
        }

        public AntigravityClient()
        {
            UpdateSessionCredentials(
                Environment.GetEnvironmentVariable("ANTIGRAVITY_LS_ADDRESS"),
                Environment.GetEnvironmentVariable("ANTIGRAVITY_CSRF_TOKEN"));
            LoadPersistedQuotaCache();
        }

        public void UpdateSessionCredentials(string lsAddress, string csrfToken)
        {
            lock (_lock)
            {
                if (!string.IsNullOrWhiteSpace(lsAddress)) _lsAddress = lsAddress.Trim();
                if (!string.IsNullOrWhiteSpace(csrfToken)) _csrfToken = csrfToken.Trim();
            }
        }

        public void RecordHookActivity(NekoEvent evt, IList<string> targetProcesses)
        {
            if (evt == null) return;
            UpdateSessionCredentials(evt.LsAddress, evt.LsCsrfToken);

            string cmd = (evt.Command ?? "notify").Trim().ToLowerInvariant();
            if (cmd == "notify")
            {
                AppendLocalTurnTimestamp();
            }

            if (string.IsNullOrWhiteSpace(evt.ConversationId)) return;
            if (IsSubagentCached(evt.ConversationId, evt.TranscriptPath)) return;

            string liveWinTitle = GetPrimaryWindowTitle(targetProcesses);

            lock (_lock)
            {
                ConversationEntry entry;
                if (!_hookTracked.TryGetValue(evt.ConversationId, out entry))
                {
                    entry = new ConversationEntry();
                    entry.Id = evt.ConversationId;
                    _hookTracked[evt.ConversationId] = entry;
                }

                entry.UpdatedAtUtc = DateTime.UtcNow;
                if (!string.IsNullOrWhiteSpace(evt.TranscriptPath))
                {
                    entry.TranscriptPath = evt.TranscriptPath;
                }

                // Prefer Antigravity's auto-generated title, avoiding assigning the same active window title to two distinct conversations
                bool winTitleTakenByOther = false;
                if (!string.IsNullOrWhiteSpace(liveWinTitle))
                {
                    foreach (KeyValuePair<string, ConversationEntry> other in _hookTracked)
                    {
                        if (!string.Equals(other.Key, evt.ConversationId, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(other.Value.Title, liveWinTitle, StringComparison.OrdinalIgnoreCase))
                        {
                            winTitleTakenByOther = true;
                            break;
                        }
                    }
                }

                if (!string.IsNullOrWhiteSpace(liveWinTitle) && !winTitleTakenByOther &&
                    (string.IsNullOrWhiteSpace(entry.Title) || IsFallbackTitle(entry.Title)))
                {
                    entry.Title = liveWinTitle;
                }
                else if (string.IsNullOrWhiteSpace(entry.Title))
                {
                    string fallback = CleanTitleFromUserInput(evt.Body);
                    if (!string.IsNullOrWhiteSpace(fallback))
                    {
                        entry.Title = fallback;
                    }
                    else if (!string.IsNullOrWhiteSpace(evt.Project))
                    {
                        entry.Title = evt.Project;
                    }
                    else
                    {
                        entry.Title = "当前 Antigravity 对话";
                    }
                }

                if (cmd == "session_start" || cmd == "turn_start")
                {
                    entry.RunState = "RUN_STATE_RUNNING";
                    entry.NeedsAttention = false;
                    entry.IsError = false;
                    entry.AttentionLabel = "";
                    entry.AttentionDetail = "";
                }
                else
                {
                    string kind = HookParser.NormalizeKind(evt.Kind);
                    if (kind == EventKind.Input)
                    {
                        entry.RunState = "RUN_STATE_RUNNING";
                        entry.NeedsAttention = true;
                        entry.IsError = false;
                        entry.AttentionLabel = "去处理 ↗";
                        entry.AttentionDetail = !string.IsNullOrWhiteSpace(evt.Body) ? evt.Body : evt.Title;
                    }
                    else if (kind == EventKind.Error)
                    {
                        entry.RunState = "RUN_STATE_IDLE";
                        entry.NeedsAttention = true;
                        entry.IsError = true;
                        entry.AttentionLabel = "看报错 ↗";
                        entry.AttentionDetail = !string.IsNullOrWhiteSpace(evt.Body) ? evt.Body : evt.Title;
                    }
                    else
                    {
                        entry.RunState = "RUN_STATE_IDLE";
                        entry.NeedsAttention = false;
                        entry.IsError = false;
                        entry.AttentionLabel = "";
                        entry.AttentionDetail = "";
                        if (!string.IsNullOrWhiteSpace(evt.Body))
                        {
                            entry.Summary = TrimOneLine(StripLeadingSlashCommand(evt.Body), 48);
                        }
                    }
                }
            }
        }

        private static string GetPrimaryWindowTitle(IList<string> targetProcesses)
        {
            IList<string> procs = (targetProcesses != null && targetProcesses.Count > 0)
                ? targetProcesses
                : new List<string> { "Antigravity" };
            List<string> titles = Win32Interop.GetTargetWindowTitles(procs);
            return titles.Count > 0 ? titles[0] : "";
        }

        private static bool IsFallbackTitle(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return true;
            string t = title.Trim();
            if (t == "当前 Antigravity 对话" || t == "未命名对话") return true;
            if (t.StartsWith("对话 ", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static string StripLeadingSlashCommand(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string s = text.Trim();
            while (s.StartsWith("/"))
            {
                int sp = s.IndexOfAny(new char[] { ' ', '\t', '\r', '\n' });
                if (sp < 0) return "";
                s = s.Substring(sp).TrimStart();
            }
            return s;
        }

        private static string CleanTitleFromUserInput(string raw)
        {
            string s = StripLeadingSlashCommand(raw);
            if (string.IsNullOrWhiteSpace(s)) return "";
            return TrimOneLine(s, 26);
        }

        public void MarkConversationHandled(string conversationId)
        {
            if (string.IsNullOrWhiteSpace(conversationId)) return;
            lock (_lock)
            {
                ConversationEntry entry;
                if (_hookTracked.TryGetValue(conversationId, out entry))
                {
                    entry.NeedsAttention = false;
                    entry.IsError = false;
                    entry.AttentionLabel = "";
                }
            }
        }

        public List<ConversationEntry> FetchConversations(int maxItems, IList<string> targetProcesses)
        {
            string addr;
            string token;
            lock (_lock)
            {
                addr = _lsAddress;
                token = _csrfToken;
            }

            List<ConversationEntry> liveList = new List<ConversationEntry>();
            if (!string.IsNullOrWhiteSpace(addr) && !string.IsNullOrWhiteSpace(token))
            {
                liveList = QueryConversationService(addr, token, Math.Max(8, maxItems));
            }

            Dictionary<string, ConversationEntry> merged = new Dictionary<string, ConversationEntry>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < liveList.Count; i++)
            {
                merged[liveList[i].Id] = liveList[i];
            }

            IList<string> procs = (targetProcesses != null && targetProcesses.Count > 0)
                ? targetProcesses
                : new List<string> { "Antigravity" };
            List<string> openWindowTitles = Win32Interop.GetTargetWindowTitles(procs);
            string primaryWinTitle = openWindowTitles.Count > 0 ? openWindowTitles[0] : "";

            lock (_lock)
            {
                foreach (KeyValuePair<string, ConversationEntry> kv in _hookTracked)
                {
                    ConversationEntry tracked = kv.Value;
                    if (IsSubagentCached(tracked.Id, tracked.TranscriptPath))
                    {
                        continue;
                    }
                    ConversationEntry existing;
                    if (merged.TryGetValue(kv.Key, out existing))
                    {
                        // Sync Antigravity's full generated title back into local cache
                        if (!string.IsNullOrWhiteSpace(existing.Title) && !IsFallbackTitle(existing.Title))
                        {
                            tracked.Title = existing.Title;
                        }
                        if (!string.IsNullOrWhiteSpace(tracked.TranscriptPath) && string.IsNullOrWhiteSpace(existing.TranscriptPath))
                        {
                            existing.TranscriptPath = tracked.TranscriptPath;
                        }
                        if (tracked.NeedsAttention)
                        {
                            existing.NeedsAttention = true;
                            existing.IsError = tracked.IsError;
                            existing.AttentionLabel = tracked.AttentionLabel;
                            if (!string.IsNullOrWhiteSpace(tracked.AttentionDetail))
                            {
                                existing.AttentionDetail = tracked.AttentionDetail;
                            }
                        }
                    }
                    else
                    {
                        // Upgrade placeholder titles using Antigravity's live generated window title
                        if (!string.IsNullOrWhiteSpace(primaryWinTitle) &&
                            (IsFallbackTitle(tracked.Title) || (_hookTracked.Count == 1 && openWindowTitles.Count == 1)))
                        {
                            tracked.Title = primaryWinTitle;
                        }
                        // Demote stale running entries if no hook/transcript update for > 3 minutes
                        if (string.Equals(tracked.RunState, "RUN_STATE_RUNNING", StringComparison.OrdinalIgnoreCase) &&
                            !tracked.NeedsAttention &&
                            (DateTime.UtcNow - tracked.UpdatedAtUtc).TotalMinutes > 3.0)
                        {
                            tracked.RunState = "RUN_STATE_IDLE";
                        }
                        merged[kv.Key] = tracked;
                    }
                }
            }

            // Keep only genuinely active conversations: needing attention, currently running, or open in a visible window
            List<ConversationEntry> all = new List<ConversationEntry>();
            foreach (ConversationEntry e in merged.Values)
            {
                if (IsSubagentCached(e.Id, e.TranscriptPath)) continue;
                bool isRunning = string.Equals(e.RunState, "RUN_STATE_RUNNING", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(e.RunState, "RUN_STATE_CANCELLING", StringComparison.OrdinalIgnoreCase);
                bool matchesOpenWindow = MatchesAnyWindowTitle(e.Title, openWindowTitles);

                if (e.NeedsAttention || isRunning || matchesOpenWindow)
                {
                    all.Add(e);
                }
            }

            // Include any open Antigravity windows not yet represented in `all`
            // (If there is 1 open window and 1 active conversation whose title wasn't matched yet, sync its title instead of duplicating)
            if (openWindowTitles.Count == 1 && all.Count == 1 && !MatchesAnyWindowTitle(all[0].Title, openWindowTitles))
            {
                if (IsFallbackTitle(all[0].Title) || string.IsNullOrWhiteSpace(all[0].Title))
                {
                    all[0].Title = openWindowTitles[0];
                }
            }
            else
            {
                for (int i = 0; i < openWindowTitles.Count; i++)
                {
                    string winTitle = openWindowTitles[i];
                    if (string.IsNullOrWhiteSpace(winTitle)) continue;

                    bool alreadyRepresented = false;
                    for (int j = 0; j < all.Count; j++)
                    {
                        if (TitlesLikelyMatch(all[j].Title, winTitle))
                        {
                            alreadyRepresented = true;
                            break;
                        }
                    }

                    if (!alreadyRepresented)
                    {
                        ConversationEntry winEntry = new ConversationEntry();
                        winEntry.Id = "";
                        winEntry.Title = winTitle;
                        winEntry.Summary = "";
                        winEntry.RunState = "RUN_STATE_IDLE";
                        winEntry.UpdatedAtUtc = DateTime.UtcNow.AddSeconds(-i);
                        all.Add(winEntry);
                    }
                }
            }

            // Sort priority: NeedsAttention > RUN_STATE_RUNNING > most recently updated
            all.Sort(delegate(ConversationEntry a, ConversationEntry b)
            {
                int pa = GetSortRank(a);
                int pb = GetSortRank(b);
                if (pa != pb) return pb.CompareTo(pa);
                return b.UpdatedAtUtc.CompareTo(a.UpdatedAtUtc);
            });

            if (all.Count > maxItems)
            {
                all.RemoveRange(maxItems, all.Count - maxItems);
            }

            // Enrich each visible row with real context-window token usage from its documented transcript.jsonl
            for (int i = 0; i < all.Count; i++)
            {
                PopulateContextUsage(all[i]);
            }

            return all;
        }

        private bool IsSubagentCached(string conversationId, string transcriptPath)
        {
            if (string.IsNullOrWhiteSpace(conversationId)) return false;
            lock (_lock)
            {
                bool cached;
                if (_subagentCache.TryGetValue(conversationId, out cached))
                {
                    return cached;
                }
            }
            bool isSub = HookParser.IsSubagentTranscript(transcriptPath, conversationId);
            lock (_lock)
            {
                _subagentCache[conversationId] = isSub;
            }
            return isSub;
        }

        private static bool MatchesAnyWindowTitle(string title, List<string> openWindowTitles)
        {
            if (string.IsNullOrWhiteSpace(title) || openWindowTitles == null || openWindowTitles.Count == 0) return false;
            for (int i = 0; i < openWindowTitles.Count; i++)
            {
                if (TitlesLikelyMatch(title, openWindowTitles[i])) return true;
            }
            return false;
        }

        private static bool TitlesLikelyMatch(string a, string b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
            string sa = a.Trim().TrimEnd('.', '…').Trim();
            string sb = b.Trim().TrimEnd('.', '…').Trim();
            if (sa.Length < 4 || sb.Length < 4) return string.Equals(sa, sb, StringComparison.OrdinalIgnoreCase);
            return sa.StartsWith(sb, StringComparison.OrdinalIgnoreCase) ||
                   sb.StartsWith(sa, StringComparison.OrdinalIgnoreCase);
        }

        public static void PopulateContextUsage(ConversationEntry entry)
        {
            if (entry == null) return;
            try
            {
                string path = ResolveTranscriptPath(entry);
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

                // Also detect recent live transcript writes for window-only / running status accuracy
                DateTime lastWriteUtc = File.GetLastWriteTimeUtc(path);
                if ((DateTime.UtcNow - lastWriteUtc).TotalSeconds < 20 &&
                    !entry.NeedsAttention &&
                    string.Equals(entry.RunState, "RUN_STATE_IDLE", StringComparison.OrdinalIgnoreCase))
                {
                    // Keep actual hook/LS runState authoritative; only update timestamp
                }

                string tail = ReadFileTailUtf8(path, 49152);
                if (string.IsNullOrEmpty(tail)) return;

                string[] lines = tail.Replace("\r\n", "\n").Split('\n');
                for (int i = lines.Length - 1; i >= 0; i--)
                {
                    string line = lines[i];
                    if (string.IsNullOrWhiteSpace(line) || line.IndexOf("\"input_tokens\"", StringComparison.Ordinal) < 0)
                    {
                        continue;
                    }

                    long inputTok = ExtractJsonLong(line, "input_tokens");
                    long cacheReadTok = ExtractJsonLong(line, "cache_read_tokens");
                    long cacheCreateTok = ExtractJsonLong(line, "cache_creation_input_tokens");
                    long outputTok = ExtractJsonLong(line, "output_tokens");
                    long totalUsed = inputTok + cacheReadTok + cacheCreateTok + outputTok;
                    if (totalUsed <= 0) continue;

                    string model = ExtractJsonString(line, "model");
                    long limit = EstimateContextWindowLimit(model);

                    entry.HasContextUsage = true;
                    entry.ContextUsedTokens = totalUsed;
                    entry.ContextLimitTokens = limit;
                    entry.ContextUsedPercent = Math.Max(0.0, Math.Min(100.0, (totalUsed * 100.0) / (double)limit));
                    return;
                }
            }
            catch
            {
            }
        }

        private static string ResolveTranscriptPath(ConversationEntry entry)
        {
            if (!string.IsNullOrWhiteSpace(entry.TranscriptPath) && File.Exists(entry.TranscriptPath))
            {
                return entry.TranscriptPath;
            }

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(entry.Id))
            {
                string desktopPath = Path.Combine(home, ".gemini", "antigravity", "brain", entry.Id, ".system_generated", "logs", "transcript.jsonl");
                if (File.Exists(desktopPath)) return desktopPath;

                string idePath = Path.Combine(home, ".gemini", "antigravity-ide", "brain", entry.Id, ".system_generated", "logs", "transcript.jsonl");
                if (File.Exists(idePath)) return idePath;

                string cliPath = Path.Combine(home, ".gemini", "antigravity-cli", "brain", entry.Id, ".system_generated", "logs", "transcript.jsonl");
                if (File.Exists(cliPath)) return cliPath;
            }
            return null;
        }

        private static string ReadFileTailUtf8(string path, int maxBytes)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long len = fs.Length;
                if (len <= 0) return "";
                int toRead = (int)Math.Min(len, maxBytes);
                fs.Seek(len - toRead, SeekOrigin.Begin);
                byte[] buf = new byte[toRead];
                int read = 0;
                while (read < toRead)
                {
                    int n = fs.Read(buf, read, toRead - read);
                    if (n <= 0) break;
                    read += n;
                }
                return Encoding.UTF8.GetString(buf, 0, read);
            }
        }

        private static long ExtractJsonLong(string line, string fieldName)
        {
            Match m = Regex.Match(line, "\"" + fieldName + "\"\\s*:\\s*(\\d+)");
            if (m.Success)
            {
                long v;
                if (long.TryParse(m.Groups[1].Value, out v)) return v;
            }
            return 0;
        }

        private static string ExtractJsonString(string line, string fieldName)
        {
            Match m = Regex.Match(line, "\"" + fieldName + "\"\\s*:\\s*\"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value : "";
        }

        private static long EstimateContextWindowLimit(string model)
        {
            string m = (model ?? "").Trim().ToLowerInvariant();
            if (m.Contains("claude")) return 200000;
            if (m.Contains("gpt") || m.Contains("o3") || m.Contains("o4")) return 200000;
            if (m.Contains("gemini-2") || m.Contains("gemini-1.5")) return 1000000;
            // Antigravity Gemini 4 Neon / Carbon / Hydrogen / Argon auto-compaction ceiling = 512K tokens
            return 512000;
        }

        private static int GetSortRank(ConversationEntry e)
        {
            if (e == null) return 0;
            if (e.NeedsAttention) return 3;
            if (string.Equals(e.RunState, "RUN_STATE_RUNNING", StringComparison.OrdinalIgnoreCase)) return 2;
            return 1;
        }

        private static List<ConversationEntry> QueryConversationService(string lsAddress, string csrfToken, int pageSize)
        {
            List<ConversationEntry> results = new List<ConversationEntry>();
            try
            {
                ServicePointManager.Expect100Continue = false;
                string hostAddr = lsAddress.Trim();
                if (hostAddr.StartsWith("localhost:", StringComparison.OrdinalIgnoreCase))
                {
                    hostAddr = "127.0.0.1:" + hostAddr.Substring("localhost:".Length);
                }
                string url = "http://" + hostAddr + "/product.v1.ConversationService/ListConversations";
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "POST";
                req.Proxy = null;
                req.KeepAlive = false;
                req.ContentType = "application/json";
                req.Headers.Add("Connect-Protocol-Version", "1");
                req.Headers.Add("x-antigravity-csrf-token", csrfToken);
                req.Timeout = 1500;
                req.ReadWriteTimeout = 1500;

                string body = string.Format("{{\"pageSize\":{0},\"includeArchived\":false}}", pageSize);
                byte[] bytes = Encoding.UTF8.GetBytes(body);
                req.ContentLength = bytes.Length;
                using (Stream reqStream = req.GetRequestStream())
                {
                    reqStream.Write(bytes, 0, bytes.Length);
                }

                string respJson;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    respJson = sr.ReadToEnd();
                }

                Dictionary<string, object> root = JsonUtil.DeserializeDict(respJson);
                if (root == null) return results;

                object convsObj;
                if (!root.TryGetValue("conversations", out convsObj) || !(convsObj is IList))
                {
                    return results;
                }

                IList convs = (IList)convsObj;
                for (int i = 0; i < convs.Count; i++)
                {
                    Dictionary<string, object> c = convs[i] as Dictionary<string, object>;
                    if (c == null) continue;

                    ConversationEntry entry = new ConversationEntry();
                    entry.Id = GetStr(c, "id");
                    if (string.IsNullOrWhiteSpace(entry.Id)) continue;

                    Dictionary<string, object> meta = GetDict(c, "metadata");
                    if (meta != null && !string.IsNullOrWhiteSpace(GetStr(meta, "parentConversationId")))
                    {
                        continue;
                    }

                    Dictionary<string, object> ann = GetDict(c, "annotations");
                    Dictionary<string, object> state = GetDict(c, "state");

                    string title = GetStr(ann, "title");
                    string summary = StripLeadingSlashCommand(GetStr(state, "summary"));
                    entry.Title = !string.IsNullOrWhiteSpace(title)
                        ? title.Trim()
                        : (!string.IsNullOrWhiteSpace(summary) ? TrimOneLine(summary, 30) : "未命名对话");
                    entry.Summary = TrimOneLine(summary, 48);
                    if (string.Equals(entry.Summary, entry.Title, StringComparison.OrdinalIgnoreCase))
                    {
                        entry.Summary = "";
                    }
                    entry.RunState = GetStr(state, "runState");
                    if (string.IsNullOrWhiteSpace(entry.RunState)) entry.RunState = "RUN_STATE_IDLE";

                    string updateStr = GetStr(state, "updateTime");
                    DateTime parsedDt;
                    if (!string.IsNullOrWhiteSpace(updateStr) && DateTime.TryParse(updateStr, out parsedDt))
                    {
                        entry.UpdatedAtUtc = parsedDt.ToUniversalTime();
                    }
                    else
                    {
                        entry.UpdatedAtUtc = DateTime.UtcNow.AddMinutes(-i);
                    }

                    results.Add(entry);
                }
            }
            catch
            {
                // Fail gracefully if Antigravity LS isn't reachable yet
            }
            return results;
        }

        public bool IsQuotaCacheStale()
        {
            lock (_lock)
            {
                if (_cachedAgyQuota == null) return true;
                if (_cachedAgyQuota.IsCachedStale || !_cachedAgyQuota.HasExternalQuota)
                {
                    // Avoid hammering agy on rapid repeated hovers, but retry promptly after boot/VPN reconnect
                    return (DateTime.UtcNow - _lastAgyAttemptAtUtc).TotalSeconds >= 10.0;
                }
                return (DateTime.UtcNow - _cachedAgyQuotaAtUtc).TotalSeconds >= 60.0;
            }
        }

        public QuotaSnapshot ReadQuotaSnapshotCachedOnly()
        {
            QuotaSnapshot snap = BuildLocalAndFileQuotaSnapshot();
            if (snap.HasExternalQuota) return snap;

            QuotaSnapshot cached = null;
            lock (_lock)
            {
                cached = _cachedAgyQuota;
            }

            if (cached != null)
            {
                snap.AgyCliFound = cached.AgyCliFound;
                snap.NeedsLogin = cached.NeedsLogin;
                if (cached.HasExternalQuota)
                {
                    CopyQuotaFields(cached, snap);
                }
            }
            else
            {
                snap.AgyCliFound = !string.IsNullOrEmpty(FindOfficialAgyCliPath());
            }
            snap.IsRefreshing = _isRefreshingQuota;
            return snap;
        }

        public QuotaSnapshot RefreshQuotaNow()
        {
            return RefreshQuotaNow(false);
        }

        public QuotaSnapshot RefreshQuotaNow(bool force)
        {
            if (_isRefreshingQuota)
            {
                return ReadQuotaSnapshotCachedOnly();
            }
            _isRefreshingQuota = true;
            QuotaSnapshot result = null;
            try
            {
                result = ReadQuotaSnapshot(force);
                return result;
            }
            finally
            {
                _isRefreshingQuota = false;
                if (result != null)
                {
                    result.IsRefreshing = false;
                    Action<QuotaSnapshot> handler = QuotaRefreshed;
                    if (handler != null)
                    {
                        try { handler(result); } catch { }
                    }
                }
            }
        }

        private QuotaSnapshot BuildLocalAndFileQuotaSnapshot()
        {
            QuotaSnapshot snap = new QuotaSnapshot();

            // 1. Read local real turn counts (5h & 7d rolling windows)
            try
            {
                List<long> stamps = LoadUsageTimestamps();
                long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                long fiveH = nowMs - (5L * 3600L * 1000L);
                long sevenD = nowMs - (7L * 24L * 3600L * 1000L);
                for (int i = 0; i < stamps.Count; i++)
                {
                    if (stamps[i] >= sevenD) snap.LocalWeeklyTurns++;
                    if (stamps[i] >= fiveH) snap.LocalFiveHourTurns++;
                }
            }
            catch
            {
            }

            // 2. Check optional external quota.json telemetry (user-provided or script-synced)
            try
            {
                if (File.Exists(ExternalQuotaPath))
                {
                    string raw = File.ReadAllText(ExternalQuotaPath, Encoding.UTF8);
                    QuotaSnapshot ext = ParseQuotaJsonPayload(raw, "quota.json");
                    if (ext != null && ext.HasExternalQuota)
                    {
                        CopyQuotaFields(ext, snap);
                    }
                }
            }
            catch
            {
            }

            return snap;
        }

        public QuotaSnapshot ReadQuotaSnapshot()
        {
            return ReadQuotaSnapshot(false);
        }

        public QuotaSnapshot ReadQuotaSnapshot(bool force)
        {
            QuotaSnapshot snap = BuildLocalAndFileQuotaSnapshot();
            if (snap.HasExternalQuota)
            {
                return snap;
            }

            // 3. Official documented Antigravity CLI (`agy usage --json`) with smart cache
            QuotaSnapshot cliQuota = TryReadOfficialAgyCliQuota(force);
            if (cliQuota != null)
            {
                snap.AgyCliFound = cliQuota.AgyCliFound;
                snap.NeedsLogin = cliQuota.NeedsLogin;
                if (cliQuota.HasExternalQuota)
                {
                    CopyQuotaFields(cliQuota, snap);
                }
            }

            return snap;
        }

        private static void CopyQuotaFields(QuotaSnapshot src, QuotaSnapshot dst)
        {
            dst.HasExternalQuota = src.HasExternalQuota;
            dst.AgyCliFound = src.AgyCliFound || dst.AgyCliFound;
            dst.IsCachedStale = src.IsCachedStale;
            dst.NeedsLogin = src.NeedsLogin;
            dst.LastSyncedUtcMs = src.LastSyncedUtcMs;
            dst.SourceLabel = src.SourceLabel;
            dst.Groups = src.Groups ?? new List<QuotaBucket>();
            dst.FiveHourRemainingPercent = src.FiveHourRemainingPercent;
            dst.FiveHourResetText = src.FiveHourResetText;
            dst.WeeklyRemainingPercent = src.WeeklyRemainingPercent;
            dst.WeeklyResetText = src.WeeklyResetText;
        }

        private static string FindOfficialAgyCliPath()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] candidates = new string[]
            {
                Path.Combine(localApp, "agy", "bin", "agy.exe"),
                Path.Combine(localApp, "agy", "bin", "agy.cmd"),
                Path.Combine(userProfile, ".local", "bin", "agy.exe"),
                Path.Combine(userProfile, ".local", "bin", "agy.cmd")
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i]))
                {
                    return candidates[i];
                }
            }

            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            string[] dirs = pathEnv.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < dirs.Length; i++)
            {
                string dir = dirs[i].Trim().Trim('"');
                if (string.IsNullOrEmpty(dir)) continue;
                try
                {
                    string exe = Path.Combine(dir, "agy.exe");
                    if (File.Exists(exe)) return exe;
                    string cmd = Path.Combine(dir, "agy.cmd");
                    if (File.Exists(cmd)) return cmd;
                }
                catch
                {
                }
            }

            return null;
        }

        private class AgyExecResult
        {
            public int ExitCode;
            public string StdOut;
            public string StdErr;
            public bool TimedOut;
            public long ElapsedMs;
        }

        private QuotaSnapshot TryReadOfficialAgyCliQuota(bool force)
        {
            QuotaSnapshot previousGood = null;
            lock (_lock)
            {
                if (_cachedAgyQuota != null && _cachedAgyQuota.HasExternalQuota)
                {
                    previousGood = _cachedAgyQuota;
                }
                if (!force && _cachedAgyQuota != null)
                {
                    if (_cachedAgyQuota.HasExternalQuota && !_cachedAgyQuota.IsCachedStale)
                    {
                        if ((DateTime.UtcNow - _cachedAgyQuotaAtUtc).TotalSeconds < 60.0)
                        {
                            return _cachedAgyQuota;
                        }
                    }
                    else if ((DateTime.UtcNow - _lastAgyAttemptAtUtc).TotalSeconds < 8.0)
                    {
                        return _cachedAgyQuota;
                    }
                }
                _lastAgyAttemptAtUtc = DateTime.UtcNow;
            }

            QuotaSnapshot parsed = new QuotaSnapshot();
            string agyPath = FindOfficialAgyCliPath();
            if (!string.IsNullOrEmpty(agyPath))
            {
                parsed.AgyCliFound = true;
                // Disable Go 1.24+ ML-KEM post-quantum ClientHello by default so VPN TUN adapters
                // (which can drop >1500B fragmented TLS ClientHello packets) don't hit TLS handshake timeouts.
                AgyExecResult jsonRes = RunAgyCommand(agyPath, "usage --json", 20000, true);
                if (jsonRes.ExitCode != 0 && !string.IsNullOrEmpty(jsonRes.StdErr) &&
                    jsonRes.StdErr.IndexOf("GODEBUG", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // Future-proof fallback if a newer Go runtime ever removes tlsmlkem
                    jsonRes = RunAgyCommand(agyPath, "usage --json", 20000, false);
                }

                if (!string.IsNullOrWhiteSpace(jsonRes.StdOut))
                {
                    QuotaSnapshot fromJson = ParseQuotaJsonPayload(jsonRes.StdOut, "agy CLI");
                    if (fromJson != null && fromJson.HasExternalQuota)
                    {
                        fromJson.AgyCliFound = true;
                        fromJson.IsCachedStale = false;
                        fromJson.NeedsLogin = false;
                        fromJson.LastSyncedUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                        parsed = fromJson;
                    }
                    else
                    {
                        QuotaSnapshot fromText = ParseAgyUsagePlainText(jsonRes.StdOut);
                        if (fromText != null && fromText.HasExternalQuota)
                        {
                            fromText.AgyCliFound = true;
                            fromText.IsCachedStale = false;
                            fromText.NeedsLogin = false;
                            fromText.LastSyncedUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                            parsed = fromText;
                        }
                    }
                }

                // Only try plain `agy usage` if `usage --json` exited 0 (format mismatch), never double-wait on network failures
                if (!parsed.HasExternalQuota && jsonRes.ExitCode == 0 && !jsonRes.TimedOut)
                {
                    AgyExecResult textRes = RunAgyCommand(agyPath, "usage", 15000, true);
                    if (!string.IsNullOrWhiteSpace(textRes.StdOut))
                    {
                        QuotaSnapshot fromText = ParseAgyUsagePlainText(textRes.StdOut);
                        if (fromText != null && fromText.HasExternalQuota)
                        {
                            fromText.AgyCliFound = true;
                            fromText.IsCachedStale = false;
                            fromText.NeedsLogin = false;
                            fromText.LastSyncedUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                            parsed = fromText;
                        }
                    }
                }

                if (!parsed.HasExternalQuota)
                {
                    string combinedErr = ((jsonRes.StdErr ?? "") + " " + (jsonRes.StdOut ?? "")).ToLowerInvariant();
                    bool mentionsSignIn = combinedErr.Contains("please sign in") || combinedErr.Contains("not logged in");
                    // A genuine unauthenticated state returns quickly (< 5s). A >= 6s failure is a network/TLS timeout!
                    bool likelyTransientNetwork = jsonRes.TimedOut || jsonRes.ElapsedMs >= 5500;
                    if (mentionsSignIn && !likelyTransientNetwork && previousGood == null && !File.Exists(QuotaCachePath))
                    {
                        parsed.NeedsLogin = true;
                    }
                }
            }

            if (parsed.HasExternalQuota)
            {
                _hasLiveSyncThisSession = true;
                SavePersistedQuotaCache(parsed);
                lock (_lock)
                {
                    _cachedAgyQuota = parsed;
                    _cachedAgyQuotaAtUtc = DateTime.UtcNow;
                    return _cachedAgyQuota;
                }
            }

            // Preserve last known good quota (marked stale) rather than wiping the UI on transient boot/VPN hiccups
            if (previousGood != null && !parsed.NeedsLogin)
            {
                QuotaSnapshot preserved = new QuotaSnapshot();
                CopyQuotaFields(previousGood, preserved);
                preserved.AgyCliFound = parsed.AgyCliFound || previousGood.AgyCliFound;
                preserved.IsCachedStale = true;
                preserved.NeedsLogin = false;
                lock (_lock)
                {
                    _cachedAgyQuota = preserved;
                    return _cachedAgyQuota;
                }
            }

            lock (_lock)
            {
                _cachedAgyQuota = parsed;
                _cachedAgyQuotaAtUtc = DateTime.UtcNow;
                return _cachedAgyQuota;
            }
        }

        private void LoadPersistedQuotaCache()
        {
            try
            {
                if (!File.Exists(QuotaCachePath)) return;
                string raw = File.ReadAllText(QuotaCachePath, Encoding.UTF8);
                QuotaSnapshot cached = JsonUtil.Deserialize<QuotaSnapshot>(raw);
                if (cached == null || !cached.HasExternalQuota || cached.Groups == null || cached.Groups.Count == 0)
                {
                    return;
                }
                long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                if (cached.LastSyncedUtcMs > 0 && (nowMs - cached.LastSyncedUtcMs) > (24L * 3600L * 1000L))
                {
                    return;
                }
                cached.AgyCliFound = true;
                cached.IsCachedStale = true;
                cached.NeedsLogin = false;
                lock (_lock)
                {
                    _cachedAgyQuota = cached;
                    _cachedAgyQuotaAtUtc = DateTime.MinValue;
                }
            }
            catch
            {
            }
        }

        private static void SavePersistedQuotaCache(QuotaSnapshot snap)
        {
            if (snap == null || !snap.HasExternalQuota) return;
            try
            {
                if (!Directory.Exists(ConfigManager.UserDataDir))
                {
                    Directory.CreateDirectory(ConfigManager.UserDataDir);
                }
                File.WriteAllText(QuotaCachePath, JsonUtil.Serialize(snap), new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        private static string TryReadWindowsSystemProxyUrl()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", false))
                {
                    if (key == null) return "";
                    object enabledObj = key.GetValue("ProxyEnable");
                    int enabled = 0;
                    if (enabledObj is int) enabled = (int)enabledObj;
                    else if (enabledObj != null) int.TryParse(enabledObj.ToString(), out enabled);
                    if (enabled != 1) return "";

                    string server = key.GetValue("ProxyServer") as string;
                    if (string.IsNullOrWhiteSpace(server)) return "";
                    server = server.Trim();

                    // Handle protocol-specific format like "http=127.0.0.1:7890;https=127.0.0.1:7890"
                    if (server.Contains("="))
                    {
                        string[] parts = server.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                        string picked = "";
                        for (int i = 0; i < parts.Length; i++)
                        {
                            string p = parts[i].Trim();
                            if (p.StartsWith("https=", StringComparison.OrdinalIgnoreCase))
                            {
                                picked = p.Substring(6).Trim();
                                break;
                            }
                            if (string.IsNullOrEmpty(picked) && p.StartsWith("http=", StringComparison.OrdinalIgnoreCase))
                            {
                                picked = p.Substring(5).Trim();
                            }
                        }
                        server = picked;
                    }

                    if (string.IsNullOrWhiteSpace(server)) return "";
                    if (!server.Contains("://"))
                    {
                        server = "http://" + server;
                    }
                    return server;
                }
            }
            catch
            {
                return "";
            }
        }

        private static AgyExecResult RunAgyCommand(string agyPath, string args, int timeoutMs, bool disableGoMlkem)
        {
            AgyExecResult res = new AgyExecResult { ExitCode = -1, StdOut = "", StdErr = "" };
            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                if (agyPath.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) ||
                    agyPath.EndsWith(".bat", StringComparison.OrdinalIgnoreCase))
                {
                    psi.FileName = "cmd.exe";
                    psi.Arguments = string.Format("/c \"\"{0}\" {1}\"", agyPath, args);
                }
                else
                {
                    psi.FileName = agyPath;
                    psi.Arguments = args;
                }
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;

                if (disableGoMlkem)
                {
                    string existingGoDebug = Environment.GetEnvironmentVariable("GODEBUG") ?? "";
                    if (existingGoDebug.IndexOf("tlsmlkem=", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        psi.EnvironmentVariables["GODEBUG"] = string.IsNullOrWhiteSpace(existingGoDebug)
                            ? "tlsmlkem=0"
                            : (existingGoDebug.Trim().TrimEnd(',') + ",tlsmlkem=0");
                    }
                }

                // Go's net/http does not read Windows Internet Settings system proxy automatically.
                // Inherit enabled Windows system proxy into HTTPS_PROXY/HTTP_PROXY if unset.
                if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("HTTPS_PROXY")) &&
                    string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("https_proxy")))
                {
                    string sysProxy = TryReadWindowsSystemProxyUrl();
                    if (!string.IsNullOrEmpty(sysProxy))
                    {
                        psi.EnvironmentVariables["HTTPS_PROXY"] = sysProxy;
                        psi.EnvironmentVariables["HTTP_PROXY"] = sysProxy;
                    }
                }

                StringBuilder outBuf = new StringBuilder();
                StringBuilder errBuf = new StringBuilder();
                using (AutoResetEvent outDone = new AutoResetEvent(false))
                using (AutoResetEvent errDone = new AutoResetEvent(false))
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data == null)
                        {
                            try { outDone.Set(); } catch { }
                        }
                        else
                        {
                            outBuf.AppendLine(e.Data);
                        }
                    };
                    p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data == null)
                        {
                            try { errDone.Set(); } catch { }
                        }
                        else
                        {
                            errBuf.AppendLine(e.Data);
                        }
                    };

                    if (!p.Start())
                    {
                        res.ElapsedMs = sw.ElapsedMilliseconds;
                        return res;
                    }
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();

                    if (!p.WaitForExit(timeoutMs))
                    {
                        res.TimedOut = true;
                        try { p.Kill(); } catch { }
                        res.StdOut = outBuf.ToString();
                        res.StdErr = errBuf.ToString();
                        res.ElapsedMs = sw.ElapsedMilliseconds;
                        return res;
                    }

                    outDone.WaitOne(1000);
                    errDone.WaitOne(1000);
                    res.ExitCode = p.ExitCode;
                    res.StdOut = outBuf.ToString();
                    res.StdErr = errBuf.ToString();
                    res.ElapsedMs = sw.ElapsedMilliseconds;
                    return res;
                }
            }
            catch
            {
                res.ElapsedMs = sw.ElapsedMilliseconds;
                return res;
            }
        }

        public static QuotaSnapshot ParseQuotaJsonPayload(string json, string sourceLabel)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            string trimmed = json.Trim();

            object rawRoot = null;
            try
            {
                rawRoot = JsonUtil.CreateSerializer().Deserialize<object>(trimmed);
            }
            catch
            {
                return null;
            }
            if (rawRoot == null) return null;

            Dictionary<string, QuotaBucket> buckets = new Dictionary<string, QuotaBucket>(StringComparer.OrdinalIgnoreCase);

            IList rootArray = rawRoot as IList;
            if (rootArray != null)
            {
                ExtractBucketsFromList(rootArray, buckets);
            }
            else
            {
                Dictionary<string, object> root = rawRoot as Dictionary<string, object>;
                if (root == null) return null;

                // Shape 0: Official `agy usage --json` envelope: command.data.groups[].buckets[]
                Dictionary<string, object> cmdObj = GetDict(root, "command");
                if (cmdObj != null)
                {
                    Dictionary<string, object> cmdData = GetDict(cmdObj, "data");
                    if (cmdData != null)
                    {
                        object cmdGroupsObj;
                        if (cmdData.TryGetValue("groups", out cmdGroupsObj) && cmdGroupsObj is IList)
                        {
                            ExtractBucketsFromList((IList)cmdGroupsObj, buckets);
                        }
                    }
                }

                // Shape A: Explicit "groups" array (custom quota.json or structured CLI output)
                object groupsObj;
                if (buckets.Count == 0 && root.TryGetValue("groups", out groupsObj) && groupsObj is IList)
                {
                    ExtractBucketsFromList((IList)groupsObj, buckets);
                }

                // Shape B: Named model-group objects ("gemini", "claudeGpt", "claude_and_gpt", etc.)
                TryExtractNamedGroupObject(root, new string[] { "gemini", "geminiModels", "gemini_models" }, "Gemini 模型", buckets);
                TryExtractNamedGroupObject(root, new string[] { "claudeGpt", "claude_gpt", "claudeAndGpt", "claude_and_gpt", "claude" }, "Claude 与 GPT 模型", buckets);

                // Shape C: Official Antigravity statusline/CLI quota map ("quota": { "gemini-weekly": { remaining_fraction, reset_in_seconds } })
                object quotaObj;
                if (root.TryGetValue("quota", out quotaObj))
                {
                    if (quotaObj is Dictionary<string, object>)
                    {
                        ExtractBucketsFromKeyedMap((Dictionary<string, object>)quotaObj, buckets);
                    }
                    else if (quotaObj is IList)
                    {
                        ExtractBucketsFromList((IList)quotaObj, buckets);
                    }
                }

                // Shape D: Common array container keys ("quotas", "limits", "items", "models", "buckets", "entries")
                string[] listKeys = new string[] { "quotas", "limits", "items", "models", "buckets", "entries", "data" };
                for (int i = 0; i < listKeys.Length; i++)
                {
                    object arrObj;
                    if (root.TryGetValue(listKeys[i], out arrObj))
                    {
                        if (arrObj is IList)
                        {
                            ExtractBucketsFromList((IList)arrObj, buckets);
                        }
                        else if (arrObj is Dictionary<string, object>)
                        {
                            ExtractBucketsFromKeyedMap((Dictionary<string, object>)arrObj, buckets);
                        }
                    }
                }

                // Shape E: Top-level keyed map (e.g. { "gemini-weekly": {...}, "gemini-5h": {...} })
                if (buckets.Count == 0)
                {
                    ExtractBucketsFromKeyedMap(root, buckets);
                }

                // Shape F: Flat single-bucket fields (remaining or legacy used %)
                if (buckets.Count == 0)
                {
                    QuotaBucket flat = ExtractSingleGroupMetrics(root, "模型额度");
                    if (flat != null && (flat.HasWeekly || flat.HasFiveHour))
                    {
                        buckets[flat.GroupName] = flat;
                    }
                }
            }

            if (buckets.Count == 0) return null;

            QuotaSnapshot snap = new QuotaSnapshot();
            snap.HasExternalQuota = true;
            snap.SourceLabel = sourceLabel ?? "";

            // Deterministic nice order: Gemini first, then Claude & GPT, then others
            List<QuotaBucket> ordered = new List<QuotaBucket>(buckets.Values);
            ordered.Sort(delegate(QuotaBucket a, QuotaBucket b)
            {
                int ra = GetGroupOrder(a.GroupName);
                int rb = GetGroupOrder(b.GroupName);
                if (ra != rb) return ra.CompareTo(rb);
                return string.Compare(a.GroupName, b.GroupName, StringComparison.OrdinalIgnoreCase);
            });
            snap.Groups = ordered;

            QuotaBucket primary = ordered[0];
            snap.WeeklyRemainingPercent = primary.WeeklyRemainingPercent;
            snap.WeeklyResetText = primary.WeeklyResetText;
            snap.FiveHourRemainingPercent = primary.FiveHourRemainingPercent;
            snap.FiveHourResetText = primary.FiveHourResetText;
            return snap;
        }

        private static int GetGroupOrder(string groupName)
        {
            string g = (groupName ?? "").ToLowerInvariant();
            if (g.Contains("gemini")) return 0;
            if (g.Contains("claude") || g.Contains("gpt")) return 1;
            return 2;
        }

        private static string NormalizeGroupName(string raw)
        {
            string s = (raw ?? "").Trim();
            string lower = s.ToLowerInvariant();
            if (string.IsNullOrEmpty(lower)) return "模型额度";
            if (lower.Contains("gemini")) return "Gemini 模型";
            if (lower.Contains("claude") || lower.Contains("gpt") || lower.Contains("openai") || lower.Contains("anthropic"))
            {
                return "Claude 与 GPT 模型";
            }
            return s;
        }

        private static QuotaBucket GetOrCreateBucket(Dictionary<string, QuotaBucket> buckets, string rawName)
        {
            string name = NormalizeGroupName(rawName);
            QuotaBucket b;
            if (!buckets.TryGetValue(name, out b))
            {
                b = new QuotaBucket { GroupName = name };
                buckets[name] = b;
            }
            return b;
        }

        private static void TryExtractNamedGroupObject(
            Dictionary<string, object> root,
            string[] keys,
            string displayName,
            Dictionary<string, QuotaBucket> buckets)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                Dictionary<string, object> sub = GetDict(root, keys[i]);
                if (sub != null)
                {
                    QuotaBucket parsed = ExtractSingleGroupMetrics(sub, displayName);
                    if (parsed != null && (parsed.HasWeekly || parsed.HasFiveHour))
                    {
                        buckets[displayName] = parsed;
                        return;
                    }
                }
            }
        }

        private static void ExtractBucketsFromKeyedMap(Dictionary<string, object> map, Dictionary<string, QuotaBucket> buckets)
        {
            if (map == null) return;
            foreach (KeyValuePair<string, object> kv in map)
            {
                Dictionary<string, object> entry = kv.Value as Dictionary<string, object>;
                if (entry == null) continue;

                double remPct;
                if (TryExtractRemainingPercent(entry, out remPct))
                {
                    string keyLower = (kv.Key ?? "").ToLowerInvariant();
                    string explicitGroup = FirstNonEmpty(entry, new string[] { "group", "modelGroup", "model_group", "model", "name", "label" });
                    string groupName = !string.IsNullOrWhiteSpace(explicitGroup) ? explicitGroup : kv.Key;
                    QuotaBucket b = GetOrCreateBucket(buckets, groupName);

                    string windowHint = (FirstNonEmpty(entry, new string[] { "window", "limit", "period", "type", "interval" }) + " " + keyLower).ToLowerInvariant();
                    string resetText = ExtractResetText(entry);
                    AssignWindowMetric(b, windowHint, remPct, resetText);
                }
                else
                {
                    // Maybe this value is itself a group object with weekly + 5h sub-fields
                    QuotaBucket grouped = ExtractSingleGroupMetrics(entry, NormalizeGroupName(kv.Key));
                    if (grouped != null && (grouped.HasWeekly || grouped.HasFiveHour))
                    {
                        buckets[grouped.GroupName] = grouped;
                    }
                }
            }
        }

        private static void ExtractBucketsFromList(IList list, Dictionary<string, QuotaBucket> buckets)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                Dictionary<string, object> item = list[i] as Dictionary<string, object>;
                if (item == null) continue;

                string rawGroup = FirstNonEmpty(item, new string[] { "group", "modelGroup", "model_group", "groupName", "displayName", "display_name", "name", "model", "id" });

                // Case 0: Group object with nested "buckets" array (official `agy usage --json`)
                object nestedBucketsObj;
                if (item.TryGetValue("buckets", out nestedBucketsObj) && nestedBucketsObj is IList)
                {
                    IList nestedBuckets = (IList)nestedBucketsObj;
                    QuotaBucket b = GetOrCreateBucket(buckets, rawGroup);
                    for (int j = 0; j < nestedBuckets.Count; j++)
                    {
                        Dictionary<string, object> nb = nestedBuckets[j] as Dictionary<string, object>;
                        if (nb == null) continue;
                        double nestedRemPct;
                        if (TryExtractRemainingPercent(nb, out nestedRemPct))
                        {
                            string windowHint = (FirstNonEmpty(nb, new string[] { "window", "limit", "limitType", "limit_type", "period", "id", "name" })).ToLowerInvariant();
                            string resetText = ExtractResetText(nb);
                            AssignWindowMetric(b, windowHint, nestedRemPct, resetText);
                        }
                    }
                    continue;
                }

                // Case 1: Combined group object (has weekly + fiveHour fields)
                QuotaBucket combined = ExtractSingleGroupMetrics(item, NormalizeGroupName(rawGroup));
                if (combined != null && (combined.HasWeekly || combined.HasFiveHour))
                {
                    MergeBucket(buckets, combined);
                    continue;
                }

                // Case 2: One row per window limit (like `agy usage` rows)
                double remPct;
                if (TryExtractRemainingPercent(item, out remPct))
                {
                    QuotaBucket b = GetOrCreateBucket(buckets, rawGroup);
                    string windowHint = (FirstNonEmpty(item, new string[] { "window", "limit", "limitType", "limit_type", "period", "interval", "bucket", "type", "id", "name" })).ToLowerInvariant();
                    string resetText = ExtractResetText(item);
                    AssignWindowMetric(b, windowHint, remPct, resetText);
                }
            }
        }

        private static void MergeBucket(Dictionary<string, QuotaBucket> buckets, QuotaBucket incoming)
        {
            QuotaBucket target = GetOrCreateBucket(buckets, incoming.GroupName);
            if (incoming.HasWeekly)
            {
                target.HasWeekly = true;
                target.WeeklyRemainingPercent = incoming.WeeklyRemainingPercent;
                if (!string.IsNullOrWhiteSpace(incoming.WeeklyResetText)) target.WeeklyResetText = incoming.WeeklyResetText;
            }
            if (incoming.HasFiveHour)
            {
                target.HasFiveHour = true;
                target.FiveHourRemainingPercent = incoming.FiveHourRemainingPercent;
                if (!string.IsNullOrWhiteSpace(incoming.FiveHourResetText)) target.FiveHourResetText = incoming.FiveHourResetText;
            }
        }

        private static void AssignWindowMetric(QuotaBucket b, string windowHint, double remPct, string resetText)
        {
            string h = (windowHint ?? "").ToLowerInvariant();
            bool isFiveHour = h.Contains("5h") || h.Contains("5_h") || h.Contains("5-h") || h.Contains("five") || h.Contains("5 小时") || h.Contains("5小时") || h.Contains("hour");
            bool isWeekly = h.Contains("week") || h.Contains("7d") || h.Contains("7_d") || h.Contains("周");

            if (isFiveHour && !isWeekly)
            {
                b.HasFiveHour = true;
                b.FiveHourRemainingPercent = remPct;
                if (!string.IsNullOrWhiteSpace(resetText)) b.FiveHourResetText = resetText;
            }
            else if (isWeekly)
            {
                b.HasWeekly = true;
                b.WeeklyRemainingPercent = remPct;
                if (!string.IsNullOrWhiteSpace(resetText)) b.WeeklyResetText = resetText;
            }
            else if (!b.HasWeekly)
            {
                b.HasWeekly = true;
                b.WeeklyRemainingPercent = remPct;
                if (!string.IsNullOrWhiteSpace(resetText)) b.WeeklyResetText = resetText;
            }
            else
            {
                b.HasFiveHour = true;
                b.FiveHourRemainingPercent = remPct;
                if (!string.IsNullOrWhiteSpace(resetText)) b.FiveHourResetText = resetText;
            }
        }

        private static QuotaBucket ExtractSingleGroupMetrics(Dictionary<string, object> d, string groupName)
        {
            if (d == null) return null;
            QuotaBucket b = new QuotaBucket { GroupName = groupName };

            // Nested weekly / fiveHour objects
            Dictionary<string, object> wkObj = GetDict(d, "weekly") ?? GetDict(d, "weeklyLimit") ?? GetDict(d, "weekly_limit");
            if (wkObj != null)
            {
                double pct;
                if (TryExtractRemainingPercent(wkObj, out pct))
                {
                    b.HasWeekly = true;
                    b.WeeklyRemainingPercent = pct;
                    b.WeeklyResetText = ExtractResetText(wkObj);
                }
            }

            Dictionary<string, object> fhObj = GetDict(d, "fiveHour") ?? GetDict(d, "five_hour") ?? GetDict(d, "fiveHourLimit") ?? GetDict(d, "five_hour_limit") ?? GetDict(d, "5h");
            if (fhObj != null)
            {
                double pct;
                if (TryExtractRemainingPercent(fhObj, out pct))
                {
                    b.HasFiveHour = true;
                    b.FiveHourRemainingPercent = pct;
                    b.FiveHourResetText = ExtractResetText(fhObj);
                }
            }

            // Flat remaining or used fields
            if (!b.HasWeekly)
            {
                double wkRem = GetFirstDouble(d, new string[] { "weeklyRemainingPercent", "weekly_remaining_percent", "weeklyRemainingFraction", "weekly_remaining_fraction", "weeklyAvailablePercent" });
                if (wkRem >= 0)
                {
                    b.HasWeekly = true;
                    b.WeeklyRemainingPercent = NormalizePercent(wkRem, IsFractionKeyPresent(d, "weekly"));
                    b.WeeklyResetText = FirstNonEmpty(d, new string[] { "weeklyResetText", "weekly_reset_text" });
                    if (string.IsNullOrWhiteSpace(b.WeeklyResetText))
                    {
                        b.WeeklyResetText = FormatResetFromFields(d, "weeklyResetInSeconds", "weekly_reset_in_seconds", "weeklyResetTime", "weekly_reset_time");
                    }
                }
                else
                {
                    double wkUsed = GetFirstDouble(d, new string[] { "weeklyUsedPercent", "weekly_used_percent" });
                    if (wkUsed >= 0)
                    {
                        b.HasWeekly = true;
                        b.WeeklyRemainingPercent = Math.Max(0, Math.Min(100, 100.0 - wkUsed));
                        b.WeeklyResetText = FirstNonEmpty(d, new string[] { "weeklyResetText", "weekly_reset_text" });
                    }
                }
            }

            if (!b.HasFiveHour)
            {
                double fhRem = GetFirstDouble(d, new string[] { "fiveHourRemainingPercent", "five_hour_remaining_percent", "fiveHourRemainingFraction", "five_hour_remaining_fraction", "fiveHourAvailablePercent" });
                if (fhRem >= 0)
                {
                    b.HasFiveHour = true;
                    b.FiveHourRemainingPercent = NormalizePercent(fhRem, IsFractionKeyPresent(d, "five"));
                    b.FiveHourResetText = FirstNonEmpty(d, new string[] { "fiveHourResetText", "five_hour_reset_text" });
                    if (string.IsNullOrWhiteSpace(b.FiveHourResetText))
                    {
                        b.FiveHourResetText = FormatResetFromFields(d, "fiveHourResetInSeconds", "five_hour_reset_in_seconds", "fiveHourResetTime", "five_hour_reset_time");
                    }
                }
                else
                {
                    double fhUsed = GetFirstDouble(d, new string[] { "fiveHourUsedPercent", "five_hour_used_percent" });
                    if (fhUsed >= 0)
                    {
                        b.HasFiveHour = true;
                        b.FiveHourRemainingPercent = Math.Max(0, Math.Min(100, 100.0 - fhUsed));
                        b.FiveHourResetText = FirstNonEmpty(d, new string[] { "fiveHourResetText", "five_hour_reset_text" });
                    }
                }
            }

            return (b.HasWeekly || b.HasFiveHour) ? b : null;
        }

        private static bool IsFractionKeyPresent(Dictionary<string, object> d, string prefix)
        {
            foreach (string k in d.Keys)
            {
                string kl = k.ToLowerInvariant();
                if (kl.Contains(prefix) && kl.Contains("fraction")) return true;
            }
            return false;
        }

        private static bool TryExtractRemainingPercent(Dictionary<string, object> d, out double remainingPercent)
        {
            remainingPercent = 0;
            if (d == null) return false;

            double frac = GetFirstDouble(d, new string[] { "remaining_fraction", "remainingFraction", "available_fraction", "availableFraction" });
            if (frac >= 0)
            {
                remainingPercent = Math.Max(0, Math.Min(100, frac <= 1.0 ? frac * 100.0 : frac));
                return true;
            }

            double pct = GetFirstDouble(d, new string[] { "remaining_percent", "remainingPercent", "remaining_percentage", "remainingPercentage", "available_percent", "availablePercent", "remaining" });
            if (pct >= 0)
            {
                remainingPercent = Math.Max(0, Math.Min(100, pct));
                return true;
            }

            double usedFrac = GetFirstDouble(d, new string[] { "used_fraction", "usedFraction" });
            if (usedFrac >= 0)
            {
                double u = usedFrac <= 1.0 ? usedFrac * 100.0 : usedFrac;
                remainingPercent = Math.Max(0, Math.Min(100, 100.0 - u));
                return true;
            }

            double usedPct = GetFirstDouble(d, new string[] { "used_percent", "usedPercent", "used_percentage", "usedPercentage" });
            if (usedPct >= 0)
            {
                remainingPercent = Math.Max(0, Math.Min(100, 100.0 - usedPct));
                return true;
            }

            return false;
        }

        private static double NormalizePercent(double val, bool isFractionKey)
        {
            if (isFractionKey && val <= 1.0) val *= 100.0;
            return Math.Max(0, Math.Min(100, val));
        }

        private static string ExtractResetText(Dictionary<string, object> d)
        {
            string txt = FirstNonEmpty(d, new string[] { "resetText", "reset_text", "resetsIn", "resets_in" });
            if (!string.IsNullOrWhiteSpace(txt)) return txt;
            return FormatResetFromFields(d, "resetInSeconds", "reset_in_seconds", "resetTime", "reset_time");
        }

        private static string FormatResetFromFields(Dictionary<string, object> d, string secKey1, string secKey2, string timeKey1, string timeKey2)
        {
            double secs = GetFirstDouble(d, new string[] { secKey1, secKey2 });
            if (secs > 0)
            {
                return FormatCountdownSeconds((long)secs);
            }
            string iso = FirstNonEmpty(d, new string[] { timeKey1, timeKey2 });
            if (!string.IsNullOrWhiteSpace(iso))
            {
                DateTime dt;
                if (DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out dt))
                {
                    double diff = (dt.ToUniversalTime() - DateTime.UtcNow).TotalSeconds;
                    if (diff > 60) return FormatCountdownSeconds((long)diff);
                }
            }
            return "";
        }

        private static string FormatCountdownSeconds(long totalSeconds)
        {
            if (totalSeconds <= 0) return "";
            long days = totalSeconds / 86400;
            long hours = (totalSeconds % 86400) / 3600;
            long mins = (totalSeconds % 3600) / 60;

            if (days > 0)
            {
                return hours > 0
                    ? string.Format("{0} 天 {1} 小时后重置", days, hours)
                    : string.Format("{0} 天后重置", days);
            }
            if (hours > 0)
            {
                return mins > 0
                    ? string.Format("{0} 小时 {1} 分钟后重置", hours, mins)
                    : string.Format("{0} 小时后重置", hours);
            }
            return string.Format("{0} 分钟后重置", Math.Max(1, mins));
        }

        private static QuotaSnapshot ParseAgyUsagePlainText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            Dictionary<string, QuotaBucket> buckets = new Dictionary<string, QuotaBucket>(StringComparer.OrdinalIgnoreCase);
            string currentGroup = "模型额度";

            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (string.IsNullOrEmpty(line)) continue;
                string lower = line.ToLowerInvariant();

                if (lower.Contains("gemini")) currentGroup = "Gemini 模型";
                else if (lower.Contains("claude") || lower.Contains("gpt")) currentGroup = "Claude 与 GPT 模型";

                Match pctMatch = Regex.Match(line, @"(\d+(?:\.\d+)?)\s*%");
                if (!pctMatch.Success) continue;

                double pct;
                if (!double.TryParse(pctMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out pct))
                {
                    continue;
                }
                if (lower.Contains("used") || lower.Contains("已用"))
                {
                    pct = Math.Max(0, Math.Min(100, 100.0 - pct));
                }

                bool isFiveHour = lower.Contains("5h") || lower.Contains("5-hour") || lower.Contains("5 hour") || lower.Contains("five") || lower.Contains("5 小时") || lower.Contains("5小时");
                bool isWeekly = lower.Contains("week") || lower.Contains("7d") || lower.Contains("周");
                if (!isFiveHour && !isWeekly) continue;

                QuotaBucket b = GetOrCreateBucket(buckets, currentGroup);
                string reset = "";
                Match resetMatch = Regex.Match(line, @"(?:resets?\s+in\s+|reset[s:]?\s*)([0-9]+\s*[dhms](?:\s*[0-9]+\s*[dhms])?)", RegexOptions.IgnoreCase);
                if (resetMatch.Success)
                {
                    reset = TranslateShortDuration(resetMatch.Groups[1].Value);
                }
                AssignWindowMetric(b, isFiveHour ? "5h" : "weekly", pct, reset);
            }

            if (buckets.Count == 0) return null;

            QuotaSnapshot snap = new QuotaSnapshot();
            snap.HasExternalQuota = true;
            snap.SourceLabel = "agy CLI";
            snap.Groups = new List<QuotaBucket>(buckets.Values);
            return snap;
        }

        private static string TranslateShortDuration(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            long totalSecs = 0;
            MatchCollection ms = Regex.Matches(raw, @"(\d+)\s*([dhms])", RegexOptions.IgnoreCase);
            for (int i = 0; i < ms.Count; i++)
            {
                long n;
                if (!long.TryParse(ms[i].Groups[1].Value, out n)) continue;
                string unit = ms[i].Groups[2].Value.ToLowerInvariant();
                if (unit == "d") totalSecs += n * 86400;
                else if (unit == "h") totalSecs += n * 3600;
                else if (unit == "m") totalSecs += n * 60;
                else if (unit == "s") totalSecs += n;
            }
            return totalSecs > 0 ? FormatCountdownSeconds(totalSecs) : raw.Trim();
        }

        private static string FirstNonEmpty(Dictionary<string, object> d, string[] keys)
        {
            if (d == null) return "";
            for (int i = 0; i < keys.Length; i++)
            {
                string s = GetStr(d, keys[i]);
                if (!string.IsNullOrWhiteSpace(s)) return s.Trim();
            }
            return "";
        }

        private static double GetFirstDouble(Dictionary<string, object> d, string[] keys)
        {
            if (d == null) return -1;
            for (int i = 0; i < keys.Length; i++)
            {
                double v = GetDouble(d, keys[i], -1);
                if (v >= 0) return v;
            }
            return -1;
        }

        public static void OpenConversationInAntigravity(string conversationId, IList<string> targetProcesses)
        {
            if (!string.IsNullOrWhiteSpace(conversationId))
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = "antigravity://conversation/" + conversationId.Trim();
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
                catch
                {
                }
            }
            Win32Interop.BringTargetAgentToFront(targetProcesses);
        }

        private void AppendLocalTurnTimestamp()
        {
            try
            {
                List<long> stamps = LoadUsageTimestamps();
                long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                long cutoff = nowMs - (8L * 24L * 3600L * 1000L);
                List<long> pruned = new List<long>();
                for (int i = 0; i < stamps.Count; i++)
                {
                    if (stamps[i] >= cutoff) pruned.Add(stamps[i]);
                }
                pruned.Add(nowMs);

                if (!Directory.Exists(ConfigManager.UserDataDir))
                {
                    Directory.CreateDirectory(ConfigManager.UserDataDir);
                }
                File.WriteAllText(UsageLogPath, JsonUtil.Serialize(pruned), new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        private static List<long> LoadUsageTimestamps()
        {
            List<long> list = new List<long>();
            if (!File.Exists(UsageLogPath)) return list;
            try
            {
                string raw = File.ReadAllText(UsageLogPath, Encoding.UTF8);
                IList arr = JsonUtil.CreateSerializer().Deserialize<object>(raw) as IList;
                if (arr != null)
                {
                    for (int i = 0; i < arr.Count; i++)
                    {
                        long v;
                        if (arr[i] != null && long.TryParse(arr[i].ToString(), out v))
                        {
                            list.Add(v);
                        }
                    }
                }
            }
            catch
            {
            }
            return list;
        }

        private static Dictionary<string, object> GetDict(Dictionary<string, object> d, string key)
        {
            if (d == null) return null;
            object v;
            return (d.TryGetValue(key, out v) && v is Dictionary<string, object>) ? (Dictionary<string, object>)v : null;
        }

        private static string GetStr(Dictionary<string, object> d, string key)
        {
            if (d == null) return "";
            object v;
            return (d.TryGetValue(key, out v) && v != null) ? v.ToString() : "";
        }

        private static double GetDouble(Dictionary<string, object> d, string key, double fallback)
        {
            if (d == null) return fallback;
            object v;
            double parsed;
            if (d.TryGetValue(key, out v) && v != null && double.TryParse(v.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }
            return fallback;
        }

        private static string ShortId(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            return id.Length <= 8 ? id : id.Substring(0, 8);
        }

        private static string TrimOneLine(string text, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string clean = text.Replace("\r", " ").Replace("\n", " ").Trim();
            while (clean.Contains("  ")) clean = clean.Replace("  ", " ");
            if (clean.Length <= maxLen) return clean;
            return clean.Substring(0, maxLen - 1) + "…";
        }
    }
}
