// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using Asoyon.Core;
using TMPro;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.TestWorld
{
    // One item of the manual checklist: marks the run in the log and does what is too fast to do by hand.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoTestStation : UdonSharpBehaviour
    {
        public const int KEYS = 4;

        public const int DO_PLAY_URL = 1;
        public const int DO_PLAY_LIST = 2;
        public const int DO_QUEUE = 3;
        public const int DO_SKIP_TOGETHER = 4;
        public const int DO_LOCK = 5;
        public const int DO_EVERY_CONTROL = 6;
        public const int DO_BOTH_PLAYERS = 7;
        public const int DO_SEEK_STORM = 8;
        public const int DO_LOOP = 9;
        public const int DO_NEAR_END = 10;
        public const int DO_CHANGE_BURST = 11;
        public const int DO_SUBTITLE = 12;
        public const int DO_ROLL_CALL = 13;
        public const int DO_BACKEND = 14;
        public const int DO_REMOTE = 15;
        public const int DO_RESET = 16;
        public const int DO_PAUSE = 17;

        // Clients that press in the same period of the server clock act together at its end.
        private const int TOGETHER_MS = 10000;
        private const float STORM_STEP = 0.5f;
        private const float QUEUE_STEP = 0.2f;
        private const float CONTROL_STEP = 1f;
        private const float BURST_STEP = 0.3f;
        private const int CONTROLS = 8;
        private const int BURST = 6;

        public int number;
        public AsoPlayer player;
        public AsoPlayer second;
        public AsoDiagnostics diagnostics;
        public AsoUI remote;
        public TextMeshProUGUI status;

        // One entry for each button.
        public int[] actions;
        public int[] values;
        public VRCUrl[] urls;

        private int _action;
        private int _value;
        private VRCUrl _url;
        private int _step;
        private float _from;
        private float _due;

        public void _Begin()
        {
            _Mark("TEST.BEGIN");
            status.text = "Running";
        }

        public void _End()
        {
            _Mark("TEST.END");
            status.text = "Done";
        }

        // Same format as the player's log lines, so the log harness reads it.
        private void _Mark(string code)
        {
            Debug.Log("[asoyon] I " + code + " t=" + Networking.GetServerTimeInMilliseconds().ToString() + " p=" + player.transform.parent.name.Replace(" ", "_") + " n=" + number.ToString());
        }

        public void _Key0() { _Press(0); }
        public void _Key1() { _Press(1); }
        public void _Key2() { _Press(2); }
        public void _Key3() { _Press(3); }

        private void _Press(int key)
        {
            _action = actions[key];
            _value = values[key];
            _url = urls[key];
            _step = 0;
            _due = Time.time;
            switch (_action)
            {
                case DO_PLAY_URL: player.PlayUrl(_url, VRCUrl.Empty); break;
                case DO_PLAY_LIST: player.PlayTrack(_value, 0); break;
                case DO_LOCK: player.SetLocked(_value > 0); break;
                case DO_PAUSE: player._PlayPause(); break;
                case DO_LOOP: player.SetAB(10f, 10f + _value); break;
                case DO_NEAR_END: player.Seek(Mathf.Max(player.Duration - _value, 0f)); break;
                case DO_SUBTITLE: player.AddSubtitleUrl(_url, "en"); break;
                case DO_ROLL_CALL: diagnostics._StartRollCall(); break;
                case DO_BACKEND: player.SetBackendHint(_value); break;
                case DO_REMOTE: remote._SetHand(AsoUI.HAND_RIGHT); break;
                case DO_BOTH_PLAYERS:
                    player.PlayTrack(_value, 1);
                    second.PlayTrack(0, 0);
                    break;
                case DO_RESET:
                    _Clear(player);
                    _Clear(second);
                    break;
                case DO_SKIP_TOGETHER:
                    int past = Networking.GetServerTimeInMilliseconds() % TOGETHER_MS;
                    if (past < 0) past += TOGETHER_MS;
                    status.text = "Skips in " + ((TOGETHER_MS - past) / 1000 + 1).ToString() + " s";
                    _Later((TOGETHER_MS - past) / 1000f);
                    break;
                default:
                    _from = player.Position;
                    _NextStep();
                    break;
            }
        }

        private void _Clear(AsoPlayer target)
        {
            target.SetLocked(false);
            target._ClearAB();
            target._QueueClear();
            target._StopMedia();
        }

        private void _Later(float seconds)
        {
            _due = Time.time + seconds;
            SendCustomEventDelayedSeconds(nameof(_NextStep), seconds);
        }

        public void _NextStep()
        {
            // A delayed event cannot be cancelled: one from a replaced press arrives before _due or finds no action.
            if (Time.time < _due - 0.05f) return;
            switch (_action)
            {
                case DO_SKIP_TOGETHER:
                    _action = 0;
                    player.Advance(1);
                    status.text = "Skipped";
                    break;
                case DO_QUEUE:
                    player.Enqueue(_url, VRCUrl.Empty, "Queued " + (_step + 1).ToString(), 0);
                    _Repeat(_value, QUEUE_STEP);
                    break;
                case DO_SEEK_STORM:
                    player.Seek(_from + (_step % 2 == 0 ? 30f : 5f) + _step);
                    _Repeat(_value, STORM_STEP);
                    break;
                case DO_EVERY_CONTROL:
                    _Control(_step);
                    _Repeat(CONTROLS, CONTROL_STEP);
                    break;
                case DO_CHANGE_BURST:
                    // Ends at normal speed, so a second press changes something again.
                    if (_value == 0) player.SetSpeed(_step == BURST - 1 ? 1f : 1f + 0.1f * (_step + 1));
                    else player.SetLocalVariant(_step % 2 == 0 ? 480 : 720, _step % 3 == 0);
                    _Repeat(BURST, BURST_STEP);
                    break;
            }
        }

        private void _Repeat(int count, float seconds)
        {
            _step++;
            status.text = _step.ToString() + " of " + count.ToString();
            if (_step < count) _Later(seconds);
            else _action = 0;
        }

        private void _Control(int index)
        {
            switch (index)
            {
                case 0: player._PlayPause(); break;
                case 1: player.Seek(_from + 30f); break;
                case 2: player.Advance(1); break;
                case 3: player.Enqueue(_url, VRCUrl.Empty, "Refused", 0); break;
                case 4: player.PlayUrl(_url, VRCUrl.Empty); break;
                case 5: player.SetAB(5f, 10f); break;
                case 6: player.SetSpeed(1.5f); break;
                default: player.SetRepeat(AsoK.REPEAT_ONE); break;
            }
        }
    }
}
