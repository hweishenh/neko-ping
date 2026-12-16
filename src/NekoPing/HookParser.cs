using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;

namespace NekoPing
{
    /// <summary>
    /// Modular multi-agent hook payload parser.
    /// Converts agent-specific hook stdin JSON into NekoPing's unified NekoEvent model.
    /// </summary>
    public static class HookParser
    {
        public static NekoEvent Parse(string agentName, string stdinJson)
        {
            string normalized = (agentName ?? "generic").Trim().ToLowerInvariant();
            if (normalized == "antigravity" || normalized == "agy")
            {
                return ParseAntigravity(stdinJson);
            }
            if (normalized == "claude-code" || normalized == "claude")
            {
                return ParseClaudeCode(stdinJson);
            }
            return ParseGeneric(agentName, stdinJson);
        }

        private static NekoEvent ParseAntigravity(string stdinJson)
        {
            Dictionary<string, object> root = JsonUtil.DeserializeDict(stdinJson);
            if (root == null) return null;

            string hookEvent = GetString(root, "hookEventName");
            string convId = GetString(root, "conversationId");
            string transcriptPath = GetString(root, "transcriptPath");
            string parentConvId = GetString(root, "parentConversationId");
            if (!string.IsNullOrWhiteSpace(parentConvId) || IsSubagentTranscript(transcriptPath, convId))
            {
                return null;
            }
            string project = ExtractProjectName(root);
            string lastInput = Truncate(GetString(root, "lastUserInput"), 56);

            if (string.Equals(hookEvent, "SessionStart", StringComparison.OrdinalIgnoreCase))
            {
                NekoEvent sess = new NekoEvent();
                sess.Command = "session_start";
                sess.Agent = "Antigravity";
                sess.ConversationId = convId;
                sess.TranscriptPath = transcriptPath;
                sess.Project = project;
                return sess;
            }

            if (string.Equals(hookEvent, "PreInvocation", StringComparison.OrdinalIgnoreCase))
            {
                int invNum = GetInt(root, "invocationNum", 0);
                // Keep hook ultra-fast: notify on turn start (0) and periodically every 4 calls
                if (invNum != 0 && (invNum % 4) != 0)
                {
                    return null;
                }
                NekoEvent turnEvt = new NekoEvent();
                turnEvt.Command = "turn_start";
                turnEvt.Agent = "Antigravity";
                turnEvt.ConversationId = convId;
                turnEvt.TranscriptPath = transcriptPath;
                turnEvt.Project = project;
                turnEvt.Body = lastInput;
                return turnEvt;
            }

            if (string.Equals(hookEvent, "Stop", StringComparison.OrdinalIgnoreCase))
            {
                string reason = GetString(root, "terminationReason");
                string errorText = GetString(root, "error");

                // Never bother the user when they explicitly canceled the run.
                if (string.Equals(reason, "USER_CANCELED", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                if (string.Equals(reason, "ERROR", StringComparison.OrdinalIgnoreCase) ||
                    !string.IsNullOrWhiteSpace(errorText))
                {
                    NekoEvent errEvt = new NekoEvent();
                    errEvt.Agent = "Antigravity";
                    errEvt.ConversationId = convId;
                    errEvt.TranscriptPath = transcriptPath;
                    errEvt.Kind = EventKind.Error;
                    errEvt.Project = project;
                    errEvt.Title = "执行出错，需要你处理";
                    errEvt.Body = !string.IsNullOrWhiteSpace(errorText)
                        ? Truncate(errorText, 76)
                        : (!string.IsNullOrWhiteSpace(lastInput) ? lastInput : "任务执行中断，请点击查看详情");
                    return errEvt;
                }

                if (string.Equals(reason, "MAX_INVOCATIONS", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(reason, "MAX_FORCED_INVOCATIONS", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(reason, "MAX_TOKEN_BUDGET_EXCEEDED", StringComparison.OrdinalIgnoreCase))
                {
                    NekoEvent limitEvt = new NekoEvent();
                    limitEvt.Agent = "Antigravity";
                    limitEvt.ConversationId = convId;
                    limitEvt.TranscriptPath = transcriptPath;
                    limitEvt.Kind = EventKind.Input;
                    limitEvt.Project = project;
                    limitEvt.Title = "需要你确认继续";
                    limitEvt.Body = "本轮达到步数/预算上限，点击切回 Antigravity 继续";
                    return limitEvt;
                }

                // Normal completion (NO_TOOL_CALL, TERMINAL_STEP_TYPE, etc.)
                NekoEvent doneEvt = new NekoEvent();
                doneEvt.Agent = "Antigravity";
                doneEvt.ConversationId = convId;
                doneEvt.TranscriptPath = transcriptPath;
                doneEvt.Kind = EventKind.Completed;
                doneEvt.Project = project;
                doneEvt.Title = "任务已完成";
                doneEvt.Body = !string.IsNullOrWhiteSpace(lastInput)
                    ? lastInput
                    : "本轮工作已完成，点击切回 Antigravity 查看结果";
                return doneEvt;
            }

            if (string.Equals(hookEvent, "PreToolUse", StringComparison.OrdinalIgnoreCase))
            {
                Dictionary<string, object> toolCall = GetDict(root, "toolCall");
                if (toolCall == null) return null;

                string toolName = GetString(toolCall, "name");
                Dictionary<string, object> args = GetDict(toolCall, "args");

                if (string.Equals(toolName, "ask_question", StringComparison.OrdinalIgnoreCase))
                {
                    string questionPreview = ExtractFirstQuestion(args);
                    NekoEvent askEvt = new NekoEvent();
                    askEvt.Agent = "Antigravity";
                    askEvt.ConversationId = convId;
                    askEvt.TranscriptPath = transcriptPath;
                    askEvt.Kind = EventKind.Input;
                    askEvt.Project = project;
                    askEvt.Title = "需要你输入或选择";
                    askEvt.Body = !string.IsNullOrWhiteSpace(questionPreview)
                        ? Truncate(questionPreview, 76)
                        : "Antigravity 正在等你回答问题";
                    return askEvt;
                }

                if (string.Equals(toolName, "write_file", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(toolName, "edit_file", StringComparison.OrdinalIgnoreCase))
                {
                    Dictionary<string, object> meta = GetDict(args, "ArtifactMetadata");
                    if (meta != null && GetBool(meta, "RequestFeedback"))
                    {
                        string summary = FirstLine(GetString(meta, "Summary"));
                        NekoEvent planEvt = new NekoEvent();
                        planEvt.Agent = "Antigravity";
                        planEvt.Kind = EventKind.Input;
                        planEvt.Project = project;
                        planEvt.Title = "计划等你审批";
                        planEvt.Body = !string.IsNullOrWhiteSpace(summary)
                            ? Truncate(summary, 76)
                            : "已生成方案文档，请点击切回审批";
                        return planEvt;
                    }
                }

                return null;
            }

            return null;
        }

        private static NekoEvent ParseClaudeCode(string stdinJson)
        {
            Dictionary<string, object> root = JsonUtil.DeserializeDict(stdinJson);
            if (root == null) return null;

            string hookEvent = GetString(root, "hook_event_name");
            string project = ExtractProjectName(root);

            if (string.Equals(hookEvent, "Notification", StringComparison.OrdinalIgnoreCase))
            {
                string message = GetString(root, "message");
                string notifType = GetString(root, "notification_type");
                if (string.Equals(notifType, "idle_prompt", StringComparison.OrdinalIgnoreCase))
                {
                    return null; // Avoid repetitive idle prompt spam
                }
                NekoEvent evt = new NekoEvent();
                evt.Agent = "Claude Code";
                evt.Kind = EventKind.Input;
                evt.Project = project;
                evt.Title = "需要你确认或输入";
                evt.Body = !string.IsNullOrWhiteSpace(message) ? Truncate(message, 76) : "Claude Code 正在等你响应";
                return evt;
            }

            if (string.Equals(hookEvent, "Stop", StringComparison.OrdinalIgnoreCase))
            {
                NekoEvent evt = new NekoEvent();
                evt.Agent = "Claude Code";
                evt.Kind = EventKind.Completed;
                evt.Project = project;
                evt.Title = "任务已完成";
                evt.Body = "Claude Code 已完成本轮工作";
                return evt;
            }

            return null;
        }

        private static NekoEvent ParseGeneric(string agentName, string stdinJson)
        {
            Dictionary<string, object> root = JsonUtil.DeserializeDict(stdinJson);
            if (root == null) return null;

            NekoEvent evt = new NekoEvent();
            string agent = GetString(root, "agent");
            evt.Agent = !string.IsNullOrWhiteSpace(agent) ? agent : (!string.IsNullOrWhiteSpace(agentName) ? agentName : "AI Agent");

            string kind = GetString(root, "kind");
            if (string.IsNullOrWhiteSpace(kind)) kind = EventKind.Completed;
            evt.Kind = NormalizeKind(kind);

            evt.Title = GetString(root, "title");
            if (string.IsNullOrWhiteSpace(evt.Title))
            {
                evt.Title = evt.Kind == EventKind.Error ? "发生错误" : (evt.Kind == EventKind.Input ? "需要你输入" : "任务已完成");
            }
            evt.Body = Truncate(GetString(root, "body"), 80);
            evt.Project = !string.IsNullOrWhiteSpace(GetString(root, "project"))
                ? GetString(root, "project")
                : ExtractProjectName(root);
            evt.Force = GetBool(root, "force");
            return evt;
        }

        public static string NormalizeKind(string raw)
        {
            string s = (raw ?? "").Trim().ToLowerInvariant();
            if (s == "error" || s == "err" || s == "fail" || s == "failed") return EventKind.Error;
            if (s == "input" || s == "ask" || s == "question" || s == "permission" || s == "waiting" || s == "input_needed") return EventKind.Input;
            return EventKind.Completed;
        }

        private static string ExtractProjectName(Dictionary<string, object> root)
        {
            if (root == null) return "";

            object wsObj;
            if (root.TryGetValue("workspacePaths", out wsObj) && wsObj is IList)
            {
                IList list = (IList)wsObj;
                if (list.Count > 0 && list[0] != null)
                {
                    string folder = ExtractFolderLeaf(list[0].ToString());
                    if (!string.IsNullOrEmpty(folder)) return folder;
                }
            }

            string cwd = GetString(root, "cwd");
            if (!string.IsNullOrWhiteSpace(cwd))
            {
                return ExtractFolderLeaf(cwd);
            }
            return "";
        }

        private static string ExtractFolderLeaf(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            try
            {
                string trimmed = path.Trim().TrimEnd('\\', '/');
                if (string.IsNullOrEmpty(trimmed)) return "";
                string leaf = Path.GetFileName(trimmed);
                if (string.IsNullOrEmpty(leaf)) return trimmed;
                if (string.Equals(leaf, "scratch", StringComparison.OrdinalIgnoreCase)) return "";
                return leaf;
            }
            catch
            {
                return "";
            }
        }

        private static string ExtractFirstQuestion(Dictionary<string, object> args)
        {
            if (args == null) return "";
            object qObj;
            if (args.TryGetValue("questions", out qObj) && qObj is IList)
            {
                IList list = (IList)qObj;
                if (list.Count > 0 && list[0] is Dictionary<string, object>)
                {
                    return GetString((Dictionary<string, object>)list[0], "question");
                }
            }
            return "";
        }

        private static Dictionary<string, object> GetDict(Dictionary<string, object> dict, string key)
        {
            if (dict == null) return null;
            object val;
            if (dict.TryGetValue(key, out val) && val is Dictionary<string, object>)
            {
                return (Dictionary<string, object>)val;
            }
            return null;
        }

        public static bool IsSubagentTranscript(string transcriptPath, string conversationId)
        {
            try
            {
                string path = transcriptPath;
                if (string.IsNullOrWhiteSpace(path) && !string.IsNullOrWhiteSpace(conversationId))
                {
                    string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    string p1 = Path.Combine(home, ".gemini", "antigravity", "brain", conversationId, ".system_generated", "logs", "transcript.jsonl");
                    if (File.Exists(p1)) path = p1;
                    else
                    {
                        string p2 = Path.Combine(home, ".gemini", "antigravity-ide", "brain", conversationId, ".system_generated", "logs", "transcript.jsonl");
                        if (File.Exists(p2)) path = p2;
                    }
                }
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;

                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    int toRead = (int)Math.Min(1536, fs.Length);
                    if (toRead <= 0) return false;
                    byte[] buf = new byte[toRead];
                    int read = fs.Read(buf, 0, toRead);
                    string head = System.Text.Encoding.UTF8.GetString(buf, 0, read);
                    // Child subagent transcripts always start at step_index 0 with a SYSTEM_MESSAGE from a parent sender
                    if (head.IndexOf("\"step_index\":0", StringComparison.Ordinal) >= 0 &&
                        head.IndexOf("\"type\":\"SYSTEM_MESSAGE\"", StringComparison.Ordinal) >= 0 &&
                        head.IndexOf("sender=", StringComparison.Ordinal) >= 0)
                    {
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static string GetString(Dictionary<string, object> dict, string key)
        {
            if (dict == null) return "";
            object val;
            if (dict.TryGetValue(key, out val) && val != null)
            {
                return val.ToString();
            }
            return "";
        }

        private static bool GetBool(Dictionary<string, object> dict, string key)
        {
            if (dict == null) return false;
            object val;
            if (dict.TryGetValue(key, out val) && val != null)
            {
                if (val is bool) return (bool)val;
                bool parsed;
                if (bool.TryParse(val.ToString(), out parsed)) return parsed;
            }
            return false;
        }

        private static int GetInt(Dictionary<string, object> dict, string key, int fallback)
        {
            if (dict == null) return fallback;
            object val;
            if (dict.TryGetValue(key, out val) && val != null)
            {
                int parsed;
                if (int.TryParse(val.ToString(), out parsed)) return parsed;
            }
            return fallback;
        }

        private static string FirstLine(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string[] lines = text.Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                if (!string.IsNullOrEmpty(l)) return l;
            }
            return "";
        }

        private static string Truncate(string text, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string clean = text.Replace("\r", " ").Replace("\n", " ").Trim();
            while (clean.Contains("  "))
            {
                clean = clean.Replace("  ", " ");
            }
            if (clean.Length <= maxLen) return clean;
            return clean.Substring(0, maxLen - 1) + "…";
        }
    }
}
