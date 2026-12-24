using System.Collections.Generic;
using System.Linq;

namespace Asoyon.Tests
{
    public static class AsoLintCases
    {
        private static AsoLintCase Case(string rule, string name)
        {
            return new AsoLintCase(AsoLint.Rules.First(r => r.Id == rule), name);
        }

        public static IEnumerable<AsoLintCase> All()
        {
            yield return Case("L1", "per-frame events").Udon("AsoShortcuts.cs", @"
    public class AsoShortcuts : UdonSharpBehaviour {
        private void Update() { }
        private void LateUpdate() { } //!
    }").Udon("AsoOverlay.cs", @"
    public class AsoOverlay : UdonSharpBehaviour {
        public override void PostLateUpdate() { }
        void Update() { } //!
    }").Udon("AsoOutput.cs", @"
    public class AsoOutput : UdonSharpBehaviour {
        void FixedUpdate() { } //!
        public override void PostLateUpdate() { } //!
        public void Update(int step) { }
        public void _Update() { }
    }");

            yield return Case("L2", "delayed-frame call sites").Udon("AsoPlayer.Shell.cs", @"
    public partial class AsoPlayer : UdonSharpBehaviour {
        private string _next;
        private void _Pump() { SendCustomEventDelayedFrames(nameof(_T_Pump), 1); }
        public void _T_Pump() { }
        private void _Other() {
            SendCustomEventDelayedFrames(nameof(_T_Pump), 1); //!
        }
        public void _Loop() {
            SendCustomEventDelayedFrames(""_Loop"", 1); //!
        }
        private void _Computed() {
            SendCustomEventDelayedFrames(_next, 1); //!
        }
    }").Udon("AsoSubtitles.cs", @"
    public class AsoSubtitles : UdonSharpBehaviour {
        public UdonSharpBehaviour other;
        public void _Begin() { SendCustomEventDelayedFrames(nameof(_ParseSlice), 1); }
        public void _ParseSlice() { SendCustomEventDelayedFrames(nameof(_ParseSlice), 1); }
        public void _Poke() {
            other.SendCustomEventDelayedFrames(""_ParseSlice"", 1);
            other.SendCustomEventDelayedFrames(""_Render"", 2); //!
        }
    }");

            AsoLintAllow[] unbounded =
            {
                new AsoLintAllow("AsoTitles.cs", null, "_Spin", false, "test"),
                new AsoLintAllow("AsoTitles.cs", null, "_Ping", false, "test"),
                new AsoLintAllow("AsoTitles.cs", null, "_Pong", false, "test"),
                new AsoLintAllow("AsoTitles.cs", null, "_Once", false, "test"),
            };
            yield return new AsoLintCase(new AsoLintL2(unbounded), "loops that are not declared bounded").Udon("AsoTitles.cs", @"
    public class AsoTitles : UdonSharpBehaviour {
        public void _Spin() {
            SendCustomEventDelayedFrames(nameof(_Spin), 1); //!
        }
        public void _Ping() {
            SendCustomEventDelayedFrames(nameof(_Pong), 1); //!
        }
        public void _Pong() {
            SendCustomEventDelayedFrames(nameof(_Ping), 1); //!
        }
        public void _Start() { SendCustomEventDelayedFrames(nameof(_Once), 1); }
        public void _Once() { }
    }");

            yield return Case("L3", "renderer materials").Udon("AsoOutput.cs", @"
    public class AsoOutput : UdonSharpBehaviour {
        public Renderer screen;
        public MeshRenderer mesh;
        public Material material;
        public AsoOutput other;
        public void _Apply() {
            Material a = screen.material; //!
            Material[] b = mesh.materials; //!
            Material c = screen.sharedMaterial; //!
            Material[] d = mesh.sharedMaterials; //!
            Material e = other.material;
            material = e;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            screen.SetPropertyBlock(block, 0);
        }
    }").Udon("AsoBackendAVPro.cs", @"
    public class AsoBackendAVPro : UdonSharpBehaviour {
        public Renderer captureRenderer;
        public Texture _Texture() {
            Material m = captureRenderer.sharedMaterial;
            captureRenderer.sharedMaterial = m; //!
            Material copy = captureRenderer.material; //!
            return m.mainTexture;
        }
    }");

            yield return Case("L4", "hot methods").Udon("AsoPlayer.Shell.cs", @"
    public partial class AsoPlayer : UdonSharpBehaviour {
        private const string Prefix = ""[asoyon] "" + ""tick"";
        private string _text;
        public void _T_Tick() {
            int x = 3;
            int y = x + 1;
            _text = ""a"" + x; //!
            _text = $""{x}""; //!
            _text = x.ToString(); //!
            _text = string.Format(""{0}"", y); //!
            _text += ""b""; //!
            _text = string.Concat(_text, _text); //!
            _text = Prefix;
        }
        private void _Pump() {
            Debug.Log(""pump "" + _text); //!
        }
        public void _T_Flush() { _text = ""a"" + _text; }
    }").Udon("AsoBackendUnity.cs", @"
    public class AsoBackendUnity : UdonSharpBehaviour {
        public void _PollTexture() {
            Debug.Log(name + "" polled""); //!
        }
        public void _OnCuePoll() {
            string s = 1.ToString(); //!
        }
    }").Core("AsoSubCue.cs", @"
    public static class AsoSubCue {
        // aso-lint: hot
        public static int Find(int[] starts, int t) {
            string s = ""t="" + t; //!
            return s.Length;
        }
        public static string Describe(int t) { return ""t="" + t; }
        public static void _Pump(int t) { string s = ""t="" + t; }
    }");

            yield return Case("L5", "network callable").Udon("AsoPlayer.Net.cs", @"
    public partial class AsoPlayer : UdonSharpBehaviour {
        [NetworkCallable] public void NetAck(int target, int reqId) { }
        [NetworkCallable(1)] public void NetRollCall(int nonce) { }
        [NetworkCallable] public void Ack(int target) { } //!
        [VRC.SDK3.UdonNetworkCalling.NetworkCallableAttribute] public void _NetQuiet(int a) { } //!
    }").Udon("AsoAudio.cs", @"
    public class AsoAudio : UdonSharpBehaviour {
        [NetworkCallable] public void NetVolume(float volume) { } //!
    }");

            yield return Case("L5b", "typed senders").Udon("AsoPlayer.Net.cs", @"
    public partial class AsoPlayer : UdonSharpBehaviour {
        private int _field;
        [NetworkCallable] public void NetA(int a, float b) { }
        [NetworkCallable] public void NetB(int a) { }
        [NetworkCallable] public void NetC(string s, VRCUrl u) { }
        [NetworkCallable] public void NetD(int a) { }
        [NetworkCallable] public void NetE(int a) { }
        [NetworkCallable] public void NetF(int a) { }
        [NetworkCallable] public void NetG(int a) { }
        [NetworkCallable] public void NetH(int a) { }
        [NetworkCallable] public void NetI(int a) { }
        [NetworkCallable] public void NetJ(byte a) { }
        public void Plain(int a) { }

        private void _SendA(int a, float b) { SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetA), a, b); }
        private void _SendB(double a) {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetB), a); //!
        }
        private void _SendC(string s) {
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetC), s, null); //!
        }
        private void _SendD(int a) {
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetD), a + 1); //!
        }
        private void _SendE(int a) {
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetE), a, a); //!
        }
        public void _SendF(int a) {
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetF), a); //!
        }
        private void Relay(int a) {
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetF), a); //!
        }
        void _SendG(int a) { SendCustomNetworkEvent(NetworkEventTarget.All, ""NetG"", a); }
        private void _SendGAgain(int a) {
            SendCustomNetworkEvent(NetworkEventTarget.Others, nameof(NetG), a); //!
        }
        private void _SendPlain(int a) {
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(Plain), a); //!
        }
        private void _SendMissing(int a) {
            SendCustomNetworkEvent(NetworkEventTarget.All, ""NetNope"", a); //!
        }
        private void _SendH(int a) {
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetH), _field); //!
        }
        private void _SendI(string eventName, int a) {
            SendCustomNetworkEvent(NetworkEventTarget.All, eventName, a); //!
        }
        private void _SendJ(int a) {
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetJ), a); //!
        }
        [NetworkCallable] public void NetK(int a, string s) { }
        [NetworkCallable] public void NetL(int a, VRCUrl u) { }
        private void _SendK(int a, string s) { SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetK), a, s); }
        private void _SendL(int a, VRCUrl u) {
            if (u == null) u = VRCUrl.Empty; //!
            a++; //!
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetL), a, u);
        }
        private void _Execute(string s, VRCUrl u) {
            _SendK(1, null); //!
            _SendK(default, s);
            _SendK(1, """");
            _SendL(1, default); //!
            _SendL(1, VRCUrl.Empty);
            _SendL(a: 1, u: null); //!
        }
    }").Udon("AsoPlayer.Shell.cs", @"
    public partial class AsoPlayer {
        private void _Resend(string s) {
            _SendK(2, s);
            _SendK(2, default(string)); //!
        }
    }").Udon("AsoUI.cs", @"
    public class AsoUI : UdonSharpBehaviour {
        public AsoPlayer player;
        private void _SendB(int a) {
            player.SendCustomNetworkEvent(NetworkEventTarget.All, ""NetB"", a); //!
        }
    }");

            yield return Case("L6", "public parameterless methods").Udon("AsoPlayer.Api.cs", @"
    public partial class AsoPlayer : UdonSharpBehaviour {
        public void Play() { } //!
        public int Count() { return 0; } //!
        public VRCUrl Url() { return null; } //!
        public void _Play() { }
        public void Seek(float seconds) { }
        void Hidden() { }
        internal void Internal() { }
        public override void Interact() { }
        public void Start() { }
        public int Phase { get { return 0; } }
    }").Udon("AsoQueueStore.cs", @"
    public class AsoQueueStore : UdonSharpBehaviour {
        public int Total() { return 0; } //!
        public int IdAt(int i) { return 0; }
    }").Udon("AsoHistoryStore.cs", @"
    public class AsoHistoryStore : UdonSharpBehaviour {
        public void Clear() { } //!
    }").Udon("AsoUI.cs", @"
    public class AsoUI : UdonSharpBehaviour {
        public void Toggle() { }
    }");

            yield return Case("L7", "core purity").Raw("Runtime/Core/AsoTime.cs", @"#if COMPILER_UDONSHARP
using VRC.SDKBase;
#endif
namespace Asoyon.Core {
    public static class AsoTime {
        public static double Delta(double now, double then) {
#if COMPILER_UDONSHARP
            return Networking.CalculateServerDeltaTime(now, then);
#else
            return now - then;
#endif
        }
        public static bool Master() {
            return VRC.SDKBase.Networking.IsMaster; //!
        }
    }
}").Core("AsoSync.cs", @"
    using Net = VRC.SDKBase.Networking; //!
    using static VRC.SDKBase.Networking; //!
    using static System.Math;
    public static class AsoSync {
        public static bool J() {
            return Net.IsMaster; //!
        }
        public static bool K() {
            return IsClogged; //!
        }
        public static int L(int Networking) {
            int IsMaster = Abs(Networking);
            return Networking + IsMaster;
        }
        public static void A(ref int x) { } //!
        public static void B(out int x) { x = 0; } //!
        public static int C(in int x) { return x; } //!
        public static int D(UnityEngine.GameObject target) { return 0; } //!
        public static float E(float t) { return UnityEngine.Mathf.Abs(t); }
        public static string F(VRC.SDKBase.VRCUrl url) { return url.Get(); }
        public static bool G() {
            return VRC.SDKBase.Networking.IsClogged; //!
        }
        public static int H(object o) {
            UnityEngine.Transform[] all = null; //!
            return ((UnityEngine.Component)o).name.Length; //!
        }
        public static int I(int[] cmdI, double[] cmdD) { return cmdI.Length; }
    }").Udon("AsoAudio.cs", @"
    public class AsoAudio : UdonSharpBehaviour {
        public GameObject target;
        private void _Get(out int x) { x = Networking.IsMaster ? 1 : 0; }
    }");

            yield return Case("L8", "synced fields").Udon("AsoPlayer.cs", @"
    public partial class AsoPlayer : UdonSharpBehaviour {
        [UdonSynced] public int mediaId;
    }").Udon("AsoQueueStore.cs", @"
    public class AsoQueueStore : UdonSharpBehaviour {
        [UdonSynced] public int qRev;
    }").Udon("AsoPlayer.Shell.cs", @"
    public partial class AsoPlayer {
        [UdonSynced] public int extra; //!
    }").Udon("AsoAudio.cs", @"
    public class AsoAudio : UdonSharpBehaviour {
        [UdonSynced] public float volume; //!
        [UdonSynced(UdonSyncMode.Linear), HideInInspector] public float smooth; //!
        [UdonSharp.UdonSyncedAttribute] public bool muted; //!
        [HideInInspector] public bool local;
    }");

            yield return Case("L9", "stamps are never ordered").Core("AsoRole.cs", @"
    public static class AsoRole {
        public static int Check(int[] bagI, int rev, int reqId) {
            if (bagI[AsoK.I_REV] != rev) return 1;
            if (bagI[AsoK.I_REV] > rev) return 2; //!
            if (rev <= 0) return 3; //!
            if (0 < (bagI[AsoK.I_APPLIED_MEDIA_ID])) return 4; //!
            if (bagI[AsoK.I_REV] - rev >= 1) return 5; //!
            int newest = System.Math.Max(bagI[AsoK.I_QREV_SEEN], 3); //!
            for (int i = 0; i < AsoK.I_REV; i++) newest++;
            int prev = 0;
            if (prev < reqId) return 6;
            if (bagI[AsoK.I_COUNT] > 0) return 7;
            if (bagI[AsoK.I_QREV_SEEN] == bagI[AsoK.I_REV]) return 8;
            if (Lookup(bagI, rev) >= 0) return 9;
            if (Lookup(bagI, 0) + rev >= 0) return 10; //!
            if (bagI[Lookup(bagI, rev)] > 0) return 11;
            return System.Math.Max(newest, reqId);
        }
        private static int Lookup(int[] bagI, int rev) { return rev == bagI[0] ? 0 : -1; }
    }").Udon("AsoPlayer.cs", @"
    public partial class AsoPlayer : UdonSharpBehaviour {
        public int mediaId; public int discSeq; public int qRev; public int hRev; public int reloadSeq; public int authSeq;
        public int revSeen; public int qRevSeen; public int entryId;
        public AsoPlayer other;
        public bool _Newer(int expectDiscSeq) {
            if (mediaId < other.mediaId) return true; //!
            if (other.qRev >= 2) return true; //!
            if (expectDiscSeq > discSeq) return true; //!
            if (hRev > 0 || reloadSeq < 0 || authSeq <= 1) return true; //!
            if (revSeen > 1) return true; //!
            if (this.qRevSeen >= 1) return true; //!
            if (Mathf.Min(mediaId, 4) == 4) return true; //!
            if (entryId > 0) return true;
            return mediaId == other.mediaId && discSeq != expectDiscSeq;
        }
    }");

            yield return Case("L10", "one clock").Udon("AsoPlayer.Shell.cs", @"
    public partial class AsoPlayer : UdonSharpBehaviour {
        private double _Now() { return Networking.GetServerTimeInSeconds(); }
        private int _Ms() {
            return Networking.GetServerTimeInMilliseconds(); //!
        }
    }").Udon("AsoAudio.cs", @"
    public class AsoAudio : UdonSharpBehaviour {
        private double _Now() {
            return Networking.GetServerTimeInSeconds(); //!
        }
        private System.DateTime _Date() {
            return Networking.GetNetworkDateTime(); //!
        }
    }").Core("AsoTime.cs", @"
    public static class AsoTime {
        public static double Now() {
            return VRC.SDKBase.Networking.GetServerTimeInSeconds(); //!
        }
    }");

            yield return Case("L11", "string indexing").Core("AsoText.cs", @"
    public static class AsoText {
        public static int Scan(string s, string[] parts, int i) {
            char a = s[i]; //!
            char[] chars = s.ToCharArray();
            char b = chars[i];
            string part = parts[0];
            char c = parts[0][1]; //!
            char d = s.Substring(1)[0]; //!
            char e = (s + part)[i]; //!
            return s.IndexOf('x', i) + a + b + c + d + e;
        }
    }").Udon("AsoTitles.cs", @"
    public class AsoTitles : UdonSharpBehaviour {
        public string[] defHost;
        public string host;
        public bool _Dotted(int i) {
            if (host[0] == '.') return true; //!
#if UNITY_ANDROID
            if (defHost[i][0] == '.') return true; //!
#endif
            return defHost[i] == host;
        }
    }");

            yield return Case("L12", "entry-point pattern").Udon("AsoPlayer.Shell.cs", @"
    public partial class AsoPlayer : UdonSharpBehaviour {
        private object[] _bag;
        private bool _inPump;
        private int _lastReqId;
        private int[] _argI;

        private void _EnsureInit() { if (_bag == null) _bag = new object[4]; }
        private void _Pump() { while (AsoKernel.Pending(_bag) > 0) AsoKernel.Step(_bag); }
        private void _Sneak() {
            AsoKernel.Step(_bag); //!
        }
        private int _Count() { return _bag.Length; }

        public void _T_Tick() { _EnsureInit(); AsoKernel.Post(_bag, 1); _Pump(); }
        public void _T_Early() {
            AsoKernel.Post(_bag, 1); //!
            _EnsureInit();
            _Pump();
        }
        public void _T_Pump() { _Pump(); } //!
        public int Seek(float seconds) {
            _EnsureInit();
            _lastReqId = AsoKernel.PostRequest(_bag, 1);
            if (_inPump) return _lastReqId;
            int id = _lastReqId;
            _Pump();
            return id;
        }
        public int SeekField(float seconds) {
            _EnsureInit();
            _Pump(); //!
            return _lastReqId;
        }
        public int SeekParameter(float seconds, int id) {
            _EnsureInit();
            _Pump(); //!
            return id;
        }
        public void _After() {
            _EnsureInit();
            _Pump(); //!
            _argI[0] = 1;
        }
        public void _Branch(bool go) {
            _EnsureInit();
            if (go) { _Pump(); } else _Pump();
        }
        public void _BranchThenWork(bool go) {
            _EnsureInit();
            if (go) _Pump(); //!
            _argI[0] = 1;
        }
        public void _Loop() {
            _EnsureInit();
            for (int i = 0; i < 2; i++) {
                _Pump(); //!
            }
        }
        public bool _Value() {
            _EnsureInit();
            bool done = AsoKernel.Pending(_bag) == 0;
            if (!done) _Pump();
            return done;
        }
        public override void OnDeserialization() {
            AsoKernel.Post(_bag, 2); //!
            _Pump();
        }
        private void Start() { _EnsureInit(); _Pump(); }
        void OnEnable() { _Pump(); } //!
        public int Phase { get { _EnsureInit(); return _bag.Length; } }
        public int Raw { get { return _bag.Length; } } //!
        public int Arrow => _Count(); //!
        public int _UseHelper() { return _Count(); } //!
        public int _Guarded(bool skip) {
            if (skip) return 0;
            _EnsureInit();
            return _Count();
        }
        public int _EnsuredInBranch(bool go) {
            if (go) { _EnsureInit(); }
            return _Count(); //!
        }
        private int Slot { get { return _bag.Length; } }
        private int SlotArrow => _bag.Length;
        private int SlotSafe { get { _EnsureInit(); return _bag.Length; } }
        public int _ViaProperty() { return Slot; } //!
        public int _ViaArrowProperty() { return this.SlotArrow; } //!
        public int _ViaSafeProperty() { return SlotSafe; }
        public int _ViaEnsuredProperty() { _EnsureInit(); return Slot + SlotArrow; }
        private void _PostAndPump() { AsoKernel.Post(_bag, 1); _Pump(); }
        public void _Wrapped() {
            _EnsureInit();
            _PostAndPump(); //!
            _argI[0] = (int)_bag[0];
        }
        public void _WrappedTail() { _EnsureInit(); _PostAndPump(); }
        public void _Twice() {
            _EnsureInit();
            _WrappedTail(); //!
            _WrappedTail();
        }
        public int _ReturnsSeek() { return Seek(0f); }
        public void _ByEvent() {
            _EnsureInit();
            SendCustomEvent(nameof(_Pump)); //!
        }
        public void _ByEventLiteral() {
            _EnsureInit();
            SendCustomEvent(""_Pump""); //!
            _argI[0] = 1;
        }
        public void _ByEventWrapped() {
            _EnsureInit();
            SendCustomEvent(nameof(_WrappedTail)); //!
            _argI[0] = 1;
        }
        public void _ByEventTail() { SendCustomEvent(nameof(_WrappedTail)); }
        public void _EarlyReturn(bool a) {
            _EnsureInit();
            if (a) { _Pump(); return; }
            _argI[0] = 1;
        }
        public int _EarlyReturnLocal(bool a) {
            _EnsureInit();
            int id = _lastReqId;
            if (a) { _Pump(); return (id); }
            _argI[0] = 1;
            return id;
        }
        public int _EarlyReturnField(bool a) {
            _EnsureInit();
            if (a) {
                _Pump(); //!
                return _lastReqId;
            }
            return 0;
        }
        public void _OnStore(int which) { _EnsureInit(); _argI[0] = which; AsoKernel.Post(_bag, 3); _Pump(); }
        public static int Version() { return 1; }
    }").Udon("AsoQueueStore.cs", @"
    public class AsoQueueStore : UdonSharpBehaviour {
        public AsoPlayer player;
        public override void OnDeserialization() { player._OnStore(0); }
        public void _Changed() {
            player._OnStore(1); //!
            player = null;
        }
    }").Udon("AsoUI.cs", @"
    public class AsoUI : UdonSharpBehaviour {
        private object[] _bag;
        private void _Pump() { }
        public void _Refresh() {
            _Pump();
            AsoKernel.Step(_bag); //!
        }
    }");

            yield return Case("L13", "numeric casts and wide integers").Core("AsoSync.cs", @"
    public static class AsoSync {
        public const int OFFSET = unchecked((int)2166136261);
        public const double WRAP = 4294967296;
        public const byte SMALL = (byte)3;
        public static int A(double d) { return (int)d; } //!
        public static byte B(int i) { return (byte)i; } //!
        public static double C(int i) { return (double)i; }
        public static float D(int i) { return (float)i; }
        public static float E(double d) { return (float)d; } //!
        public static int F(char c) { return (int)c; }
        public static char G(int i) { return (char)i; } //!
        public static int H(int x) {
            long wide = x; //!
            return x;
        }
        public static int I(uint u) { return 0; } //!
        public static int J(int x) { return (x >> 3) & 0x1FFFFFFF; }
        public static double K(int x) { return x / 2147483648.0; }
        public static int L(int x) {
            var big = 5L; //!
            return x;
        }
        public static int M(double d) { return System.Convert.ToInt32(d); } //!
        public static double N(int i) { return System.Convert.ToDouble(i); }
        public static int O(int x) {
            return AsoNum.ToIntSat(x & 0xFFFFFFFF); //!
        }
        public static int P(ulong[] values) { return 0; } //!
        public static int Q(object o) { return (int)o; }
        public static int R(int[] values) { return values.Length; }
    }").Core("AsoNum.cs", @"
    public static class AsoNum {
        public static int ToIntSat(double v) { return (int)v; }
        public static byte MaskByte(int v) { return (byte)(v & 0xFF); }
        public static int Hash(int v) {
            long h = v; //!
            return v;
        }
    }").Udon("AsoAudio.cs", @"
    public class AsoAudio : UdonSharpBehaviour {
        public float volume;
        public byte phase;
        public int _Level() {
            long ticks = 0;
            int level = (int)volume; //!
            phase = (byte)level; //!
            sbyte s = (sbyte)phase; //!
            float f = level;
            return level + (int)f; //!
        }
    }");

            yield return Case("L14", "culture").Core("AsoText.cs", @"
    public static class AsoText {
        public static string Bad(string s, float f, double d, int i) {
            int a = int.Parse(s); //!
            double.TryParse(s, out d); //!
            float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f);
            int b = int.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
            int c = System.Convert.ToInt32(s); //!
            string t = f.ToString(); //!
            t = d.ToString(""F2""); //!
            t = d.ToString(System.Globalization.CultureInfo.InvariantCulture);
            t = d.ToString(""F2"", System.Globalization.CultureInfo.InvariantCulture);
            t = i.ToString();
            t = ""x"" + f; //!
            t = ""x"" + i;
            t = $""{d} s""; //!
            t = $""{i} s"";
            t = string.Format(""{0}"", d); //!
            t = string.Format(System.Globalization.CultureInfo.InvariantCulture, ""{0}"", d);
            t += d; //!
            t = System.Convert.ToString(f); //!
            decimal m = 1;
            t = m.ToString(); //!
            a = int.Parse(s, System.Globalization.NumberStyles.Integer, null); //!
            t = d.ToString(""F2"", null); //!
            t = d.ToString(System.Globalization.CultureInfo.CurrentCulture); //!
            t = d.ToString(provider: default, format: ""F2""); //!
            t = d.ToString(provider: System.Globalization.CultureInfo.InvariantCulture, format: ""F2"");
            System.IFormatProvider own = System.Globalization.CultureInfo.InvariantCulture;
            t = d.ToString(own); //!
            t = string.Format(null, ""{0}"", d); //!
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append(d); //!
            sb.Append(f).Append(i); //!
            sb.AppendFormat(""{0}"", m); //!
            sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, ""{0}"", d);
            sb.Append(i).Append(s).Append(AsoText.Bad(s, f, d, i));
            return t + a + b + c;
        }
    }");

            yield return Case("L15", "request methods refuse network calls").Udon("AsoPlayer.Api.cs", @"
    public partial class AsoPlayer : UdonSharpBehaviour {
        private bool _inPump;
        public int Seek(float seconds) { if (NetworkCalling.InNetworkCall && !_inPump) return -1; return 1; }
        public int SetLocked(bool locked) { if (VRC.SDK3.UdonNetworkCalling.NetworkCalling.InNetworkCall && !_inPump) { return -1; } return 1; }
        public int Grant(int id) { if (NetworkCalling.InNetworkCall) return -1; return 1; } //!
        public int PlayTrack(int id) { if (NetworkCalling.InNetworkCall || !_inPump) return -1; return 1; } //!
        public int PlayEntry(int id) { if (NetworkCalling.InNetworkCall && _inPump) return -1; return 1; } //!
        public int SetSpeed(float speed) { return 1; } //!
        public int SetTitle(string title) { if (!NetworkCalling.InNetworkCall && !_inPump) return -1; return 1; } //!
        public int SetRepeat(int mode) { if (NetworkCalling.InNetworkCall && !_inPump) return 0; return 1; } //!
        public int Advance(int direction) { int z = 0; if (NetworkCalling.InNetworkCall && !_inPump) return -1; return z; } //!
        public int SetShuffle(bool on) { if (NetworkCalling.InNetworkCall && !_inPump) return -1; else return 1; } //!
        public int _StopMedia() => 1; //!
        public int Custom(int kind) { return _Post(kind); } //!
        public int CustomGuarded(int kind) { if (NetworkCalling.InNetworkCall && !_inPump) return -1; return _Post(kind); }
        private int _Post(int kind) { return AsoKernel.PostRequest(null, kind); }
        public int SubtitleAddedByAt(int i) { return 0; }
        public void SetUserOffset(float seconds) { }
        public void _Play() { Seek(0f); }
    }").Udon("AsoPlayer.cs", @"
    public partial class AsoPlayer {
        public int SetAB(float a, float b) { return 1; }
    }");

            yield return Case("L16", "player validity").Udon("AsoPlayer.Shell.cs", @"
    public partial class AsoPlayer : UdonSharpBehaviour {
        private VRCPlayerApi _cached;
        private int _OwnerId() {
            VRCPlayerApi o = Networking.GetOwner(gameObject);
            return Utilities.IsValid(o) ? o.playerId : -1;
        }
        private int _Unchecked() {
            VRCPlayerApi o = Networking.GetOwner(gameObject); //!
            return o.playerId; //!
        }
        public override void OnPlayerJoined(VRCPlayerApi player) {
            int id = player.playerId; //!
        }
        public override void OnPlayerLeft(VRCPlayerApi player) {
            if (!Utilities.IsValid(player)) return;
            int id = player.playerId;
        }
        private void _Other(VRCPlayerApi p, VRCPlayerApi q) {
            if (!Utilities.IsValid(p)) return;
            string n = q.displayName; //!
        }
        private void _Late(VRCPlayerApi p) {
            bool local = p.isLocal; //!
            if (!Utilities.IsValid(p)) return;
            Vector3 at = p.GetPosition();
        }
        private void _Reassigned(VRCPlayerApi p) {
            if (Utilities.IsValid(p) && p.isLocal) return;
            p = Networking.LocalPlayer;
            bool master = p.isMaster; //!
        }
        private int _Static() { return VRCPlayerApi.GetPlayerCount(); }
        private int _Local() {
            return Networking.LocalPlayer.playerId; //!
        }
        private int _LocalChecked() {
            if (!Utilities.IsValid(Networking.LocalPlayer)) return -1;
            return Networking.LocalPlayer.playerId;
        }
        private int _Each(VRCPlayerApi[] players) {
            int sum = 0;
            for (int i = 0; i < players.Length; i++) {
                VRCPlayerApi p = players[i];
                if (!Utilities.IsValid(p)) continue;
                sum += p.playerId;
                sum += players[i].playerId; //!
            }
            return sum;
        }
        private bool _Field() {
            if (!Utilities.IsValid(_cached)) return false;
            return _cached.isMaster;
        }
        private void _Index(VRCPlayerApi[] ps, int i) {
            if (Utilities.IsValid(ps[i])) Debug.Log(ps[i].displayName);
            if (Utilities.IsValid(ps[i])) {
                i++;
                Debug.Log(ps[i].displayName); //!
            }
        }
        private void _Slot(VRCPlayerApi[] ps, int i) {
            if (!Utilities.IsValid(ps[i])) return;
            ps[i] = Networking.LocalPlayer;
            Debug.Log(ps[i].displayName); //!
        }
        private void _BackEdge(VRCPlayerApi p, int n) {
            if (!Utilities.IsValid(p)) return;
            while (n-- > 0) {
                Debug.Log(p.displayName); //!
                p = Networking.LocalPlayer;
            }
        }
        private void _LoopChecked(VRCPlayerApi p, int n) {
            while (n-- > 0) {
                if (Utilities.IsValid(p)) Debug.Log(p.displayName);
                p = Networking.LocalPlayer;
            }
        }
        private void _LoopUntouched(VRCPlayerApi p, int n) {
            if (!Utilities.IsValid(p)) return;
            for (int i = 0; i < n; i++) Debug.Log(p.displayName);
        }
        private bool _Pass(VRCPlayerApi p) { return Networking.IsOwner(p, gameObject) && p == _cached; }
    }").Udon("AsoUI.cs", @"
    public class AsoUI : UdonSharpBehaviour {
        private string _OwnerName() {
            VRCPlayerApi o = Networking.GetOwner(gameObject); //!
            if (!Utilities.IsValid(o)) return """";
            return o.displayName;
        }
    }");
        }
    }
}
