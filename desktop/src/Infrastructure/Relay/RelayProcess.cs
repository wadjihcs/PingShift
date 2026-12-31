using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.Infrastructure.Relay
{
    /// <summary>Runs pathrelay.exe and keeps its latest status.</summary>
    public class RelayProcess : IRelay
    {
        static readonly TimeSpan Fresh = TimeSpan.FromSeconds(4);
        readonly string exe, keyFile;
        readonly Detour detour;
        Process process;
        volatile PathStatus status;
        volatile string error;
        DateTime at;

        public RelayProcess(string exe, string keyFile, Detour detour)
        {
            this.exe = exe;
            this.keyFile = keyFile;
            this.detour = detour;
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
            string ways = string.Join(",", new[] { server }.Concat(detour.Open()));
            var p = new Process();
            p.StartInfo = new ProcessStartInfo(exe, "client --lines " + ways + " \"" + keyFile + "\" " + string.Join(" ", matchServers))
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
            catch (Win32Exception) { p.Dispose(); detour.Close(); return false; }       // its file is missing, or Windows blocks it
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
            detour.Close();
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
