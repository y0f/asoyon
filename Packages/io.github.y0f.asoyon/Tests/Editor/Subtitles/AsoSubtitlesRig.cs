using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Asoyon.Core;
using Asoyon.Editor;
using NUnit.Framework;
using TMPro;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDK3.StringLoading;
using VRC.SDKBase;
using VRC.Udon;
using VRC.Udon.Common.Interfaces;

namespace Asoyon.Tests
{
    // The compiled programs of AsoSubtitles, AsoContent, AsoStrings and AsoPrefs in play mode, with a player set by hand.
    // Entering play mode reloads the domain, so Build runs before it and Begin after it.
    public class AsoSubtitlesRig
    {
        private const string Fixtures = "Packages/io.github.y0f.asoyon/Tests/Editor/Fixtures/Subtitles/";
        public const int Adder = 7;

        public UdonBehaviour Subtitles;
        public UdonBehaviour Content;
        public UdonBehaviour Prefs;
        public UdonBehaviour Strings;
        public TMP_Text Target;
        public string Language = "en";
        public readonly List<string> Sent = new List<string>();
        public readonly List<float> SentAt = new List<float>();

        public static void Build()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AsoContent content = Add<AsoContent>("Content");
            AsoPrefs prefs = Add<AsoPrefs>("Prefs");
            AsoStrings strings = Add<AsoStrings>("Strings");
            AsoSubtitlesSim subtitles = Add<AsoSubtitlesSim>("Subtitles");
            GameObject target = new GameObject("Target", typeof(RectTransform));
            target.SetActive(false);
            TextMeshProUGUI text = target.AddComponent<TextMeshProUGUI>();
            text.fontSize = 56f;
            subtitles.targets = new TMP_Text[] { text, null };
            subtitles.strings = strings;
            subtitles.simContent = content;
            subtitles.simPrefs = prefs;
            UdonSharpEditorUtility.CopyProxyToUdon(subtitles);
        }

        private static T Add<T>(string name) where T : UdonSharpBehaviour
        {
            GameObject host = new GameObject(name);
            host.SetActive(false);
            T proxy = host.AddUdonSharpComponent<T>();
            UdonSharpEditorUtility.CopyProxyToUdon(proxy);
            return proxy;
        }

        public IEnumerator Begin(Action<AsoSubtitlesRig> prepare = null)
        {
            VRCPlayerApi._GetCurrentLanguage = () => Language;
            VRCPlayerApi._GetPlayerById = id => id == Adder ? NamedPlayer("Tomo<b>_07") : null;
            VRCStringDownloader.StartDownload = (url, receiver) =>
            {
                Sent.Add(url.Get());
                SentAt.Add(Time.realtimeSinceStartup);
            };
            Content = Wake("Content");
            Prefs = Wake("Prefs");
            Strings = Wake("Strings");
            Subtitles = Wake("Subtitles");
            Target = (TMP_Text)((Array)Subtitles.GetProgramVariable("targets")).GetValue(0);
            string[][] table = AsoLocFiles.LoadTable(AsoLocFiles.LocalizationPath, out string[] codes, out string[] names, out bool[] draft);
            Strings.SetProgramVariable("table", table);
            Strings.SetProgramVariable("codes", codes);
            Strings.SetProgramVariable("names", names);
            Strings.SetProgramVariable("draft", draft);
            prepare?.Invoke(this);
            yield return null;
            yield return null;
        }

