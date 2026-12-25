// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System;
using System.Collections.Generic;
using Asoyon.Core;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Components.Video;
using VRC.SDK3.Video.Components;
using VRC.SDKBase;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    public static class AsoEditorUrlResolver
    {
        public const double TIMEOUT = AsoK.DEF_LOAD_TIMEOUT;

        private const string EnabledKey = "Asoyon.EditorUrlResolver";

        private sealed class Job
        {
            public string url;
            public Object player;
            public Action<string> resolved;
            public Action<VideoError> failed;
            public AsoYtDlpRun run;
            public double startedAt;
            public string link = "";
            public VideoError error;
        }

        private static readonly Action<VRCUrl, int, Object, Action<string>, Action<VideoError>> Hook = Resolve;
        private static readonly List<Job> Jobs = new List<Job>();
        private static bool warnedMissing;

        public static bool Enabled
        {
            get { return EditorPrefs.GetBool(EnabledKey, true); }
            set
            {
                EditorPrefs.SetBool(EnabledKey, value);
                if (value) Install();
                else Uninstall();
            }
        }

        public static bool Installed
        {
            get { return VRCUnityVideoPlayer.StartResolveURLCoroutine == Hook; }
        }

        // True when another script holds the hook. This resolver then stays inactive.
        public static bool Displaced
        {
            get { return VRCUnityVideoPlayer.StartResolveURLCoroutine != null && !Installed; }
        }

        public static int Pending
        {
            get { return Jobs.Count; }
        }

        [InitializeOnLoadMethod]
        private static void Load()
        {
            AssemblyReloadEvents.beforeAssemblyReload += Abort;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            if (Enabled) Install();
        }

        public static void Install()
        {
            if (VRCUnityVideoPlayer.StartResolveURLCoroutine == null) VRCUnityVideoPlayer.StartResolveURLCoroutine = Hook;
        }

        public static void Uninstall()
        {
            if (Installed) VRCUnityVideoPlayer.StartResolveURLCoroutine = null;
            Abort();
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode) Abort();
        }

        // Drops all jobs without an answer, because the players that asked are being destroyed.
        public static void Abort()
        {
            foreach (Job job in Jobs) Stop(job);
            Jobs.Clear();
            EditorApplication.update -= Poll;
        }

        // Answers on a later editor update, never inside this call: the caller is still in LoadURL.
        public static void Resolve(VRCUrl url, int resolution, Object videoPlayer, Action<string> resolved, Action<VideoError> failed)
        {
            string text = url == null ? "" : url.Get() ?? "";
            Supersede(videoPlayer);
            Job job = new Job { url = text, player = videoPlayer, resolved = resolved, failed = failed, startedAt = EditorApplication.timeSinceStartup };

            int plan = AsoYtDlp.Plan(text);
            string binary = plan == AsoYtDlp.PLAN_RESOLVE ? AsoYtDlp.Find() : "";
            if (text.Trim().Length == 0)
            {
                job.error = VideoError.InvalidURL;
            }
            else if (plan == AsoYtDlp.PLAN_REJECT)
            {
                Debug.LogWarning("[asoyon] The URL holds characters that cannot be passed to yt-dlp: " + text, videoPlayer);
                job.error = VideoError.InvalidURL;
            }
            else if (plan == AsoYtDlp.PLAN_DIRECT)
            {
                job.link = text;
            }
            else if (binary.Length == 0)
            {
                if (!warnedMissing) Debug.LogWarning("[asoyon] yt-dlp was not found, so page URLs are not resolved in play mode. Start the VRChat client once or pick a binary in Tools > asoyon > Settings.");
                warnedMissing = true;
                job.link = text;
            }
            else if (!Start(job, binary, AsoYtDlp.ResolveArguments(text, resolution)))
            {
                job.error = VideoError.PlayerError;
            }

            // Removed first: Supersede can empty the list while Poll is still subscribed.
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
            Jobs.Add(job);
        }

        private static void Supersede(Object videoPlayer)
        {
            for (int i = Jobs.Count - 1; i >= 0; i--)
            {
                if (Jobs[i].player != videoPlayer) continue;
                Stop(Jobs[i]);
                Jobs.RemoveAt(i);
            }
        }

        private static bool Start(Job job, string binary, string arguments)
        {
            job.run = AsoYtDlpRun.Start(binary, arguments, out string problem);
            if (job.run == null) Debug.LogWarning("[asoyon] Could not start " + binary + ": " + problem, job.player);
            else Debug.Log("[asoyon] Resolving " + job.url + " with yt-dlp.", job.player);
            return job.run != null;
        }

        private static void Stop(Job job)
        {
            job.run?.Dispose();
            job.run = null;
        }

        private static void Poll()
        {
            List<Job> done = null;
            double now = EditorApplication.timeSinceStartup;
            for (int i = Jobs.Count - 1; i >= 0; i--)
            {
                Job job = Jobs[i];
                if (job.player != null && !Finish(job, now)) continue;
                Stop(job);
                Jobs.RemoveAt(i);
                if (job.player == null) continue;
                if (done == null) done = new List<Job>();
                done.Add(job);
            }
            if (Jobs.Count == 0) EditorApplication.update -= Poll;
            if (done == null) return;

            // Answered after the loop, because an answer may start a load that changes the list.
            for (int i = done.Count - 1; i >= 0; i--) Answer(done[i]);
        }

        private static bool Finish(Job job, double now)
        {
            if (job.run == null) return true;
            if (!job.run.Exited)
            {
                // A full yt-dlp continues through a whole playlist, so the first link is taken.
                job.link = AsoYtDlp.FirstUrl(job.run.Output);
                if (job.link.Length > 0) return true;
                if (now - job.startedAt < TIMEOUT) return false;
                Debug.LogWarning("[asoyon] yt-dlp gave no answer for " + job.url + " in " + TIMEOUT + " s.", job.player);
                job.error = VideoError.PlayerError;
                return true;
            }

            if (!job.run.Finished) return false;
            string errors = job.run.Errors;
            job.link = AsoYtDlp.FirstUrl(job.run.Output);
            if (job.link.Length > 0) return true;
            job.error = AsoYtDlp.ErrorFor(errors);
            string reason = AsoYtDlp.ErrorLine(errors);
            Debug.LogWarning("[asoyon] yt-dlp could not resolve " + job.url + (reason.Length > 0 ? ": " + reason : "."), job.player);
            return true;
        }

        private static void Answer(Job job)
        {
            try
            {
                if (job.link.Length > 0) job.resolved(job.link);
                else job.failed(job.error);
            }
            catch (Exception e)
            {
                Debug.LogException(e, job.player);
            }
        }
    }
}
