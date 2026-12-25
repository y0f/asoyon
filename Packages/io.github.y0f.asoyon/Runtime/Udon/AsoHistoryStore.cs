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
    public class AsoHistoryStore : UdonSharpBehaviour
    {
        public AsoPlayer player;
        [UdonSynced] public int hRev;
        [UdonSynced] public int hAuthId;
        [UdonSynced] public int hLastMediaId;
        [UdonSynced] public int[] hId;
        [UdonSynced] public VRCUrl[] hMain;
        [UdonSynced] public VRCUrl[] hAlt;
        [UdonSynced] public string[] hTitle;
        [UdonSynced] public int[] hAddedBy;
        [UdonSynced] public byte[] hFlags;
        [UdonSynced] public VRCUrl[] hSub;
        [UdonSynced] public string[] hSubLang;

        // The player's state bag, which holds the applied state; the synced fields can be ahead of or behind it.
        private object[] _state;

        public void _Bind(object[] bag)
        {
            _state = bag;
            _Fill();
        }

        public int Count
        {
            get { return _state == null ? 0 : ((int[])_state[AsoK.BAG_H_ID]).Length; }
        }

        public int Revision
        {
            get { return _state == null ? 0 : ((int[])_state[AsoK.BAG_I])[AsoK.I_HREV]; }
        }

        public int IdAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? 0 : ((int[])_state[AsoK.BAG_H_ID])[at];
        }

        public VRCUrl MainAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? VRCUrl.Empty : ((VRCUrl[])_state[AsoK.BAG_H_MAIN])[at];
        }

        public VRCUrl AltAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? VRCUrl.Empty : ((VRCUrl[])_state[AsoK.BAG_H_ALT])[at];
        }

        public string TitleAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? "" : ((string[])_state[AsoK.BAG_H_TITLE])[at];
        }

        public int AddedByAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? -1 : ((int[])_state[AsoK.BAG_H_BY])[at];
        }

        public int FlagsAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? 0 : ((byte[])_state[AsoK.BAG_H_FLAGS])[at];
        }

        public VRCUrl SubtitleAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? VRCUrl.Empty : ((VRCUrl[])_state[AsoK.BAG_H_SUB])[at];
        }

        public string SubtitleLangAt(int i)
        {
            int at = _Slot(i);
            return at < 0 ? "" : ((string[])_state[AsoK.BAG_H_SUBLANG])[at];
        }

        private int _Slot(int i)
        {
            return _state != null && i >= 0 && i < ((int[])_state[AsoK.BAG_H_ID]).Length ? i : -1;
        }

        public void _Write()
        {
            if (_state == null) return;
            int[] numbers = (int[])_state[AsoK.BAG_I];
            hRev = numbers[AsoK.I_HREV];
            hAuthId = numbers[AsoK.I_HAUTH_ID];
            hLastMediaId = numbers[AsoK.I_HLAST_MEDIA_ID];
            // VRChat reads the synced fields later, so they need copies that do not change with the state.
            hId = (int[])((int[])_state[AsoK.BAG_H_ID]).Clone();
            hMain = (VRCUrl[])((VRCUrl[])_state[AsoK.BAG_H_MAIN]).Clone();
            hAlt = (VRCUrl[])((VRCUrl[])_state[AsoK.BAG_H_ALT]).Clone();
            hTitle = (string[])((string[])_state[AsoK.BAG_H_TITLE]).Clone();
            hAddedBy = (int[])((int[])_state[AsoK.BAG_H_BY]).Clone();
            hFlags = (byte[])((byte[])_state[AsoK.BAG_H_FLAGS]).Clone();
            hSub = (VRCUrl[])((VRCUrl[])_state[AsoK.BAG_H_SUB]).Clone();
            hSubLang = (string[])((string[])_state[AsoK.BAG_H_SUBLANG]).Clone();
            RequestSerialization();
        }

        private void _Fill()
        {
            if (hId == null) hId = new int[0];
            if (hMain == null) hMain = new VRCUrl[0];
            if (hAlt == null) hAlt = new VRCUrl[0];
            if (hTitle == null) hTitle = new string[0];
            if (hAddedBy == null) hAddedBy = new int[0];
            if (hFlags == null) hFlags = new byte[0];
            if (hSub == null) hSub = new VRCUrl[0];
            if (hSubLang == null) hSubLang = new string[0];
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
            numbers[AsoK.I_HREV] = hRev;
            numbers[AsoK.I_HAUTH_ID] = hAuthId;
            numbers[AsoK.I_HLAST_MEDIA_ID] = hLastMediaId;
            // The bag keeps these arrays, so they must be copies of the synced fields.
            object[] arrays = (object[])_state[AsoK.BAG_RX_ARR];
            arrays[AsoK.BAG_H_ID - AsoK.BAG_SUB_URL] = hId.Clone();
            arrays[AsoK.BAG_H_MAIN - AsoK.BAG_SUB_URL] = hMain.Clone();
            arrays[AsoK.BAG_H_ALT - AsoK.BAG_SUB_URL] = hAlt.Clone();
            arrays[AsoK.BAG_H_TITLE - AsoK.BAG_SUB_URL] = hTitle.Clone();
            arrays[AsoK.BAG_H_BY - AsoK.BAG_SUB_URL] = hAddedBy.Clone();
            arrays[AsoK.BAG_H_FLAGS - AsoK.BAG_SUB_URL] = hFlags.Clone();
            arrays[AsoK.BAG_H_SUB - AsoK.BAG_SUB_URL] = hSub.Clone();
            arrays[AsoK.BAG_H_SUBLANG - AsoK.BAG_SUB_URL] = hSubLang.Clone();
            player._OnStoreDeserialized(AsoK.SYNC_HISTORY);
        }

        public override void OnPostSerialization(SerializationResult result)
        {
            if (Utilities.IsValid(player)) player._OnStorePostSerialize(AsoK.SYNC_HISTORY, result.success, result.byteCount);
        }
    }
}