        private static UdonBehaviour Wake(string name)
        {
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name != name) continue;
                root.SetActive(true);
                UdonBehaviour udon = root.GetComponent<UdonBehaviour>();
                udon.InitializeUdonContent();
                return udon;
            }
            throw new InvalidOperationException("No object " + name);
        }

        private static VRCPlayerApi NamedPlayer(string name)
        {
            VRCPlayerApi player = new VRCPlayerApi { displayName = name };
            typeof(VRCPlayerApi).GetField("_isValid", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(player, true);
            return player;
        }

        public static string Path(string fixture)
        {
            return System.IO.Path.GetFullPath(Fixtures + fixture);
        }

        public static string Read(string fixture)
        {
            return File.ReadAllText(Path(fixture));
        }

        // One playlist; every entry has the tracks given for it as "lang|label|fixture" or "lang|label|https://...".
        public void Playlist(params string[][] entries)
        {
            List<string> langs = new List<string>();
            List<string> labels = new List<string>();
            List<TextAsset> assets = new List<TextAsset>();
            List<VRCUrl> urls = new List<VRCUrl>();
            VRCUrl[] mains = new VRCUrl[entries.Length];
            int[] starts = new int[entries.Length + 1];
            for (int i = 0; i < entries.Length; i++)
            {
                mains[i] = new VRCUrl("https://example.com/" + i + ".mp4");
                foreach (string track in entries[i])
                {
                    string[] part = track.Split('|');
                    langs.Add(part[0]);
                    labels.Add(part[1]);
                    bool link = part[2].StartsWith("https://");
                    assets.Add(link ? null : new TextAsset(Read(part[2])));
                    urls.Add(link ? new VRCUrl(part[2]) : VRCUrl.Empty);
                }
                starts[i + 1] = langs.Count;
            }
            Content.SetProgramVariable("listStart", new[] { 0, entries.Length });
            Content.SetProgramVariable("trackMain", mains);
            Content.SetProgramVariable("subStart", starts);
            Content.SetProgramVariable("subLang", langs.ToArray());
            Content.SetProgramVariable("subLabel", labels.ToArray());
            Content.SetProgramVariable("subAsset", assets.ToArray());
            Content.SetProgramVariable("subUrl", urls.ToArray());
        }

        public void PlayEntry(int mediaId, int entry)
        {
            Links();
            Play(mediaId, AsoQueue.PlaylistEntryId(0, entry), "https://example.com/" + entry + ".mp4");
        }

        public void Play(int mediaId, int entryId, string url)
        {
            Set("simMediaId", mediaId);
            Set("simEntryId", entryId);
            Set("simUrl", new VRCUrl(url));
            Set("simState", AsoK.L_PLAYING);
            Notify();
        }

        // The synced list of subtitle links, each as "lang|playerId|url".
        public void Links(params string[] links)
        {
            VRCUrl[] urls = new VRCUrl[links.Length];
            string[] langs = new string[links.Length];
            int[] by = new int[links.Length];
            for (int i = 0; i < links.Length; i++)
            {
                string[] part = links[i].Split('|');
                langs[i] = part[0];
                by[i] = int.Parse(part[1]);
                urls[i] = new VRCUrl(part[2]);
            }
            Set("simUrls", urls);
            Set("simLangs", langs);
            Set("simBy", by);
        }

        public void Set(string variable, object value)
        {
            Subtitles.SetProgramVariable(variable, value);
        }

        public T Get<T>(string variable)
        {
            return (T)Subtitles.GetProgramVariable(variable);
        }

        public T Prop<T>(string property)
        {
            Subtitles.SendCustomEvent("get_" + property);
            return (T)Subtitles.GetProgramVariable("__0_get_" + property + "__ret");
        }

        public object Call(string method, params object[] args)
        {
            return AsoUdonCall.Call(Subtitles, typeof(AsoSubtitles), method, args);
        }

        public void Notify()
        {
            Subtitles.SendCustomEvent("_OnMediaChanged");
        }

        public string Text
        {
            get { return Prop<string>("CurrentText"); }
        }

        public string Shown
        {
            get { return Target.text ?? ""; }
        }

        public int Notice
        {
            get { return Prop<int>("Notice"); }
        }

        public void AssertAlive()
        {
            Assert.IsTrue(Subtitles.enabled, "the program halted");
        }

        public IEnumerator Until(Func<bool> done, string what, float seconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                AssertAlive();
                Assert.Less(Time.realtimeSinceStartup, deadline, "timed out: " + what);
                yield return null;
            }
        }

        public IEnumerator Loaded()
        {
            yield return Until(() => Get<string>("loadedId") != null, "the track loads");
        }

        public static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        // The SDK runs delayed events on a disabled object, the client may not: without its program the behaviour gets none.
        public IEnumerator OffAndOn()
        {
            FieldInfo program = typeof(UdonBehaviour).GetField("_program", BindingFlags.Instance | BindingFlags.NonPublic);
            object loaded = program.GetValue(Subtitles);
            Subtitles.gameObject.SetActive(false);
            program.SetValue(Subtitles, null);
            yield return Wait(0.5f);
            program.SetValue(Subtitles, loaded);
            Subtitles.gameObject.SetActive(true);
        }

        // Moves the player to a time and waits until the next poll has read it.
        public IEnumerator At(float seconds)
        {
            Set("simPosition", seconds);
            float until = Time.time + AsoSubtitles.POLL_INTERVAL * 1.5f;
            while (Time.time < until) yield return null;
            AssertAlive();
        }

        public void Answer(AsoFakeDownload download)
        {
            Subtitles.RunEvent("_onStringLoadSuccess", ("IVRCStringDownload", (IVRCStringDownload)download));
        }

        public void Refuse(string url, int code)
        {
            AsoFakeDownload download = new AsoFakeDownload(url, null) { ErrorCode = code, Error = "error" };
            Subtitles.RunEvent("_onStringLoadError", ("IVRCStringDownload", (IVRCStringDownload)download));
        }
    }

    public class AsoFakeDownload : IVRCStringDownload
    {
        public AsoFakeDownload(string url, string text)
        {
            Url = new VRCUrl(url);
            Result = text;
            ResultBytes = text == null ? null : System.Text.Encoding.UTF8.GetBytes(text);
        }

        public string Result { get; }
        public byte[] ResultBytes { get; }
        public string Error { get; set; }
        public int ErrorCode { get; set; }
        public VRCUrl Url { get; }
        public IUdonEventReceiver UdonBehaviour { get { return null; } }
        public void StartDownload() { }
        public void CancelDownload() { }
    }

    // Serves the given files as /0, /1, ... on this machine, and 404 for anything else.
    public sealed class AsoTextServer : IDisposable
    {
        private readonly byte[][] files;
        private readonly HttpListener listener = new HttpListener();
        private readonly string root;

        public AsoTextServer(params byte[][] files)
        {
            this.files = files;
            TcpListener probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            root = "http://localhost:" + ((IPEndPoint)probe.LocalEndpoint).Port + "/";
            probe.Stop();
            listener.Prefixes.Add(root);
            listener.Start();
            listener.BeginGetContext(Answer, null);
        }

        public string Url(int file)
        {
            return root + file;
        }

        private void Answer(IAsyncResult result)
        {
            if (!listener.IsListening) return;
            HttpListenerContext context = listener.EndGetContext(result);
            listener.BeginGetContext(Answer, null);
            int file = int.Parse(context.Request.Url.AbsolutePath.Substring(1));
            if (file < files.Length) context.Response.OutputStream.Write(files[file], 0, files[file].Length);
            else context.Response.StatusCode = 404;
            context.Response.Close();
        }

        public void Dispose()
        {
            listener.Close();
        }
    }
}
