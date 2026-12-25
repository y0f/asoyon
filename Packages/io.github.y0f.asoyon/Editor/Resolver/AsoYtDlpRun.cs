// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Asoyon.Editor
{
    // One yt-dlp process. Nothing here blocks: callers poll it.
    public sealed class AsoYtDlpRun : IDisposable
    {
        // Seconds to wait for output after exit while another process still holds the pipes.
        private const double DRAIN = 1.0;

        private readonly StringBuilder output = new StringBuilder();
        private readonly StringBuilder errors = new StringBuilder();
        private readonly Stopwatch sinceExit = new Stopwatch();
        private volatile bool outputClosed;
        private volatile bool errorsClosed;
        private Process process;

        private AsoYtDlpRun()
        {
        }

        public string Output
        {
            get { lock (output) return output.ToString(); }
        }

        public string Errors
        {
            get { lock (errors) return errors.ToString(); }
        }

        public bool Exited
        {
            get { return process == null || process.HasExited; }
        }

        // True after exit, when the output is complete or DRAIN has passed.
        public bool Finished
        {
            get
            {
                if (!Exited) return false;
                if (process == null || (outputClosed && errorsClosed)) return true;
                // Never use WaitForExit: it waits for both pipes, and a child that outlives yt-dlp keeps them open.
                sinceExit.Start();
                return sinceExit.Elapsed.TotalSeconds >= DRAIN;
            }
        }

        // Null when the binary does not start; problem then says why.
        public static AsoYtDlpRun Start(string binary, string arguments, out string problem)
        {
            AsoYtDlpRun run = new AsoYtDlpRun();
            Process process = new Process();
            process.StartInfo = Hidden(binary, arguments);
            process.StartInfo.RedirectStandardOutput = true;
            process.StartInfo.RedirectStandardError = true;
            process.StartInfo.StandardOutputEncoding = Encoding.UTF8;
            process.StartInfo.StandardErrorEncoding = Encoding.UTF8;
            process.OutputDataReceived += (sender, line) => run.outputClosed = Append(run.output, line.Data);
            process.ErrorDataReceived += (sender, line) => run.errorsClosed = Append(run.errors, line.Data);
            try
            {
                process.Start();
            }
            catch (Exception e)
            {
                problem = e.Message;
                process.Dispose();
                return null;
            }
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            run.process = process;
            problem = "";
            return run;
        }

        // Null on a timeout.
        public static async Task<AsoYtDlpRun> Ask(string binary, string arguments, double seconds, CancellationToken token)
        {
            AsoYtDlpRun run = Start(binary, arguments, out string problem);
            if (run == null) throw new InvalidOperationException(problem);
            using (run)
            {
                Stopwatch clock = Stopwatch.StartNew();
                while (!run.Finished)
                {
                    if (clock.Elapsed.TotalSeconds > seconds) return null;
                    await Task.Delay(50, token).ConfigureAwait(false);
                }
                return run;
            }
        }

        public void Dispose()
        {
            if (process == null) return;
            try
            {
                if (!process.HasExited) Kill();
            }
            catch (InvalidOperationException)
            {
            }
            catch (Win32Exception)
            {
            }
            process.Dispose();
            process = null;
        }

        // The one-file yt-dlp runs in a child process, which a plain Kill leaves running.
        private void Kill()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                try
                {
                    Process.Start(Hidden("taskkill", "/T /F /PID " + process.Id)).Dispose();
                    return;
                }
                catch (Win32Exception)
                {
                }
            }
            process.Kill();
        }

        private static ProcessStartInfo Hidden(string file, string arguments)
        {
            return new ProcessStartInfo(file, arguments) { UseShellExecute = false, CreateNoWindow = true };
        }

        // Runs on pool threads. Returns true at the end of the stream.
        private static bool Append(StringBuilder target, string line)
        {
            if (line == null) return true;
            lock (target) target.Append(line).Append('\n');
            return false;
        }
    }
}
