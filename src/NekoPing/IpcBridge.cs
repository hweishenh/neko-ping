using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Text;
using System.Threading;

namespace NekoPing
{
    public class IpcBridge : IDisposable
    {
        public const string PipeName = "NekoPing.Pipe.v1";

        private volatile bool _running;
        private Thread _serverThread;
        private Action<NekoEvent> _onEvent;

        public void StartServer(Action<NekoEvent> onEvent)
        {
            _onEvent = onEvent;
            _running = true;
            _serverThread = new Thread(ServerLoop);
            _serverThread.IsBackground = true;
            _serverThread.Name = "NekoPing.PipeServer";
            _serverThread.Start();
        }

        private void ServerLoop()
        {
            while (_running)
            {
                try
                {
                    using (NamedPipeServerStream server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.In,
                        NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous))
                    {
                        IAsyncResult ar = server.BeginWaitForConnection(null, null);
                        while (_running && !ar.IsCompleted)
                        {
                            ar.AsyncWaitHandle.WaitOne(200);
                        }
                        if (!_running) break;

                        server.EndWaitForConnection(ar);
                        using (StreamReader reader = new StreamReader(server, Encoding.UTF8))
                        {
                            string payload = reader.ReadToEnd();
                            if (!string.IsNullOrWhiteSpace(payload) && _onEvent != null)
                            {
                                NekoEvent evt = JsonUtil.Deserialize<NekoEvent>(payload);
                                if (evt != null)
                                {
                                    _onEvent(evt);
                                }
                            }
                        }
                    }
                }
                catch
                {
                    Thread.Sleep(150);
                }
            }
        }

        public static bool SendEvent(NekoEvent evt, bool autoLaunchDaemon)
        {
            if (evt == null) return false;
            string json = JsonUtil.Serialize(evt);

            if (TryWriteToPipe(json, 180))
            {
                return true;
            }

            if (!autoLaunchDaemon)
            {
                return false;
            }

            // Launch companion daemon detached (UseShellExecute = true ensures zero inherited stdin/stdout pipe handles!)
            try
            {
                string exe = Assembly.GetExecutingAssembly().Location;
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exe;
                psi.Arguments = "--daemon";
                psi.UseShellExecute = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
            }
            catch
            {
                return false;
            }

            for (int attempt = 0; attempt < 15; attempt++)
            {
                Thread.Sleep(120);
                if (TryWriteToPipe(json, 220))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TryWriteToPipe(string json, int timeoutMs)
        {
            try
            {
                using (NamedPipeClientStream client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
                {
                    client.Connect(timeoutMs);
                    byte[] bytes = Encoding.UTF8.GetBytes(json);
                    client.Write(bytes, 0, bytes.Length);
                    client.Flush();
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public void Dispose()
        {
            _running = false;
            // Wake server loop gently by touching pipe if needed
            try
            {
                using (NamedPipeClientStream client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
                {
                    client.Connect(50);
                }
            }
            catch
            {
            }
        }
    }
}
