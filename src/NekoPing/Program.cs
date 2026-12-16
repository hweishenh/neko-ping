using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;

namespace NekoPing
{
    public static class Program
    {
        private const string SingleInstanceMutexName = "Local\\NekoPing.Daemon.SingleInstance.v1";

        [STAThread]
        public static int Main(string[] args)
        {
            Win32Interop.EnablePerMonitorDpiAwareness();

            if (args != null && args.Length > 0)
            {
                string cmd = args[0].Trim().ToLowerInvariant();

                if (cmd == "hook")
                {
                    string agent = args.Length > 1 ? args[1] : "antigravity";
                    return RunHookBridge(agent);
                }

                if (cmd == "notify")
                {
                    return RunManualNotify(args);
                }

                if (cmd == "demo")
                {
                    string kind = args.Length > 1 ? HookParser.NormalizeKind(args[1]) : EventKind.Completed;
                    NekoEvent evt = new NekoEvent();
                    evt.Agent = "Antigravity";
                    evt.Kind = kind;
                    evt.Project = "neko-ping";
                    evt.Force = true;
                    if (kind == EventKind.Error)
                    {
                        evt.Title = "构建遇到错误，需要你处理";
                        evt.Body = "退出码 1：请点击猫娘切回 Antigravity 查看详情";
                    }
                    else if (kind == EventKind.Input)
                    {
                        evt.Title = "需要你输入或选择";
                        evt.Body = "Antigravity 正在等你确认下一步操作";
                    }
                    else
                    {
                        evt.Title = "任务已完成";
                        evt.Body = "代码修改与验收已完成，点击切回查看";
                    }
                    IpcBridge.SendEvent(evt, true);
                    return 0;
                }

                if (cmd == "menu")
                {
                    NekoEvent m = new NekoEvent();
                    m.Command = "menu";
                    IpcBridge.SendEvent(m, true);
                    return 0;
                }

                if (cmd == "hover")
                {
                    NekoEvent hv = new NekoEvent();
                    hv.Command = "hover";
                    hv.LsAddress = Environment.GetEnvironmentVariable("ANTIGRAVITY_LS_ADDRESS") ?? "";
                    hv.LsCsrfToken = Environment.GetEnvironmentVariable("ANTIGRAVITY_CSRF_TOKEN") ?? "";
                    IpcBridge.SendEvent(hv, true);
                    return 0;
                }

                if (cmd == "sync")
                {
                    NekoEvent sy = new NekoEvent();
                    sy.Command = "sync";
                    sy.LsAddress = Environment.GetEnvironmentVariable("ANTIGRAVITY_LS_ADDRESS") ?? "";
                    sy.LsCsrfToken = Environment.GetEnvironmentVariable("ANTIGRAVITY_CSRF_TOKEN") ?? "";
                    IpcBridge.SendEvent(sy, false);
                    return 0;
                }

                if (cmd == "clear")
                {
                    NekoEvent clr = new NekoEvent();
                    clr.Command = "clear";
                    IpcBridge.SendEvent(clr, false);
                    return 0;
                }

                if (cmd == "skin")
                {
                    NekoEvent sk = new NekoEvent();
                    sk.Command = "skin";
                    sk.Body = args.Length > 1 ? args[1] : "";
                    IpcBridge.SendEvent(sk, true);
                    return 0;
                }

                if (cmd == "quit" || cmd == "stop")
                {
                    NekoEvent q = new NekoEvent();
                    q.Command = "quit";
                    IpcBridge.SendEvent(q, false);
                    return 0;
                }

                if (cmd == "--help" || cmd == "-h" || cmd == "help")
                {
                    PrintUsage();
                    return 0;
                }
            }

            return RunDaemon();
        }

        private static int RunHookBridge(string agent)
        {
            bool isPreToolUse = false;
            try
            {
                string stdinJson = "";
                if (Console.IsInputRedirected)
                {
                    using (StreamReader sr = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8))
                    {
                        stdinJson = sr.ReadToEnd();
                    }
                }

                if (!string.IsNullOrEmpty(stdinJson) && stdinJson.IndexOf("\"PreToolUse\"", StringComparison.OrdinalIgnoreCase) >= 0) { isPreToolUse = true; }
                NekoEvent evt = HookParser.Parse(agent, stdinJson);
                if (evt != null)
                {
                    evt.LsAddress = Environment.GetEnvironmentVariable("ANTIGRAVITY_LS_ADDRESS") ?? "";
                    evt.LsCsrfToken = Environment.GetEnvironmentVariable("ANTIGRAVITY_CSRF_TOKEN") ?? "";
                    IpcBridge.SendEvent(evt, true);
                }
            }
            catch
            {
                // Always fail open so hook never blocks the AI agent.
            }

            // Emit clean empty JSON object for Antigravity / Claude Code hook contract
            try
            {
                Console.Out.Write(isPreToolUse ? "{\"decision\":\"allow\"}" : "{}");
                Console.Out.Flush();
            }
            catch
            {
            }
            return 0;
        }

        private static int RunManualNotify(string[] args)
        {
            NekoEvent evt = new NekoEvent();
            evt.Agent = "Antigravity";
            evt.Kind = EventKind.Completed;

            for (int i = 1; i < args.Length; i++)
            {
                string flag = args[i];
                string next = (i + 1 < args.Length) ? args[i + 1] : "";

                if ((flag == "--kind" || flag == "-k") && !string.IsNullOrEmpty(next))
                {
                    evt.Kind = HookParser.NormalizeKind(next);
                    i++;
                }
                else if ((flag == "--agent" || flag == "-a") && !string.IsNullOrEmpty(next))
                {
                    evt.Agent = next;
                    i++;
                }
                else if ((flag == "--title" || flag == "-t") && !string.IsNullOrEmpty(next))
                {
                    evt.Title = next;
                    i++;
                }
                else if ((flag == "--body" || flag == "-b") && !string.IsNullOrEmpty(next))
                {
                    evt.Body = next;
                    i++;
                }
                else if ((flag == "--project" || flag == "-p") && !string.IsNullOrEmpty(next))
                {
                    evt.Project = next;
                    i++;
                }
                else if (flag == "--force" || flag == "-f")
                {
                    evt.Force = true;
                }
            }

            if (string.IsNullOrWhiteSpace(evt.Title))
            {
                evt.Title = evt.Kind == EventKind.Error
                    ? "发生错误"
                    : (evt.Kind == EventKind.Input ? "需要你输入" : "任务已完成");
            }

            IpcBridge.SendEvent(evt, true);
            return 0;
        }

        private static int RunDaemon()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, SingleInstanceMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Another NekoPing daemon is already running; exit quietly.
                    return 0;
                }

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                AppController controller = new AppController(app);
                app.Exit += delegate { controller.Dispose(); };
                app.Run();
                return 0;
            }
        }

        private static void PrintUsage()
        {
            Console.WriteLine("NekoPing - Lightweight anime catgirl desktop & badge notifier for AI Agents");
            Console.WriteLine("Usage:");
            Console.WriteLine("  NekoPing.exe [--daemon]                          Start desktop companion");
            Console.WriteLine("  NekoPing.exe hook <antigravity|claude-code|generic>  Read hook JSON from stdin");
            Console.WriteLine("  NekoPing.exe notify --kind <done|input|error> --title <t> --body <b> [--agent <a>] [--project <p>] [--force]");
            Console.WriteLine("  NekoPing.exe demo [done|input|error]             Trigger a live preview notification");
            Console.WriteLine("  NekoPing.exe clear                               Clear unread badge count");
            Console.WriteLine("  NekoPing.exe quit                                Stop running daemon");
        }
    }
}
