using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace NekoPing
{
    public static class EventKind
    {
        public const string Completed = "completed";
        public const string Input = "input";
        public const string Error = "error";
        public const string Working = "working";
    }

    public class NekoEvent
    {
        public string Command { get; set; }
        public string Agent { get; set; }
        public string Kind { get; set; }
        public string Title { get; set; }
        public string Body { get; set; }
        public string Project { get; set; }
        public string ConversationId { get; set; }
        public string TranscriptPath { get; set; }
        public string LsAddress { get; set; }
        public string LsCsrfToken { get; set; }
        public bool Force { get; set; }
        public long TimestampUnixMs { get; set; }

        public NekoEvent()
        {
            Command = "notify";
            Agent = "Antigravity";
            Kind = EventKind.Completed;
            Title = "";
            Body = "";
            Project = "";
            Force = false;
            TimestampUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }
    }

    public class NekoConfig
    {
        public string Skin { get; set; }
        public bool AutoSceneMode { get; set; }
        public string LockedExpression { get; set; }
        public string IdleExpression { get; set; }
        public string WorkingExpression { get; set; }
        public string DoneExpression { get; set; }
        public string InputExpression { get; set; }
        public string ErrorExpression { get; set; }
        public string Theme { get; set; }
        public bool ShowMascot { get; set; }
        public bool ShowBubble { get; set; }
        public bool ShowTaskbarBadge { get; set; }
        public bool IgnoreWhenFocused { get; set; }
        public bool AutoClearOnFocus { get; set; }
        public bool SoundOnCompleted { get; set; }
        public bool SoundOnInput { get; set; }
        public bool SoundOnError { get; set; }
        public bool EnableTypingSound { get; set; }
        public int TypingSoundVolume { get; set; }
        public bool Paused { get; set; }
        public bool FollowTargetApp { get; set; }
        public bool AutoHideInFullscreen { get; set; }
        public bool EnableParticles { get; set; }
        public bool EnableAutoRoam { get; set; }
        public bool EnableKeyboardRhythm { get; set; }
        public bool EnablePhysics { get; set; }
        public int BubbleDurationMs { get; set; }
        public int MascotSize { get; set; }
        public double MascotLeft { get; set; }
        public double MascotTop { get; set; }
        public string BadgeNormalColor { get; set; }
        public string BadgeErrorColor { get; set; }
        public string BadgeTextColor { get; set; }
        public List<string> TargetProcesses { get; set; }
        public List<string> TaskbarButtonNames { get; set; }

        public NekoConfig()
        {
            Skin = "antigravity-neko";
            AutoSceneMode = true;
            LockedExpression = "ok";
            IdleExpression = "sleep";
            WorkingExpression = "working";
            DoneExpression = "ok";
            InputExpression = "question";
            ErrorExpression = "angry";
            Theme = "dark";
            ShowMascot = true;
            ShowBubble = true;
            ShowTaskbarBadge = true;
            IgnoreWhenFocused = true;
            AutoClearOnFocus = true;
            SoundOnCompleted = false;
            SoundOnInput = true;
            SoundOnError = true;
            EnableTypingSound = true;
            TypingSoundVolume = 26;
            Paused = false;
            FollowTargetApp = false;
            AutoHideInFullscreen = true;
            EnableParticles = true;
            EnableAutoRoam = true;
            EnableKeyboardRhythm = true;
            EnablePhysics = true;
            BubbleDurationMs = 5000;
            MascotSize = 144;
            MascotLeft = -1;
            MascotTop = -1;
            BadgeNormalColor = "#2563EB";
            BadgeErrorColor = "#9333EA";
            BadgeTextColor = "#FFFFFF";
            TargetProcesses = new List<string> { "Antigravity" };
            TaskbarButtonNames = new List<string> { "Antigravity" };
        }
    }

    public class ConversationEntry
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Summary { get; set; }
        public string RunState { get; set; }
        public bool NeedsAttention { get; set; }
        public bool IsError { get; set; }
        public string AttentionLabel { get; set; }
        public string AttentionDetail { get; set; }
        public string TranscriptPath { get; set; }
        public bool HasContextUsage { get; set; }
        public double ContextUsedPercent { get; set; }
        public long ContextUsedTokens { get; set; }
        public long ContextLimitTokens { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }

    public class QuotaBucket
    {
        public string GroupName { get; set; }
        public bool HasWeekly { get; set; }
        public double WeeklyRemainingPercent { get; set; }
        public string WeeklyResetText { get; set; }
        public bool HasFiveHour { get; set; }
        public double FiveHourRemainingPercent { get; set; }
        public string FiveHourResetText { get; set; }

        public QuotaBucket()
        {
            GroupName = "";
            WeeklyResetText = "";
            FiveHourResetText = "";
        }
    }

    public class QuotaSnapshot
    {
        public bool HasExternalQuota { get; set; }
        public bool AgyCliFound { get; set; }
        public bool IsRefreshing { get; set; }
        public bool IsCachedStale { get; set; }
        public bool NeedsLogin { get; set; }
        public long LastSyncedUtcMs { get; set; }
        public string SourceLabel { get; set; }
        public List<QuotaBucket> Groups { get; set; }
        public double FiveHourRemainingPercent { get; set; }
        public string FiveHourResetText { get; set; }
        public double WeeklyRemainingPercent { get; set; }
        public string WeeklyResetText { get; set; }
        public int LocalFiveHourTurns { get; set; }
        public int LocalWeeklyTurns { get; set; }

        public QuotaSnapshot()
        {
            SourceLabel = "";
            Groups = new List<QuotaBucket>();
            FiveHourResetText = "";
            WeeklyResetText = "";
        }
    }

    public class ExpressionItem
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public string Role { get; set; }
        public string File { get; set; }
        public string Sheet { get; set; }
        public int FrameCount { get; set; }
        public int Columns { get; set; }
        public int Fps { get; set; }
        public string LoopMode { get; set; }
    }

    public class SkinManifest
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string DisplayNameZh { get; set; }
        public string Author { get; set; }
        public string Version { get; set; }
        public Dictionary<string, string> Sprites { get; set; }
        public List<ExpressionItem> Expressions { get; set; }
        public Dictionary<string, string> Colors { get; set; }

        public SkinManifest()
        {
            Id = "antigravity-neko";
            Name = "Antigravity Starlight Neko";
            DisplayNameZh = "反重力星光蓝紫猫娘";
            Author = "NekoPing";
            Version = "1.1.0";
            Sprites = new Dictionary<string, string>();
            Expressions = new List<ExpressionItem>();
            Colors = new Dictionary<string, string>();
        }
    }

    public static class JsonUtil
    {
        public static JavaScriptSerializer CreateSerializer()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 4 * 1024 * 1024;
            return serializer;
        }

        public static string Serialize(object obj)
        {
            return CreateSerializer().Serialize(obj);
        }

        public static T Deserialize<T>(string json) where T : class, new()
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new T();
            }
            try
            {
                T parsed = CreateSerializer().Deserialize<T>(json);
                return parsed ?? new T();
            }
            catch
            {
                return new T();
            }
        }

        public static Dictionary<string, object> DeserializeDict(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }
            try
            {
                return CreateSerializer().Deserialize<Dictionary<string, object>>(json);
            }
            catch
            {
                return null;
            }
        }

        public static string PrettyPrint(string json)
        {
            if (string.IsNullOrEmpty(json)) return "{}";
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            bool inQuotes = false;
            int indent = 0;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"' && (i == 0 || json[i - 1] != '\\'))
                {
                    inQuotes = !inQuotes;
                    sb.Append(ch);
                }
                else if (!inQuotes)
                {
                    if (ch == '{' || ch == '[')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        indent++;
                        sb.Append(new string(' ', indent * 2));
                    }
                    else if (ch == '}' || ch == ']')
                    {
                        sb.AppendLine();
                        indent = Math.Max(0, indent - 1);
                        sb.Append(new string(' ', indent * 2));
                        sb.Append(ch);
                    }
                    else if (ch == ',')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        sb.Append(new string(' ', indent * 2));
                    }
                    else if (ch == ':')
                    {
                        sb.Append(": ");
                    }
                    else if (!char.IsWhiteSpace(ch))
                    {
                        sb.Append(ch);
                    }
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }
}
