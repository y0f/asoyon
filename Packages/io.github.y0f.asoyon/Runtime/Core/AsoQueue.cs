// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using VRC.SDKBase;

namespace Asoyon.Core
{
    public static class AsoQueue
    {
        public static int Enqueue(object[] bag, int id, VRCUrl main, VRCUrl alt, string title, int addedBy, int flags, VRCUrl sub, string subLang)
        {
            string mainText = Text(main);
            if (id == 0 || mainText.Length == 0) return AsoK.RES_INVALID;

            int[] bagI = (int[])bag[AsoK.BAG_I];
#if !COMPILER_UDONSHARP
            if (!AsoMut.Off(bag, AsoMut.ENQUEUE_IDEMPOTENT))
#endif
            {
                int queued = IndexOf(bag, id);
                if (queued >= 0) return Known(((VRCUrl[])bag[AsoK.BAG_Q_MAIN])[queued], mainText);
                if (id == bagI[AsoK.I_ENTRY_ID]) return Known(((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN], mainText);
                if (HistoryIndex(bag, id, mainText) >= 0) return AsoK.RES_DUPLICATE;
            }

            int[] cfgI = (int[])bag[AsoK.BAG_CFG_I];
            int[] ids = (int[])bag[AsoK.BAG_Q_ID];
            int[] by = (int[])bag[AsoK.BAG_Q_BY];
            int marked = bagI[AsoK.I_QPLAYING_ID];
            int waiting = 0;
            int own = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] == marked) continue;
                waiting++;
                if (by[i] == addedBy) own++;
            }
            int cap = cfgI[AsoK.CI_QUEUE_CAP];
            if (cap > AsoK.QUEUE_CAP_MAX) cap = AsoK.QUEUE_CAP_MAX;
            if (waiting >= cap) return AsoK.RES_QUEUE_FULL;
            int perPlayer = cfgI[AsoK.CI_QUEUE_PER_PLAYER];
            if (perPlayer > 0 && own >= perPlayer) return AsoK.RES_QUEUE_FULL;

