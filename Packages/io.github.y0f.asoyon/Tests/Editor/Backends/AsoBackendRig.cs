using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Asoyon.Core;
using NUnit.Framework;
using UnityEngine;
using VRC.SDK3.Video.Components.Base;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // Shared by the backend tests: objects that are destroyed after each test, the event names of the probes
    // and a way to let time pass for a backend, because Time.time stands still in an EditMode test.
    public abstract class AsoBackendRig
    {
        private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();

        [TearDown]
        public void DestroyMade()
        {
            foreach (UnityEngine.Object o in made)
            {
                if (o != null) UnityEngine.Object.DestroyImmediate(o);
            }
            made.Clear();
        }

        protected T Keep<T>(T o) where T : UnityEngine.Object
        {
            o.hideFlags = HideFlags.HideAndDontSave;
            made.Add(o);
            return o;
        }

        protected GameObject NewObject(string name)
        {
            return Keep(new GameObject(name));
        }

        protected static VRCUrl Url(string text)
        {
            return new VRCUrl(text);
        }

        public static string Describe(int ev, int serial, int arg)
        {
            switch (ev)
            {
                case AsoK.EV_BACKEND_READY: return "ready " + serial;
                case AsoK.EV_BACKEND_START: return "start " + serial;
                case AsoK.EV_BACKEND_END: return "end " + serial;
                case AsoK.EV_BACKEND_LOOP: return "loop " + serial;
                case AsoK.EV_BACKEND_ERROR: return "error " + serial + " " + arg;
                case AsoK.EV_BACKEND_TEXTURE: return "texture " + arg;
                default: return "unknown " + ev;
            }
        }

        // Moves the due time of the texture poll into the past, as if the seconds had gone by.
        protected static void Elapse(AsoBackend backend, float seconds)
        {
            FieldInfo due = typeof(AsoBackend).GetField("pollDue", BindingFlags.Instance | BindingFlags.NonPublic);
            if (due == null) throw new InvalidOperationException("AsoBackend.pollDue is gone");
            due.SetValue(backend, (float)due.GetValue(backend) - seconds);
        }

        protected static float PollDue(AsoBackend backend)
        {
            return (float)typeof(AsoBackend).GetField("pollDue", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(backend);
        }

        protected static void Enable(AsoBackend backend)
        {
            typeof(AsoBackend).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(backend, null);
        }

        // Moves the first start of the AVPro load into the past.
        protected static void ElapseStart(AsoBackend backend, float seconds)
        {
            FieldInfo at = typeof(AsoBackendAVPro).GetField("startedAt", BindingFlags.Instance | BindingFlags.NonPublic);
            at.SetValue(backend, (float)at.GetValue(backend) - seconds);
        }
    }

    // The components of the tests live in this file, behind a class that is no component: Unity refuses to add
    // a component whose script lies in an editor assembly, and a script is a file with a component it can name.

    // Stands in for a VRChat video component: records every call and reports what the test sets.
    public class AsoFakeVideoPlayer : BaseVRCVideoPlayer
    {
        public readonly List<string> calls = new List<string>();
        public bool loop;
        public bool playing;
        public bool isReady;
        public float time;
        public float duration;
        public int width;
        public int height;
        public Action onLoad;
        public Action onStop;

        public override bool Loop
        {
            get { return loop; }
            set { loop = value; calls.Add("loop " + value); }
        }

        public override bool IsPlaying { get { return playing; } }
        public override bool IsReady { get { return isReady; } }
        public override int VideoWidth { get { return width; } }
        public override int VideoHeight { get { return height; } }

        public override void LoadURL(VRCUrl url)
        {
            calls.Add("load " + url.Get());
            if (onLoad != null) onLoad();
        }

        public override void PlayURL(VRCUrl url) { calls.Add("playurl " + url.Get()); }
        public override void Play() { calls.Add("play"); }
        public override void Pause() { calls.Add("pause"); }

        public override void Stop()
        {
            calls.Add("stop");
            if (onStop != null) onStop();
        }

        public override void SetTime(float value) { calls.Add("seek " + value.ToString(CultureInfo.InvariantCulture)); }
        public override float GetTime() { return time; }
        public override float GetDuration() { return duration; }
    }

    // The backends with the events they raise on their player written to a list.
    public class AsoProbeUnity : AsoBackendUnity
    {
        public readonly List<string> events = new List<string>();

        protected override void Raise(int ev, int arg)
        {
            events.Add(AsoBackendRig.Describe(ev, serial, arg));
        }
    }

    public class AsoProbeAVPro : AsoBackendAVPro
    {
        public readonly List<string> events = new List<string>();

        protected override void Raise(int ev, int arg)
        {
            events.Add(AsoBackendRig.Describe(ev, serial, arg));
        }
    }

    public class AsoProbeSim : AsoBackendSim
    {
        public readonly List<string> events = new List<string>();

        protected override void Raise(int ev, int arg)
        {
            events.Add(AsoBackendRig.Describe(ev, serial, arg));
        }
    }
}
