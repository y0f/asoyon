// asoyon by y0f (jonathan)
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Asoyon.Editor
{
    // One yt-dlp process. Nothing here waits for it: the caller looks again later.
    public sealed class AsoYtDlpRun : IDisposable
    {
        // How long the output of a binary that has ended is waited for when something else still holds its pipes.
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

        // Exited, and its output is complete.
        public bool Finished
        {
            get
            {
                if (!Exited) return false;
                if (process == null || (outputClosed && errorsClosed)) return true;
                // Never WaitForExit: it waits for the end of both pipes, and a child that outlives yt-dlp holds them open.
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

        // Null when there was no answer in time.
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

        // yt-dlp is a one-file program that works in a child of itself, which outlives a plain Kill.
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

        // The readers run on pool threads. True at the end of the stream.
        private static bool Append(StringBuilder target, string line)
        {
            if (line == null) return true;
            lock (target) target.Append(line).Append('\n');
            return false;
        }
    }
}