            title = Clip(title, AsoK.TITLE_MAX);
            subLang = Clip(subLang, AsoK.LANG_MAX);
            int budget = cfgI[AsoK.CI_QUEUE_BYTES];
            int size = EntryBytes(main, alt, title, sub, subLang);
            if ((size > budget / 4 || WaitingBytes(bag) > budget - size)
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.PAYLOAD_LIMITS)
#endif
                ) return AsoK.RES_QUEUE_BYTES;

            Insert(bag, AsoK.BAG_Q_ID, ids.Length, id, main, alt, title, addedBy, flags & AsoK.EF_STORED_MASK, sub, subLang);
            return AsoK.RES_OK;
        }

        public static int Remove(object[] bag, int id)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int at = IndexOf(bag, id);
            if (at < 0 || IsPlaying(bagI, id)) return AsoK.RES_STALE;
            RemoveAt(bag, AsoK.BAG_Q_ID, at);
            if (bagI[AsoK.I_QPLAYING_ID] == id) bagI[AsoK.I_QPLAYING_ID] = 0;
            return AsoK.RES_OK;
        }

        // Unlike Remove, this also releases the entry the core is playing.
        public static int RemoveMarked(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int at = IndexOf(bag, bagI[AsoK.I_QPLAYING_ID]);
            bagI[AsoK.I_QPLAYING_ID] = 0;
            if (at < 0) return AsoK.RES_STALE;
            RemoveAt(bag, AsoK.BAG_Q_ID, at);
            return AsoK.RES_OK;
        }

        // A left entry goes into the history and its id never returns, so the entry waits under a new one.
        public static void RequeueMarked(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int id = bagI[AsoK.I_QPLAYING_ID];
            bagI[AsoK.I_QPLAYING_ID] = 0;
            if (Move(bag, id, 0) != AsoK.RES_OK) return;
            int[] ids = (int[])bag[AsoK.BAG_Q_ID];
            ids[ids.Length - 1] = NewEntryId(bag);
        }

        public static int Move(object[] bag, int id, int beforeId)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int from = IndexOf(bag, id);
            if (from < 0 || IsPlaying(bagI, id)) return AsoK.RES_STALE;
            if (beforeId == id) return AsoK.RES_OK;
            int count = ((int[])bag[AsoK.BAG_Q_ID]).Length;
            int before = count;
            if (beforeId != 0)
            {
                before = IndexOf(bag, beforeId);
                if (before < 0) return AsoK.RES_STALE;
            }
            int to = before > from ? before - 1 : before;
            int[] order = new int[count];
            int source = 0;
            for (int i = 0; i < count; i++)
            {
                if (i == to)
                {
                    order[i] = from;
                    continue;
                }
                if (source == from) source++;
                order[i] = source;
                source++;
            }
            Pick(bag, AsoK.BAG_Q_ID, order, count);
            return AsoK.RES_OK;
        }

        public static int SetTitle(object[] bag, int id, string title)
        {
            if (title.Length == 0) return AsoK.RES_INVALID;
            int at = IndexOf(bag, id);
            if (at < 0 || IsPlaying((int[])bag[AsoK.BAG_I], id)) return AsoK.RES_STALE;
            string[] titles = (string[])bag[AsoK.BAG_Q_TITLE];
            if (titles[at].Length > 0) return AsoK.RES_DUPLICATE;
            int budget = ((int[])bag[AsoK.BAG_CFG_I])[AsoK.CI_QUEUE_BYTES];
            int added = SyncBytes(title);
            if (BytesAt(bag, AsoK.BAG_Q_ID, at) + added > budget / 4 || WaitingBytes(bag) + added > budget) return AsoK.RES_QUEUE_BYTES;
            titles[at] = title;
            return AsoK.RES_OK;
        }

        public static int Clear(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int marked = bagI[AsoK.I_QPLAYING_ID];
            int[] order = new int[1];
            int kept = 0;
            if (IsPlaying(bagI, marked))
            {
                order[0] = IndexOf(bag, marked);
                if (order[0] >= 0) kept = 1;
            }
            else
            {
                bagI[AsoK.I_QPLAYING_ID] = 0;
            }
            Pick(bag, AsoK.BAG_Q_ID, order, kept);
            return AsoK.RES_OK;
        }

        public static int FirstWaiting(object[] bag)
        {
            int[] ids = (int[])bag[AsoK.BAG_Q_ID];
            int marked = ((int[])bag[AsoK.BAG_I])[AsoK.I_QPLAYING_ID];
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] != marked) return i;
            }
            return -1;
        }

        public static int IndexOf(object[] bag, int id)
        {
            return Find((int[])bag[AsoK.BAG_Q_ID], id);
        }

        public static bool Contains(object[] bag, int id)
        {
            return IndexOf(bag, id) >= 0;
        }

        public static bool HistoryContains(object[] bag, int id)
        {
            return Find((int[])bag[AsoK.BAG_H_ID], id) >= 0;
        }

        public static void PushHistory(object[] bag, bool failed)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int[] cfgI = (int[])bag[AsoK.BAG_CFG_I];
            string[] bagS = (string[])bag[AsoK.BAG_S];
            VRCUrl[] bagU = (VRCUrl[])bag[AsoK.BAG_U];
            int id = bagI[AsoK.I_ENTRY_ID];

            int flags = 0;
            VRCUrl sub = VRCUrl.Empty;
            string subLang = "";
            int queued = IndexOf(bag, id);
            if (queued >= 0)
            {
                // Only the queue knows which subtitle came with the entry: the core's list also holds tracks viewers added.
                flags = ((byte[])bag[AsoK.BAG_Q_FLAGS])[queued];
                sub = ((VRCUrl[])bag[AsoK.BAG_Q_SUB])[queued];
                subLang = ((string[])bag[AsoK.BAG_Q_SUBLANG])[queued];
            }
            else
            {
                int coreFlags = bagI[AsoK.I_FLAGS];
                if ((coreFlags & AsoK.F_LIVE_HINT) != 0) flags |= AsoK.EF_LIVE;
                flags |= ((coreFlags & AsoK.F_BACKEND_HINT_MASK) >> AsoK.F_BACKEND_HINT_SHIFT << AsoK.EF_BACKEND_SHIFT) & AsoK.EF_BACKEND_MASK;
                if ((id & AsoK.ENTRY_PLAYLIST_BIT) != 0) flags |= AsoK.EF_PLAYLIST;

                // On a replay from the history the queue no longer has the entry; its older history record does.
                int earlier = HistoryIndex(bag, id, Text(bagU[AsoK.U_MAIN]));
                if (earlier >= 0)
                {
                    flags = ((byte[])bag[AsoK.BAG_H_FLAGS])[earlier] & AsoK.EF_STORED_MASK;
                    sub = ((VRCUrl[])bag[AsoK.BAG_H_SUB])[earlier];
                    subLang = ((string[])bag[AsoK.BAG_H_SUBLANG])[earlier];
                }
            }
            if (failed) flags |= AsoK.EF_FAILED;
            // Media of "Play now" has no id, and only an id can play it again.
            if (id == 0) id = NewEntryId(bag);

            Insert(bag, AsoK.BAG_H_ID, 0, id, bagU[AsoK.U_MAIN], bagU[AsoK.U_ALT], Clip(bagS[AsoK.S_TITLE], AsoK.TITLE_MAX),
                bagI[AsoK.I_ADDED_BY], flags, sub, subLang);
            bagI[AsoK.I_HLAST_MEDIA_ID] = bagI[AsoK.I_MEDIA_ID];

            int cap = cfgI[AsoK.CI_HISTORY_CAP];
            if (cap > AsoK.HISTORY_CAP_MAX) cap = AsoK.HISTORY_CAP_MAX;
            int budget = cfgI[AsoK.CI_HISTORY_BYTES];
            int count = ((int[])bag[AsoK.BAG_H_ID]).Length;
            int keep = 0;
            int bytes = 0;
            while (keep < count && keep < cap)
            {
                bytes += BytesAt(bag, AsoK.BAG_H_ID, keep);
                if (bytes > budget) break;
                keep++;
            }
            if (keep == count) return;
            int[] order = new int[keep];
            for (int i = 0; i < keep; i++) order[i] = i;
            Pick(bag, AsoK.BAG_H_ID, order, keep);
        }

        // Decides the queue edits and the one effect that Reconcile carries out.
        public static int ReconcilePlan(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int phase = bagI[AsoK.I_PHASE];
            int entryId = bagI[AsoK.I_ENTRY_ID];
            int marked = bagI[AsoK.I_QPLAYING_ID];
            int released = 0;
            int plan = AsoK.RECON_NONE;
            if (PairSplit(bagI))
            {
                if (entryId != 0 && Contains(bag, entryId))
                {
                    plan = AsoK.RECON_MARK_CURRENT;
                    if (marked != entryId) released = marked;
                    marked = entryId;
                }
                else if (marked != 0 && HistoryContains(bag, marked))
                {
                    plan = AsoK.RECON_RELEASE;
                    released = marked;
                    marked = 0;
                }
                else if (Active(phase) && bagI[AsoK.I_HLAST_MEDIA_ID] == bagI[AsoK.I_MEDIA_ID])
                {
                    int at = IndexOf(bag, marked);
                    return at >= 0 ? AsoK.RECON_START | (at << AsoK.RECON_INDEX_SHIFT) : AsoK.RECON_ADVANCE;
                }
            }
            if (Active(phase)) return plan;

            int ended = 0;
            if (marked != 0 && marked == entryId)
            {
                plan |= AsoK.RECON_RELEASE;
                ended = marked;
                marked = 0;
            }
            if (marked != 0) return plan | AsoK.RECON_ADVANCE;
            if (phase == AsoK.PHASE_IDLE) return plan;
            int[] ids = (int[])bag[AsoK.BAG_Q_ID];
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] != released && ids[i] != ended) return plan | AsoK.RECON_ADVANCE;
            }
            return plan;
        }

        private static bool PairSplit(int[] bagI)
        {
            return bagI[AsoK.I_PAIR_SPLIT] != 0
                || (bagI[AsoK.I_QREV_SEEN] != bagI[AsoK.I_QREV] && bagI[AsoK.I_REV_SEEN] != bagI[AsoK.I_REV]);
        }

        // A left entry goes into the history and its id never returns to the queue, so a queue that still lists it is outdated.
        // Core and queue may agree then, when this client missed both writes.
        private static void DropPlayed(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            for (int at = ((int[])bag[AsoK.BAG_Q_ID]).Length - 1; at >= 0; at--)
            {
                int id = ((int[])bag[AsoK.BAG_Q_ID])[at];
                if (id == bagI[AsoK.I_ENTRY_ID] || id == bagI[AsoK.I_QPLAYING_ID]) continue;
                if (HistoryIndex(bag, id, Text(((VRCUrl[])bag[AsoK.BAG_Q_MAIN])[at])) < 0 && !LeftByCore(bagI, id)) continue;
                RemoveAt(bag, AsoK.BAG_Q_ID, at);
                AsoAuthority.TouchQueue(bag);
            }
        }

        private static bool LeftByCore(int[] bi, int entryId)
        {
            for (int i = 0; i < AsoK.LEFT_CAP; i++)
            {
                if (entryId != 0 && bi[AsoK.I_LEFT_ENTRY + i] == entryId) return true;
            }
            return false;
        }

        public static void Reconcile(object[] bag)
        {
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.RECONCILE_QUEUE)) return;
#endif
            int[] bagI = (int[])bag[AsoK.BAG_I];
            DropPlayed(bag);
            int plan = ReconcilePlan(bag);
            if ((plan & AsoK.RECON_MARK_CURRENT) != 0)
            {
                int entryId = bagI[AsoK.I_ENTRY_ID];
                if (bagI[AsoK.I_QPLAYING_ID] != entryId) RemoveMarked(bag);
                bagI[AsoK.I_QPLAYING_ID] = entryId;
            }
            if ((plan & AsoK.RECON_RELEASE) != 0) RemoveMarked(bag);
            if ((plan & (AsoK.RECON_MARK_CURRENT | AsoK.RECON_RELEASE)) != 0) AsoAuthority.TouchQueue(bag);

            int effect = plan & AsoK.RECON_EFFECT_MASK;
            if (effect == AsoK.RECON_START)
            {
                int at = plan >> AsoK.RECON_INDEX_SHIFT;
                AsoAuthority.LeaveCurrent(bag, false, true);
                AsoAuthority.StartMedia(bag, AsoK.ENTRY_FROM_QUEUE, at, AsoUrl.StartSeconds(Text(((VRCUrl[])bag[AsoK.BAG_Q_MAIN])[at])));
            }
            else if (effect == AsoK.RECON_ADVANCE)
            {
                AsoAuthority.Advance(bag, bagI[AsoK.I_MEDIA_ID], AsoK.REASON_SKIP, 1);
            }
        }

        public static int NewEntryId(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int seq = (bagI[AsoK.I_ENTRY_SEQ] + 1) & 0xFFFF;
            if (seq == 0) seq = 1;
            bagI[AsoK.I_ENTRY_SEQ] = seq;
            return ((bagI[AsoK.I_LOCAL_ID] & 0x3FFF) << 16) | seq;
        }

        public static int PlaylistEntryId(int listIndex, int trackIndex)
        {
            return AsoK.ENTRY_PLAYLIST_BIT | ((listIndex & 0x3FF) << 20) | (trackIndex & 0xFFFFF);
        }

        public static int SyncBytes(string text)
        {
            if (text == null) return 0;
            return 2 * text.Length;
        }

        public static int EntryBytes(VRCUrl main, VRCUrl alt, string title, VRCUrl sub, string subLang)
        {
            return AsoK.ENTRY_BASE_BYTES + SyncBytes(Text(main)) + SyncBytes(Text(alt)) + SyncBytes(title) + SyncBytes(Text(sub)) + SyncBytes(subLang);
        }

        public static int Bytes(object[] bag)
        {
            return StoreBytes(bag, AsoK.BAG_Q_ID, 0);
        }

        public static int HistoryBytes(object[] bag)
        {
            return StoreBytes(bag, AsoK.BAG_H_ID, 0);
        }

        public static int CoreWorstCase(int maxUrlLength, int maxSubtitleUrlLength)
        {
            double url = maxUrlLength > 0 ? maxUrlLength : 0;
            double subUrl = maxSubtitleUrlLength > 0 ? maxSubtitleUrlLength : 0;
            return AsoNum.ToIntSat(AsoK.CORE_SCALAR_BYTES + 2 * 2 * url + 2 * AsoK.TITLE_MAX
                + AsoK.SUB_URL_MAX * (2 * subUrl + 2 * AsoK.LANG_MAX + 4) + 4 * AsoK.GRANT_MAX);
        }

        private static bool Active(int phase)
        {
            return phase == AsoK.PHASE_LOADING || phase == AsoK.PHASE_PLAYING;
        }

        private static bool IsPlaying(int[] bagI, int id)
        {
            return id != 0 && id == bagI[AsoK.I_QPLAYING_ID] && id == bagI[AsoK.I_ENTRY_ID];
        }

        private static int Known(VRCUrl main, string mainText)
        {
            // A repeated id with another URL is another player's entry: the requester must not take it for its own.
            return Text(main) == mainText ? AsoK.RES_DUPLICATE : AsoK.RES_INVALID;
        }

        private static int HistoryIndex(object[] bag, int id, string mainText)
        {
            if (id == 0) return -1;
            int[] ids = (int[])bag[AsoK.BAG_H_ID];
            VRCUrl[] mains = (VRCUrl[])bag[AsoK.BAG_H_MAIN];
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] == id && Text(mains[i]) == mainText) return i;
            }
            return -1;
        }

        private static int Find(int[] ids, int id)
        {
            if (id == 0) return -1;
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] == id) return i;
            }
            return -1;
        }

        private static string Text(VRCUrl url)
        {
            if (url == null) return "";
            string text = url.Get();
            return text == null ? "" : text;
        }

        private static string Clip(string text, int max)
        {
            if (text == null) return "";
            if (text.Length <= max) return text;
            int last = text.ToCharArray()[max - 1];
            return text.Substring(0, last >= 0xD800 && last <= 0xDBFF ? max - 1 : max);
        }

        private static int BytesAt(object[] bag, int store, int i)
        {
            return EntryBytes(((VRCUrl[])bag[store + AsoK.E_MAIN])[i], ((VRCUrl[])bag[store + AsoK.E_ALT])[i], ((string[])bag[store + AsoK.E_TITLE])[i],
                ((VRCUrl[])bag[store + AsoK.E_SUB])[i], ((string[])bag[store + AsoK.E_SUBLANG])[i]);
        }

        private static int StoreBytes(object[] bag, int store, int skipId)
        {
            int[] ids = (int[])bag[store + AsoK.E_ID];
            int bytes = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                if (skipId != 0 && ids[i] == skipId) continue;
                bytes += BytesAt(bag, store, i);
            }
            return bytes;
        }

        private static int WaitingBytes(object[] bag)
        {
            return StoreBytes(bag, AsoK.BAG_Q_ID, ((int[])bag[AsoK.BAG_I])[AsoK.I_QPLAYING_ID]);
        }

        private static void RemoveAt(object[] bag, int store, int at)
        {
            int count = ((int[])bag[store + AsoK.E_ID]).Length - 1;
            int[] order = new int[count];
            for (int i = 0; i < count; i++) order[i] = i < at ? i : i + 1;
            Pick(bag, store, order, count);
        }

        // A synced array is as long as its content, so every change builds all eight arrays anew.
        private static void Pick(object[] bag, int store, int[] order, int count)
        {
            int[] ids = (int[])bag[store + AsoK.E_ID];
            VRCUrl[] mains = (VRCUrl[])bag[store + AsoK.E_MAIN];
            VRCUrl[] alts = (VRCUrl[])bag[store + AsoK.E_ALT];
            string[] titles = (string[])bag[store + AsoK.E_TITLE];
            int[] by = (int[])bag[store + AsoK.E_BY];
            byte[] flags = (byte[])bag[store + AsoK.E_FLAGS];
            VRCUrl[] subs = (VRCUrl[])bag[store + AsoK.E_SUB];
            string[] subLangs = (string[])bag[store + AsoK.E_SUBLANG];

            int[] newIds = new int[count];
            VRCUrl[] newMains = new VRCUrl[count];
            VRCUrl[] newAlts = new VRCUrl[count];
            string[] newTitles = new string[count];
            int[] newBy = new int[count];
            byte[] newFlags = new byte[count];
            VRCUrl[] newSubs = new VRCUrl[count];
            string[] newSubLangs = new string[count];
            for (int i = 0; i < count; i++)
            {
                int from = order[i];
                if (from < 0) continue;
                newIds[i] = ids[from];
                newMains[i] = mains[from];
                newAlts[i] = alts[from];
                newTitles[i] = titles[from];
                newBy[i] = by[from];
                newFlags[i] = flags[from];
                newSubs[i] = subs[from];
                newSubLangs[i] = subLangs[from];
            }
            bag[store + AsoK.E_ID] = newIds;
            bag[store + AsoK.E_MAIN] = newMains;
            bag[store + AsoK.E_ALT] = newAlts;
            bag[store + AsoK.E_TITLE] = newTitles;
            bag[store + AsoK.E_BY] = newBy;
            bag[store + AsoK.E_FLAGS] = newFlags;
            bag[store + AsoK.E_SUB] = newSubs;
            bag[store + AsoK.E_SUBLANG] = newSubLangs;
        }

        private static void Insert(object[] bag, int store, int at, int id, VRCUrl main, VRCUrl alt, string title, int addedBy, int flags, VRCUrl sub, string subLang)
        {
            int count = ((int[])bag[store + AsoK.E_ID]).Length + 1;
            int[] order = new int[count];
            for (int i = 0; i < count; i++) order[i] = i < at ? i : i - 1;
            order[at] = -1;
            Pick(bag, store, order, count);
            ((int[])bag[store + AsoK.E_ID])[at] = id;
            ((VRCUrl[])bag[store + AsoK.E_MAIN])[at] = main == null ? VRCUrl.Empty : main;
            ((VRCUrl[])bag[store + AsoK.E_ALT])[at] = alt == null ? VRCUrl.Empty : alt;
            ((string[])bag[store + AsoK.E_TITLE])[at] = title == null ? "" : title;
            ((int[])bag[store + AsoK.E_BY])[at] = addedBy;
            ((byte[])bag[store + AsoK.E_FLAGS])[at] = AsoNum.MaskByte(flags);
            ((VRCUrl[])bag[store + AsoK.E_SUB])[at] = sub == null ? VRCUrl.Empty : sub;
            ((string[])bag[store + AsoK.E_SUBLANG])[at] = subLang == null ? "" : subLang;
        }
    }
}
