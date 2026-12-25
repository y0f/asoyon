// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using Asoyon.Core;
using UdonSharp;
using VRC.SDKBase;
using VRC.Udon.Common;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class AsoQueueStore : UdonSharpBehaviour
    {
        public AsoPlayer player;
        [UdonSynced] public int qRev;
        [UdonSynced] public int qAuthId;
        [UdonSynced] public int revSeen;
        [UdonSynced] public int qPlayingId;
        [UdonSynced] public int[] qId;
        [UdonSynced] public VRCUrl[] qMain;
        [UdonSynced] public VRCUrl[] qAlt;
        [UdonSynced] public string[] qTitle;
        [UdonSynced] public int[] qAddedBy;
        [UdonSynced] public byte[] qFlags;
        [UdonSynced] public VRCUrl[] qSub;
        [UdonSynced] public string[] qSubLang;

        // The player's state bag, which holds the applied state; the synced fields can be ahead of or behind it.
        private object[] _state;
        private int[] _markedIds;
        private int _markedId;
        private int _markedAt = -1;

        public void _Bind(object[] bag)
        {
            _state = bag;
            _Fill();
        }

        public int Count
        {
            get
            {
                if (_state == null) return 0;
                int[] ids = (int[])_state[AsoK.BAG_Q_ID];
                return ids.Length - (_IsPlaying() && _MarkedAt(ids) >= 0 ? 1 : 0);
            }
        }

        public int Revision
        {
            get { return _state == null ? 0 : ((int[])_state[AsoK.BAG_I])[AsoK.I_QREV]; }
        }

        public int PlayingId
        {
            get { return _state != null && _IsPlaying() ? ((int[])_state[AsoK.BAG_I])[AsoK.I_QPLAYING_ID] : 0; }
        }

        public int IdAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? 0 : ((int[])_state[AsoK.BAG_Q_ID])[at];
        }

        public VRCUrl MainAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? VRCUrl.Empty : ((VRCUrl[])_state[AsoK.BAG_Q_MAIN])[at];
        }

        public VRCUrl AltAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? VRCUrl.Empty : ((VRCUrl[])_state[AsoK.BAG_Q_ALT])[at];
        }

        public string TitleAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? "" : ((string[])_state[AsoK.BAG_Q_TITLE])[at];
        }

        public int AddedByAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? -1 : ((int[])_state[AsoK.BAG_Q_BY])[at];
        }

        public int FlagsAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? 0 : ((byte[])_state[AsoK.BAG_Q_FLAGS])[at];
        }

        public VRCUrl SubtitleAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? VRCUrl.Empty : ((VRCUrl[])_state[AsoK.BAG_Q_SUB])[at];
        }

        public string SubtitleLangAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? "" : ((string[])_state[AsoK.BAG_Q_SUBLANG])[at];
        }

        public int IndexOf(int entryId)
        {
            if (_state == null || entryId == 0) return -1;
            int[] ids = (int[])_state[AsoK.BAG_Q_ID];
            int at = Array.IndexOf(ids, entryId);
            if (at < 0) return -1;
            int marked = _MarkedAt(ids);
            if (marked < 0) return at;
            if (at == marked) return _IsPlaying() ? -1 : 0;
            if (_IsPlaying()) return at < marked ? at : at - 1;
            return at < marked ? at + 1 : at;
        }

        // Whether the marked queue entry is the current media. After a takeover it may still have to start; then this is false.
        private bool _IsPlaying()
        {
            int[] numbers = (int[])_state[AsoK.BAG_I];
            return numbers[AsoK.I_QPLAYING_ID] != 0 && numbers[AsoK.I_QPLAYING_ID] == numbers[AsoK.I_ENTRY_ID];
        }

        private int _MarkedAt(int[] ids)
        {
            int marked = ((int[])_state[AsoK.BAG_I])[AsoK.I_QPLAYING_ID];
            if (marked == 0) return -1;
            if (ids == _markedIds && marked == _markedId) return _markedAt;
            _markedIds = ids;
            _markedId = marked;
            _markedAt = Array.IndexOf(ids, marked);
            return _markedAt;
        }

        // Array index of entry i of the read API: the playing entry is left out, a marked one that is not playing comes first.
        private int _Slot(int i)
        {
            if (_state == null || i < 0) return -1;
            int[] ids = (int[])_state[AsoK.BAG_Q_ID];
            int marked = _MarkedAt(ids);
            int at = i;
            if (marked >= 0 && _IsPlaying()) at = i < marked ? i : i + 1;
            else if (marked >= 0) at = i == 0 ? marked : i <= marked ? i - 1 : i;
            return at < ids.Length ? at : -1;
        }

        public void _Write()
        {
            if (_state == null) return;
            int[] numbers = (int[])_state[AsoK.BAG_I];
            qRev = numbers[AsoK.I_QREV];
            qAuthId = numbers[AsoK.I_QAUTH_ID];
            revSeen = numbers[AsoK.I_REV_SEEN];
            qPlayingId = numbers[AsoK.I_QPLAYING_ID];
            // VRChat reads the synced fields later, so they need copies that do not change with the state.
            qId = (int[])((int[])_state[AsoK.BAG_Q_ID]).Clone();
            qMain = (VRCUrl[])((VRCUrl[])_state[AsoK.BAG_Q_MAIN]).Clone();
            qAlt = (VRCUrl[])((VRCUrl[])_state[AsoK.BAG_Q_ALT]).Clone();
            qTitle = (string[])((string[])_state[AsoK.BAG_Q_TITLE]).Clone();
            qAddedBy = (int[])((int[])_state[AsoK.BAG_Q_BY]).Clone();
            qFlags = (byte[])((byte[])_state[AsoK.BAG_Q_FLAGS]).Clone();
            qSub = (VRCUrl[])((VRCUrl[])_state[AsoK.BAG_Q_SUB]).Clone();
            qSubLang = (string[])((string[])_state[AsoK.BAG_Q_SUBLANG]).Clone();
            RequestSerialization();
        }

        private void _Fill()
        {
            if (qId == null) qId = new int[0];
            if (qMain == null) qMain = new VRCUrl[0];
            if (qAlt == null) qAlt = new VRCUrl[0];
            if (qTitle == null) qTitle = new string[0];
            if (qAddedBy == null) qAddedBy = new int[0];
            if (qFlags == null) qFlags = new byte[0];
            if (qSub == null) qSub = new VRCUrl[0];
            if (qSubLang == null) qSubLang = new string[0];
        }

        public override void OnPreSerialization()
        {
            _Fill();
        }

        public override void OnDeserialization(DeserializationResult result)
        {
            if (!Utilities.IsValid(player)) return;
            // Data can arrive before the player's first event, and only the player builds the state.
            player._EnsureReady();
            if (_state == null) return;
            _Fill();
            int[] numbers = (int[])_state[AsoK.BAG_RX_I];
            numbers[AsoK.I_QREV] = qRev;
            numbers[AsoK.I_QAUTH_ID] = qAuthId;
            numbers[AsoK.I_REV_SEEN] = revSeen;
            numbers[AsoK.I_QPLAYING_ID] = qPlayingId;
            // The bag keeps these arrays, so they must be copies of the synced fields.
            object[] arrays = (object[])_state[AsoK.BAG_RX_ARR];
            arrays[AsoK.BAG_Q_ID - AsoK.BAG_SUB_URL] = qId.Clone();
            arrays[AsoK.BAG_Q_MAIN - AsoK.BAG_SUB_URL] = qMain.Clone();
            arrays[AsoK.BAG_Q_ALT - AsoK.BAG_SUB_URL] = qAlt.Clone();
            arrays[AsoK.BAG_Q_TITLE - AsoK.BAG_SUB_URL] = qTitle.Clone();
            arrays[AsoK.BAG_Q_BY - AsoK.BAG_SUB_URL] = qAddedBy.Clone();
            arrays[AsoK.BAG_Q_FLAGS - AsoK.BAG_SUB_URL] = qFlags.Clone();
            arrays[AsoK.BAG_Q_SUB - AsoK.BAG_SUB_URL] = qSub.Clone();
            arrays[AsoK.BAG_Q_SUBLANG - AsoK.BAG_SUB_URL] = qSubLang.Clone();
            player._OnStoreDeserialized(AsoK.SYNC_QUEUE);
        }

        public override void OnPostSerialization(SerializationResult result)
        {
            if (Utilities.IsValid(player)) player._OnStorePostSerialize(AsoK.SYNC_QUEUE, result.success, result.byteCount);
        }
    }
}
