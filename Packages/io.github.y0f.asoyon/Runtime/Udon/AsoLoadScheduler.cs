// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;
using VRC.Udon.Common.Interfaces;
using Asoyon.Core;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoLoadScheduler : UdonSharpBehaviour
    {
        public const string GRANT_VARIABLE = "asoGrantBackendKey";
        public const string GRANT_EVENT = "_AsoLoadSlotGranted";

        public int PendingCount;

        public UdonBehaviour asoArgClient;
        public int asoArgBackendKey;
        public int asoArgPriority;

        // A delayed event cannot be cancelled. A new one is sent only when the pump is due this many seconds before the
        // armed one, and an armed time this many seconds in the past counts as a lost event.
        private const double ARM_SLACK = 0.1;
        private const double ARM_OVERDUE = 1.0;

        private object[] _sched;
        private double[] _sd;
        private int[] _si;
        private Component[] _clients;
        private int _clientCount;
        private int _droppedSeen;
        private double _armedAt;
        private bool _pumping;
        private AsoShortcuts[] _keys;
        private AsoShortcuts _keyTaker;
        private int _keyFrame;

        public void _Request(UdonSharpBehaviour client, int backendKey, int priority, float sortKey, int urlHash, bool isRetry, float notBeforeSeconds)
        {
            Submit(client, backendKey, priority, sortKey, urlHash, isRetry, notBeforeSeconds, false);
        }

        public void _Ensure(UdonSharpBehaviour client, int backendKey, int priority, float sortKey, int urlHash, bool isRetry)
        {
            Submit(client, backendKey, priority, sortKey, urlHash, isRetry, 0f, true);
        }

        public void _Cancel(UdonSharpBehaviour client, int backendKey)
        {
            Drop(client, backendKey);
        }

        public void _ReportResult(UdonSharpBehaviour client, int backendKey, int result)
        {
            EnsureInit();
            // An unknown client has nothing in flight, but its rate-limit error still re-phases the budget.
            AsoSchedCore.ReportResult(_sched, Now(), ClientId(client, false), backendKey, result);
            Sync();
        }

        public void _ReportExternalLoad()
        {
            EnsureInit();
            AsoSchedCore.ReportExternalLoad(_sched, Now());
            Sync();
        }

        public float _GetSafeLoadUrlDelay()
        {
            EnsureInit();
            double delay = AsoSchedCore.GetSafeLoadUrlDelay(_sched, Now());
            Sync();
            return AsoNum.ToFloatSat(delay);
        }

        public float _PeekDelay()
        {
            EnsureInit();
            return AsoNum.ToFloatSat(AsoSchedCore.PeekDelay(_sched, Now()));
        }

        public int _CountPending(int priority)
        {
            EnsureInit();
            int[] used = (int[])_sched[AsoSchedCore.S_USED];
            int[] prios = (int[])_sched[AsoSchedCore.S_PRIO];
            int count = 0;
            for (int i = 0; i < AsoSchedCore.TABLE; i++)
            {
                if (used[i] != 0 && prios[i] == priority) count++;
            }
            return count;
        }

        public int _CountInFlight()
        {
            EnsureInit();
            int[] used = (int[])_sched[AsoSchedCore.S_FLY_USED];
            double[] since = (double[])_sched[AsoSchedCore.S_FLY_SINCE];
            double oldest = Now() - _sd[AsoSchedCore.SD_LOAD_TIMEOUT];
            int count = 0;
            for (int i = 0; i < AsoSchedCore.TABLE; i++)
            {
                if (used[i] != 0 && since[i] > oldest) count++;
            }
            return count;
        }

        public void _RequestFromVariables()
        {
            Submit(asoArgClient, asoArgBackendKey, asoArgPriority, 0f, 0, false, 0f, false);
        }

        public void _CancelFromVariables()
        {
            Drop(asoArgClient, asoArgBackendKey);
        }

        // Every player in the scene shares this behaviour, so it also decides which of them a key is for.
        public void _JoinKeys(AsoShortcuts shortcuts)
        {
            int count = _keys == null ? 0 : _keys.Length;
            AsoShortcuts[] longer = new AsoShortcuts[count + 1];
            for (int i = 0; i < count; i++) longer[i] = _keys[i];
            longer[count] = shortcuts;
            _keys = longer;
        }

        // The first player to take a key keeps it for the frame: the key may close its fullscreen and so change who is next.
        public bool _TakeKey(AsoShortcuts asking, Vector3 viewer)
        {
            if (Utilities.IsValid(_keyTaker) && _keyFrame == Time.frameCount) return _keyTaker == asking;
            if (!_ComesFirst(asking, viewer)) return false;
            _keyTaker = asking;
            _keyFrame = Time.frameCount;
            return true;
        }

        // Of equal ranks the first to join wins.
        private bool _ComesFirst(AsoShortcuts asking, Vector3 viewer)
        {
            float own = asking._Rank(viewer);
            bool joined = false;
            for (int i = 0; _keys != null && i < _keys.Length; i++)
            {
                AsoShortcuts other = _keys[i];
                if (other == asking) joined = true;
                if (!Utilities.IsValid(other) || other.player == asking.player) continue;
                float rank = other._Rank(viewer);
                if (rank < own || rank == own && !joined) return false;
            }
            return true;
        }

        public void _T_Pump()
        {
            if (_pumping || _sched == null) return;
            // Any event clears the armed time; Sync below sends a new one if a pump is still due. The Udon timer counts
            // from the start of the frame, so after a hitch the armed event can arrive early.
            _armedAt = AsoSchedCore.NONE;
            _pumping = true;
            // A declined grant gives its slot back at once, so one pump can grant several times; the bound
            // stops a client that asks again inside every grant it declines.
            for (int i = 0; i < AsoSchedCore.TABLE; i++)
            {
                int row = AsoSchedCore.Pump(_sched, Now());
                if (row < 0) break;
                Grant(row);
            }
            _pumping = false;
            Sync();
        }

        private void OnEnable()
        {
            if (_sched == null) return;
            _armedAt = AsoSchedCore.NONE;
            Sync();
        }

        private void EnsureInit()
        {
            if (_sched != null) return;
            _sched = new object[AsoSchedCore.S_COUNT];
            AsoSchedCore.Init(_sched);
            _sd = (double[])_sched[AsoSchedCore.S_D];
            _si = (int[])_sched[AsoSchedCore.S_I];
            _clients = new Component[8];
            _armedAt = AsoSchedCore.NONE;
        }

        private double Now()
        {
            return Time.realtimeSinceStartupAsDouble;
        }

        private void Submit(Component client, int backendKey, int priority, float sortKey, int urlHash, bool isRetry, float notBeforeSeconds, bool ensureOnly)
        {
            EnsureInit();
            int id = ClientId(client, true);
            if (id < 0) return;
            if (priority < AsoK.PRIO_USER) priority = AsoK.PRIO_USER;
            if (priority > AsoK.PRIO_BACKGROUND) priority = AsoK.PRIO_BACKGROUND;
            AsoSchedCore.Request(_sched, Now(), id, backendKey, priority, sortKey, urlHash, isRetry, notBeforeSeconds, ensureOnly);
            LogDrop();
            Sync();
        }

        private void Drop(Component client, int backendKey)
        {
            EnsureInit();
            int id = ClientId(client, false);
            if (id < 0) return;
            AsoSchedCore.Cancel(_sched, id, backendKey);
            Sync();
        }

        private int ClientId(Component client, bool add)
        {
            if (!Utilities.IsValid(client)) return -1;
            for (int i = 0; i < _clientCount; i++)
            {
                if (_clients[i] == client) return i;
            }
            if (!add) return -1;
            if (_clientCount == _clients.Length)
            {
                Component[] grown = new Component[_clientCount * 2];
                _clients.CopyTo(grown, 0);
                _clients = grown;
            }
            _clients[_clientCount] = client;
            _clientCount++;
            return _clientCount - 1;
        }

        private void Grant(int row)
        {
            int id = ((int[])_sched[AsoSchedCore.S_CLIENT])[row];
            int key = ((int[])_sched[AsoSchedCore.S_KEY])[row];
            Component client = _clients[id];
            if (!Utilities.IsValid(client))
            {
                AsoSchedCore.ReportResult(_sched, Now(), id, key, AsoK.SLOT_DECLINED);
                return;
            }
            IUdonEventReceiver receiver = (IUdonEventReceiver)client;
            receiver.SetProgramVariable(GRANT_VARIABLE, (object)key);
            receiver.SendCustomEvent(GRANT_EVENT);
        }

        private void Sync()
        {
            PendingCount = _si[AsoSchedCore.SI_PENDING];
            if (_pumping) return;
            double next = _sd[AsoSchedCore.SD_NEXT_PUMP_AT];
            if (next == AsoSchedCore.NONE) return;
            double now = Now();
            bool armed = _armedAt != AsoSchedCore.NONE && now < _armedAt + ARM_OVERDUE;
            if (armed && next >= _armedAt - ARM_SLACK) return;
            _armedAt = next > now ? next : now;
            SendCustomEventDelayedSeconds(nameof(_T_Pump), AsoNum.ToFloatSat(_armedAt - now));
        }

        private void LogDrop()
        {
            int dropped = _si[AsoSchedCore.SI_DROPPED];
            if (dropped == _droppedSeen) return;
            _droppedSeen = dropped;
            Component client = _clients[_si[AsoSchedCore.SI_DROP_CLIENT]];
            string values = "key=" + AsoText.Int(_si[AsoSchedCore.SI_DROP_KEY]) + " dropped=" + AsoText.Int(dropped);
            string name = "?";
            if (Utilities.IsValid(client))
            {
                name = client.name.Replace(' ', '_');
                AsoPlayer player = client.GetComponent<AsoPlayer>();
                if (Utilities.IsValid(player) && Utilities.IsValid(player.diagnostics))
                {
                    player.diagnostics._Log(AsoK.LOG_WARN, AsoK.LC_LOAD_DROP, values);
                    return;
                }
            }
            // Scripts other than the shell have no diagnostics and no server clock, hence t=0.
            Debug.LogWarning("[asoyon] W LOAD.DROP t=0 p=" + name + " " + values);
        }
    }
}
