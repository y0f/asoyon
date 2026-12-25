using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Asoyon.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.ClientSim;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDKBase;
using VRC.Udon;
using VRC.Udon.Common;
using VRC.Udon.Common.Interfaces;

namespace Asoyon.Tests
{
    // Two players in one scene as two clients of one instance. ClientSim runs the SDK for one player and transports nothing, so this
    // delivers events and synced variables between the two rigs and keeps the owner per client. Delivery takes a frame.
    public sealed class AsoLoopback : IDisposable
    {
        public static AsoLoopback Open;

        public readonly AsoShellRig A;
        public readonly AsoShellRig B;
        // The number of synced states still to drop.
        public int LoseStates;
        // Delivers the queue before the core, since VRChat gives no order between two objects.
        public bool CoreLast;
        public int LongestText;
        public readonly List<string> Events = new List<string>();

        private readonly VRCPlayerApi[] players = new VRCPlayerApi[2];
        private readonly VRCPlayerApi[] owners = new VRCPlayerApi[2];
        private readonly AsoShellRig[] rigs = new AsoShellRig[2];
        private readonly Queue<Action> line = new Queue<Action>();
        private readonly List<UdonBehaviour> dirty = new List<UdonBehaviour>();
        private readonly Func<VRCPlayerApi> localPlayer = Networking._LocalPlayer;
        private readonly Func<GameObject, VRCPlayerApi> getOwner = Networking._GetOwner;
        private readonly Action<VRCPlayerApi, GameObject> setOwner = Networking._SetOwner;
        private readonly Func<VRCPlayerApi, GameObject, bool> isOwner = Networking._IsOwner;
        private readonly PropertyInfo proxy = typeof(NetworkCalling).GetProperty("SendCustomNetworkEventProxy", BindingFlags.Static | BindingFlags.NonPublic);
        private readonly Delegate send;
        private VRCPlayerApi current;

        public AsoLoopback(AsoShellRig a, AsoShellRig b)
        {
            A = a;
            B = b;
            rigs[0] = a;
            rigs[1] = b;
            players[0] = Networking.LocalPlayer;
            current = players[0];
            owners[0] = players[0];
            owners[1] = players[0];
            send = (Delegate)proxy.GetValue(null);
            proxy.SetValue(null, Delegate.CreateDelegate(proxy.PropertyType, this, GetType().GetMethod(nameof(Send), BindingFlags.Instance | BindingFlags.NonPublic)));
            Networking._LocalPlayer = () => current;
            Networking._GetOwner = o => ClientOf(o) < 0 ? getOwner(o) : owners[ClientOf(o)];
            Networking._IsOwner = (p, o) => ClientOf(o) < 0 ? isOwner(p, o) : owners[ClientOf(o)] == p;
            Networking._SetOwner = SetOwner;
            UdonBehaviour.RequestSerializationHook += MarkDirty;
            EditorApplication.update += Deliver;
            Open = this;
        }

        public VRCPlayerApi PlayerA { get { return players[0]; } }
        public VRCPlayerApi PlayerB { get { return players[1]; } }

        // The shell of the second client reads the local player in its first event, so current is B until its bag exists.
        public IEnumerator Join()
        {
            ClientSimMain.SpawnRemotePlayer("B");
            yield return null;
            VRCPlayerApi[] all = VRCPlayerApi.GetPlayers(new VRCPlayerApi[VRCPlayerApi.GetPlayerCount()]);
            players[1] = Array.Find(all, p => p != players[0]);
            Assert.IsNotNull(players[1]);
            current = players[1];
            B.Root.SetActive(true);
            while (B.Bag == null) yield return null;
            current = players[0];
            Assert.AreEqual(players[1].playerId, B.I(AsoK.I_LOCAL_ID));
            foreach (UdonBehaviour each in A.Synced().Keys) MarkDirty(each);
        }

