using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using PingShift.Domain;
using PingShift.UseCases.Ports;

namespace PingShift.Infrastructure.Relay
{
    /// <summary>Runs pathrelay.exe and keeps its latest status.</summary>
    public class RelayProcess : IRelay
    {
        static readonly TimeSpan Fresh = TimeSpan.FromSeconds(4);
        readonly string exe, keyFile;
        Process process;
        volatile PathStatus status;
        volatile string error;
        DateTime at;

        public RelayProcess(string exe, string keyFile)
        {
            this.exe = exe;
            this.keyFile = keyFile;
        }

        public PathStatus Status { get { return status; } }
        public string Error { get { return error; } }
        public bool Running { get { return process != null && !process.HasExited; } }
        public int Id { get { return process.Id; } }

        public bool Answering
        {
            get
            {
                PathStatus s = status;
                return Running && s != null && DateTime.UtcNow - at < Fresh && s.Answers.Length > 0;
            }
        }

        public bool Start(string server, string[] matchServers)
        {
            Stop();
            EndLeftovers();
            error = null;
            var p = new Process();
            p.StartInfo = new ProcessStartInfo(exe, "client --lines " + server + " \"" + keyFile + "\" " + string.Join(" ", matchServers))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            p.OutputDataReceived += (o, e) =>
            {
                PathStatus s = StatusLine.Parse(e.Data);
                if (s != null) { at = DateTime.UtcNow; status = s; }
            };
            p.ErrorDataReceived += (o, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) error = e.Data; };
            try { p.Start(); }
            catch (Win32Exception) { p.Dispose(); return false; }       // its file is missing, or Windows blocks it
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            process = p;
            return true;
        }

        public void Stop()
        {
            if (process != null)
            {
                End(process);
                process.Dispose();
                process = null;
            }
            status = null;
        }

        // Copies of this same exe that an earlier run of the app left behind.
        void EndLeftovers()
        {
            foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
                using (p) End(p, () => string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase));
        }

        static void End(Process p, Func<bool> ours = null)
        {
            try { if (!p.HasExited && (ours == null || ours())) { p.Kill(); p.WaitForExit(2000); } }
            catch (InvalidOperationException) { }           // it ended by itself just now
            catch (Win32Exception) { }                      // Windows doesn't allow it
        }
    }
}
