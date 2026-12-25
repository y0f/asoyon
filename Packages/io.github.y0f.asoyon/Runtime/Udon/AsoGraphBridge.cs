// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using Asoyon.Core;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace Asoyon
{
    // Lets a graph use the player with variables and events, because a graph cannot call a method with arguments.
    // A target may call back during an event; what that causes waits in the queue, because Udon keeps one set of locals per method.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoGraphBridge : AsoListener
    {
        public AsoPlayer player;

        [Header("Behaviours that receive the _AsoOn... events")]
        public UdonBehaviour[] targets;

        [Header("Variables written on them before each event")]
        public bool writeUrl;
        public bool writeTitle;
        public bool writePhase;
        public bool writePaused;
        public bool writeLive;
        public bool writePosition;
        public bool writeDuration;
        public bool writeSpeed;
        public bool writeLocked;
        public bool writeAuthority;
        public bool writeError;
        public bool writeVolume;
        public bool writeMuted;

        [HideInInspector] public VRCUrl asoInUrl = VRCUrl.Empty;
        [HideInInspector] public VRCUrl asoInUrlAlt = VRCUrl.Empty;
        [HideInInspector] public bool asoInLive;
        [HideInInspector] public float asoInSeconds;
        [HideInInspector] public float asoInFloat;
        [HideInInspector] public int asoInInt;
        [HideInInspector] public int asoInInt2;
        [HideInInspector] public bool asoInBool;

        private const int QUEUE_START = 16;

        private bool ready;
        private string[] queueName = new string[QUEUE_START];
        private object[] queueValue = new object[QUEUE_START];
        private bool[] queueIsEvent = new bool[QUEUE_START];
        private int queueHead;
        private int queueCount;
        private bool sending;

        private void Start()
        {
            EnsureInit();
        }

        private void EnsureInit()
        {
            if (ready) return;
            ready = true;
            if (targets == null) targets = new UdonBehaviour[0];
            if (Utilities.IsValid(player)) player._AddListener(this);
        }

        private bool HasPlayer()
        {
            EnsureInit();
            return Utilities.IsValid(player);
        }

        public void _AsoPlayUrl()
        {
            if (HasPlayer()) player.PlayUrlAt(asoInUrl, asoInUrlAlt, asoInLive ? AsoK.EF_LIVE : 0, -1f);
        }

        public void _AsoEnqueue()
        {
            if (HasPlayer()) player.Enqueue(asoInUrl, asoInUrlAlt, "", asoInLive ? AsoK.EF_LIVE : 0);
        }

        public void _AsoSeek()
        {
            if (HasPlayer()) player.Seek(asoInSeconds);
        }

        public void _AsoSetSpeed()
        {
            if (HasPlayer()) player.SetSpeed(asoInFloat);
        }

        public void _AsoSetOffset()
        {
            if (HasPlayer()) player.SetUserOffset(asoInFloat);
        }

        public void _AsoSetRepeat()
        {
            if (HasPlayer()) player.SetRepeat(asoInInt);
        }

        public void _AsoPlayTrack()
        {
            if (HasPlayer()) player.PlayTrack(asoInInt, asoInInt2);
        }

        public void _AsoSetLocked()
        {
            if (HasPlayer()) player.SetLocked(asoInBool);
        }

        public void _AsoSetShuffle()
        {
            if (HasPlayer()) player.SetShuffle(asoInBool);
        }

        public void _AsoSetVolume()
        {
            if (HasPlayer() && Utilities.IsValid(player.Audio)) player.Audio._SetVolume(asoInFloat);
        }

        public void _AsoSetMuted()
        {
            if (HasPlayer() && Utilities.IsValid(player.Audio)) player.Audio._SetMuted(asoInBool);
        }

        public override void OnAsoMediaChanged(AsoPlayer p)
        {
            Tell("_AsoOnMediaChanged");
        }

        public override void OnAsoReady(AsoPlayer p)
        {
            Tell("_AsoOnReady");
        }

        public override void OnAsoPlay(AsoPlayer p)
        {
            Tell("_AsoOnPlay");
        }

        public override void OnAsoPause(AsoPlayer p)
        {
            Tell("_AsoOnPause");
        }

        public override void OnAsoSeek(AsoPlayer p, float seconds)
        {
            Tell("_AsoOnSeek");
        }

        public override void OnAsoEnd(AsoPlayer p)
        {
            Tell("_AsoOnEnd");
        }

        public override void OnAsoStop(AsoPlayer p)
        {
            Tell("_AsoOnStop");
        }

        public override void OnAsoError(AsoPlayer p, int failClass)
        {
            Tell("_AsoOnError");
        }

        public override void OnAsoLockChanged(AsoPlayer p, bool locked)
        {
            Tell("_AsoOnLockChanged");
        }

        public override void OnAsoAuthorityChanged(AsoPlayer p, VRCPlayerApi authority)
        {
            Tell("_AsoOnAuthorityChanged");
        }

        public override void OnAsoQueueChanged(AsoPlayer p)
        {
            Tell("_AsoOnQueueChanged");
        }

        public override void OnAsoTitleChanged(AsoPlayer p, string title)
        {
            Tell("_AsoOnTitleChanged");
        }

        private void Tell(string eventName)
        {
            if (!HasPlayer()) return;
            if (writeUrl) Put("asoOutUrl", player.UrlMain);
            if (writeTitle) Put("asoOutTitle", player.Title);
            if (writePhase) Put("asoOutPhase", player.Phase);
            if (writePaused) Put("asoOutPaused", player.IsPaused);
            if (writeLive) Put("asoOutLive", player.IsLive);
            if (writePosition) Put("asoOutPosition", player.SharedPosition);
            if (writeDuration) Put("asoOutDuration", player.Duration);
            if (writeSpeed) Put("asoOutSpeed", player.Speed);
            if (writeLocked) Put("asoOutLocked", player.IsLocked);
            if (writeAuthority) Put("asoOutAuthority", player.Authority);
            if (writeError) Put("asoOutError", player.LocalFailClass);
            AsoAudio audioOut = player.Audio;
            if (Utilities.IsValid(audioOut))
            {
                if (writeVolume) Put("asoOutVolume", audioOut.Volume);
                if (writeMuted) Put("asoOutMuted", audioOut.Muted);
            }
            Send(eventName);
        }

        // Queues a variable to write on every target before the next event.
        private void Put(string variable, object value)
        {
            Enqueue(variable, value, false);
        }

        private void Send(string eventName)
        {
            Enqueue(eventName, null, true);
            if (sending) return;
            sending = true;
            while (queueCount > 0)
            {
                string name = queueName[queueHead];
                object value = queueValue[queueHead];
                bool isEvent = queueIsEvent[queueHead];
                queueValue[queueHead] = null;
                queueHead = (queueHead + 1) % queueName.Length;
                queueCount--;
                for (int i = 0; i < targets.Length; i++)
                {
                    if (!Utilities.IsValid(targets[i])) continue;
                    if (isEvent) targets[i].SendCustomEvent(name);
                    else targets[i].SetProgramVariable(name, value);
                }
            }
            sending = false;
        }

        private void Enqueue(string name, object value, bool isEvent)
        {
            if (queueCount == queueName.Length) Grow();
            int at = (queueHead + queueCount) % queueName.Length;
            queueName[at] = name;
            queueValue[at] = value;
            queueIsEvent[at] = isEvent;
            queueCount++;
        }

        private void Grow()
        {
            int size = queueName.Length;
            string[] names = new string[size * 2];
            object[] values = new object[size * 2];
            bool[] events = new bool[size * 2];
            for (int i = 0; i < queueCount; i++)
            {
                int at = (queueHead + i) % size;
                names[i] = queueName[at];
                values[i] = queueValue[at];
                events[i] = queueIsEvent[at];
            }
            queueName = names;
            queueValue = values;
            queueIsEvent = events;
            queueHead = 0;
        }
    }
}