        public void Dispose()
        {
            Open = null;
            EditorApplication.update -= Deliver;
            UdonBehaviour.RequestSerializationHook -= MarkDirty;
            proxy.SetValue(null, send);
            Networking._LocalPlayer = localPlayer;
            Networking._GetOwner = getOwner;
            Networking._IsOwner = isOwner;
            Networking._SetOwner = setOwner;
        }

        // The caller owns the object at once; the other client learns it with the next delivery.
        public void SetOwner(VRCPlayerApi player, GameObject target)
        {
            int from = ClientOf(target);
            if (from < 0)
            {
                setOwner(player, target);
                return;
            }
            if (owners[from] == player) return;
            owners[from] = player;
            line.Enqueue(() =>
            {
                for (int i = 0; i < 2; i++)
                {
                    owners[i] = player;
                    if (rigs[i].Root.activeInHierarchy) rigs[i].Player.RunEvent("_onOwnershipTransferred", ("player", player));
                }
            });
        }

        private int ClientOf(GameObject target)
        {
            if (target == A.Player.gameObject) return 0;
            return target == B.Player.gameObject ? 1 : -1;
        }

        private void MarkDirty(UdonBehaviour source)
        {
            if (ClientOf(source.gameObject) >= 0 && !dirty.Contains(source)) dirty.Add(source);
        }

        private void Send(IUdonEventReceiver receiver, NetworkEventTarget target, string name, Memory<object> parameters)
        {
            int from = ClientOf(((UdonBehaviour)receiver).gameObject);
            Assert.GreaterOrEqual(from, 0, name + " is sent through the player");
            object[] values = parameters.ToArray();
            VRCPlayerApi owner = owners[from];
            Events.Add((from == 0 ? "A " : "B ") + name);
            foreach (object value in values) if (value is string text) LongestText = Math.Max(LongestText, text.Length);
            line.Enqueue(() =>
            {
                for (int i = 0; i < 2; i++)
                {
                    if (!rigs[i].Root.activeInHierarchy) continue;
                    if (target == NetworkEventTarget.Owner && players[i] != owner) continue;
                    if (target == NetworkEventTarget.Others && i == from) continue;
                    if (target == NetworkEventTarget.Self && i != from) continue;
                    // The SDK takes the local player for the sender.
                    current = players[from];
                    send.DynamicInvoke(rigs[i].Player, NetworkEventTarget.All, name, new Memory<object>(values));
                    current = players[0];
                }
            });
        }

        private void Deliver()
        {
            for (int left = line.Count; left > 0; left--) line.Dequeue()();
            if (players[1] == null || !B.Root.activeInHierarchy || B.Bag == null) return;
            UdonBehaviour[] sources = dirty.ToArray();
            dirty.Clear();
            if (CoreLast) Array.Sort(sources, (x, y) => IsCore(x).CompareTo(IsCore(y)));
            foreach (UdonBehaviour source in sources)
            {
                int from = ClientOf(source.gameObject);
                // VRChat only sends the state of the owner.
                if (owners[from] != players[from]) continue;
                source.RunEvent("_onPreSerialization");
                foreach (KeyValuePair<UdonBehaviour, Type> twin in rigs[1 - from].Synced())
                {
                    if (twin.Value != TypeOf(rigs[from], source)) continue;
                    if (LoseStates > 0)
                    {
                        LoseStates--;
                        break;
                    }
                    UdonBehaviour bridge = rigs[from].Of("Bridge", typeof(AsoLoopbackBridge));
                    bridge.SetProgramVariable("source", source);
                    bridge.SetProgramVariable("target", twin.Key);
                    bridge.SetProgramVariable("variables", AsoShellRig.SyncedFields(twin.Value));
                    bridge.SendCustomEvent("_Carry");
                    twin.Key.RunEvent("_onDeserialization", ("result", default(DeserializationResult)));
                }
                source.RunEvent("_onPostSerialization", ("result", new SerializationResult(true, 100)));
            }
        }

        private bool IsCore(UdonBehaviour source)
        {
            return source == A.Player || source == B.Player;
        }

        private static Type TypeOf(AsoShellRig rig, UdonBehaviour source)
        {
            return rig.Synced()[source];
        }
    }
}
