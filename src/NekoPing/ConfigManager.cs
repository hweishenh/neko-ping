using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Microsoft.Win32;

namespace NekoPing
{
    public static class ConfigManager
    {
        private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "NekoPing";

        public static string UserDataDir
        {
            get
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return Path.Combine(home, ".neko-ping");
            }
        }

        public static string ConfigFilePath
        {
            get { return Path.Combine(UserDataDir, "config.json"); }
        }

        public static string UserSkinsDir
        {
            get { return Path.Combine(UserDataDir, "skins"); }
        }

        public static string ExecutableDir
        {
            get
            {
                string loc = Assembly.GetExecutingAssembly().Location;
                return Path.GetDirectoryName(loc) ?? AppDomain.CurrentDomain.BaseDirectory;
            }
        }

        public static NekoConfig Load()
        {
            try
            {
                if (!Directory.Exists(UserDataDir))
                {
                    Directory.CreateDirectory(UserDataDir);
                }
                if (!Directory.Exists(UserSkinsDir))
                {
                    Directory.CreateDirectory(UserSkinsDir);
                }

                if (!File.Exists(ConfigFilePath))
                {
                    NekoConfig defaults = new NekoConfig();
                    Save(defaults);
                    return defaults;
                }

                string raw = File.ReadAllText(ConfigFilePath, Encoding.UTF8);
                NekoConfig cfg = JsonUtil.Deserialize<NekoConfig>(raw);
                Normalize(cfg);
                return cfg;
            }
            catch
            {
                return new NekoConfig();
            }
        }

        private static void Normalize(NekoConfig cfg)
        {
            if (string.IsNullOrWhiteSpace(cfg.Skin)) cfg.Skin = "antigravity-neko";
            if (string.IsNullOrWhiteSpace(cfg.IdleExpression)) cfg.IdleExpression = "sleep";
            if (string.IsNullOrWhiteSpace(cfg.WorkingExpression)) cfg.WorkingExpression = "working";
            if (string.IsNullOrWhiteSpace(cfg.DoneExpression)) cfg.DoneExpression = "kawaii";
            if (string.IsNullOrWhiteSpace(cfg.InputExpression)) cfg.InputExpression = "question";
            if (string.IsNullOrWhiteSpace(cfg.ErrorExpression)) cfg.ErrorExpression = "angry";
            if (string.IsNullOrWhiteSpace(cfg.LockedExpression)) cfg.LockedExpression = "ok";
            if (string.IsNullOrWhiteSpace(cfg.Theme)) cfg.Theme = "dark";
            if (cfg.BubbleDurationMs < 1500) cfg.BubbleDurationMs = 5000;
            if (cfg.MascotSize < 88 || cfg.MascotSize > 240) cfg.MascotSize = 144;
            if (cfg.TypingSoundVolume < 0) cfg.TypingSoundVolume = 0;
            if (cfg.TypingSoundVolume > 100) cfg.TypingSoundVolume = 100;
            if (string.IsNullOrWhiteSpace(cfg.BadgeNormalColor)) cfg.BadgeNormalColor = "#2563EB";
            if (string.IsNullOrWhiteSpace(cfg.BadgeErrorColor)) cfg.BadgeErrorColor = "#9333EA";
            if (string.IsNullOrWhiteSpace(cfg.BadgeTextColor)) cfg.BadgeTextColor = "#FFFFFF";
            if (cfg.TargetProcesses == null || cfg.TargetProcesses.Count == 0)
            {
                cfg.TargetProcesses = new List<string> { "Antigravity" };
            }
            if (cfg.TaskbarButtonNames == null || cfg.TaskbarButtonNames.Count == 0)
            {
                cfg.TaskbarButtonNames = new List<string> { "Antigravity" };
            }
        }

        public static void Save(NekoConfig cfg)
        {
            try
            {
                if (!Directory.Exists(UserDataDir))
                {
                    Directory.CreateDirectory(UserDataDir);
                }
                string compact = JsonUtil.Serialize(cfg);
                string pretty = JsonUtil.PrettyPrint(compact);
                File.WriteAllText(ConfigFilePath, pretty, new UTF8Encoding(false));
            }
            catch
            {
                // Ignore config write failures cleanly.
            }
        }

        public static List<SkinManifest> ListAvailableSkins()
        {
            List<SkinManifest> result = new List<SkinManifest>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string[] roots = new string[]
            {
                UserSkinsDir,
                Path.Combine(ExecutableDir, "skins"),
                Path.Combine(ExecutableDir, "..", "skins")
            };

            for (int r = 0; r < roots.Length; r++)
            {
                string root = roots[r];
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
                try
                {
                    string[] dirs = Directory.GetDirectories(root);
                    for (int i = 0; i < dirs.Length; i++)
                    {
                        string dir = dirs[i];
                        string id = Path.GetFileName(dir);
                        if (string.IsNullOrWhiteSpace(id) || seen.Contains(id)) continue;
                        if (!File.Exists(Path.Combine(dir, "idle.png"))) continue;

                        SkinManifest m = new SkinManifest();
                        m.Id = id;
                        m.Name = id;
                        m.DisplayNameZh = id;

                        string manifestPath = Path.Combine(dir, "skin.json");
                        if (File.Exists(manifestPath))
                        {
                            try
                            {
                                string raw = File.ReadAllText(manifestPath, Encoding.UTF8);
                                SkinManifest parsed = JsonUtil.Deserialize<SkinManifest>(raw);
                                if (parsed != null)
                                {
                                    if (!string.IsNullOrWhiteSpace(parsed.Name)) m.Name = parsed.Name;
                                    if (!string.IsNullOrWhiteSpace(parsed.DisplayNameZh)) m.DisplayNameZh = parsed.DisplayNameZh;
                                }
                            }
                            catch { }
                        }

                        seen.Add(id);
                        result.Add(m);
                    }
                }
                catch { }
            }
            return result;
        }

        public static string ResolveSkinDirectory(string skinId)
        {
            string found = ResolveSkinDirectoryExact(skinId);
            if (!string.IsNullOrEmpty(found)) return found;

            // Fallback to default bundled skin if configured skin folder was removed/renamed
            if (!string.Equals(skinId, "antigravity-neko", StringComparison.OrdinalIgnoreCase))
            {
                return ResolveSkinDirectoryExact("antigravity-neko");
            }
            return null;
        }

        private static string ResolveSkinDirectoryExact(string skinId)
        {
            if (string.IsNullOrWhiteSpace(skinId)) skinId = "antigravity-neko";

            string[] candidates = new string[]
            {
                Path.Combine(UserSkinsDir, skinId),
                Path.Combine(ExecutableDir, "skins", skinId),
                Path.Combine(ExecutableDir, "..", "skins", skinId),
                Path.Combine(ExecutableDir, "..", "..", "skins", skinId)
            };

            foreach (string candidate in candidates)
            {
                try
                {
                    string full = Path.GetFullPath(candidate);
                    if (Directory.Exists(full))
                    {
                        return full;
                    }
                }
                catch
                {
                }
            }
            return null;
        }

        public static bool IsAutostartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(RunValueName);
                    return val != null && !string.IsNullOrWhiteSpace(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetAutostart(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, true))
                {
                    if (key == null) return;
                    if (enabled)
                    {
                        string exe = Assembly.GetExecutingAssembly().Location;
                        key.SetValue(RunValueName, string.Format("\"{0}\" --daemon", exe));
                    }
                    else
                    {
                        key.DeleteValue(RunValueName, false);
                    }
                }
            }
            catch
            {
            }
        }
    }
}
