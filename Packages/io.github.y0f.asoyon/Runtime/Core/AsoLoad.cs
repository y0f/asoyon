// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using VRC.SDKBase;

namespace Asoyon.Core
{
    public static class AsoLoad
    {
        public static bool SourceChanged(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            string[] bagS = (string[])bag[AsoK.BAG_S];
            return UrlText(bag, AsoK.U_MAIN) != Known(bagS[AsoK.S_APPLIED_MAIN])
                || UrlText(bag, AsoK.U_ALT) != Known(bagS[AsoK.S_APPLIED_ALT])
                || (bagI[AsoK.I_FLAGS] & (AsoK.F_LIVE_HINT | AsoK.F_BACKEND_HINT_MASK)) != bagI[AsoK.I_APPLIED_HINTS];
        }

        public static bool OnlyBackendChanged(object[] bag)
        {
            string[] bagS = (string[])bag[AsoK.BAG_S];
            int hints = ((int[])bag[AsoK.BAG_I])[AsoK.I_FLAGS] ^ ((int[])bag[AsoK.BAG_I])[AsoK.I_APPLIED_HINTS];
            return UrlText(bag, AsoK.U_MAIN) == Known(bagS[AsoK.S_APPLIED_MAIN]) && UrlText(bag, AsoK.U_ALT) == Known(bagS[AsoK.S_APPLIED_ALT])
                && (hints & AsoK.F_LIVE_HINT) == 0 && (hints & AsoK.F_BACKEND_HINT_MASK) != 0;
        }

        public static void InvalidateLoad(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            AsoKernel.Emit(bag, AsoK.CMD_BACKEND_STOP, 0, 0, 0, 0.0, null);
            bagI[AsoK.I_LOAD_SERIAL] = NextSerial(bagI[AsoK.I_LOAD_SERIAL]);
            bagI[AsoK.I_LOAD_MEDIA_ID] = 0;
            AsoKernel.Emit(bag, AsoK.CMD_LOAD_CANCEL, bagI[AsoK.I_ACTIVE_BACKEND], 0, 0, 0.0, null);
        }

        // A viewer who does not follow has no shared position to return to after a reload.
        public static void KeepPosition(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            double[] bagD = (double[])bag[AsoK.BAG_D];
            int local = bagI[AsoK.I_LOCAL];
            if (bagI[AsoK.I_FOLLOW_SHARED] != 0 || (local != AsoK.L_HOLD && local != AsoK.L_PLAYING) || LocalLive(bag)) return;
            double pos = AsoSync.Pos(bag);
            // A backend that raised an error no longer knows where it was.
            bool ready = (bagI[AsoK.I_SAMPLE_FLAGS] & AsoK.SAMPLE_READY) != 0;
            if (!ready && bagD[AsoK.D_NOW_LOCAL] >= bagD[AsoK.D_SEEK_SETTLE_UNTIL]) pos = bagD[AsoK.D_LAST_POS];
            if (pos >= 0.0) bagD[AsoK.D_RESUME_AT] = pos;
        }

        // choice: the viewer's previous backend choice plus 1, or 0 when the hint for everyone changed.
        public static void StartSwitch(object[] bag, int from, int choice)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            bagI[AsoK.I_SWITCH_BACK] = from;
            bagI[AsoK.I_SWITCH_CHOICE] = choice;
        }

        private static void SwitchFailed(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int back = bagI[AsoK.I_SWITCH_BACK];
            int choice = bagI[AsoK.I_SWITCH_CHOICE];
            StartSwitch(bag, 0, 0);
            if (choice > 0) bagI[AsoK.I_LOCAL_BACKEND] = choice - 1;
            RearmRetry(bag);
            AsoKernel.Emit(bag, AsoK.CMD_RAISE, AsoK.RAISE_SWITCH_FAILED, Other(back), choice > 0 ? 1 : 0, 0.0, null);
        }

        private static bool SwitchPending(int[] bagI)
        {
            return bagI[AsoK.I_SWITCH_BACK] != 0 && bagI[AsoK.I_SWITCH_BACK] != bagI[AsoK.I_PICKED_BACKEND];
        }

        private static void SwitchBack(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int back = bagI[AsoK.I_SWITCH_BACK];
            SwitchFailed(bag);
            Pick(bag);
            if (bagI[AsoK.I_PICKED_BACKEND] != back)
            {
                bagI[AsoK.I_PICKED_BACKEND] = back;
                bagI[AsoK.I_RETRY_BACKEND] = back;
                // The variant was matched against the backend that failed.
                bagI[AsoK.I_PICKED_VARIANT] = 0;
                bagI[AsoK.I_PICKED_URL_SLOT] = PairSlot(bag);
                bagI[AsoK.I_RETRY_URL_SLOT] = bagI[AsoK.I_PICKED_URL_SLOT];
                bagI[AsoK.I_URL_HASH] = AsoUrl.Hash(UrlText(bag, bagI[AsoK.I_PICKED_URL_SLOT]));
            }
            // It played on this backend a moment ago, so a remembered failure does not count.
            AsoRetry.ForgetDead(bag, bagI[AsoK.I_URL_HASH]);
            Reload(bag, AsoK.PRIO_ACTIVE);
        }

        // A viewer away from the player loads nothing until the return.
        public static void Unload(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            KeepPosition(bag);
            InvalidateLoad(bag);
            AsoKernel.CancelTimer(bag, AsoK.T_HOLD);
            AsoKernel.CancelTimer(bag, AsoK.T_WRAP);
            AsoKernel.CancelTimer(bag, AsoK.T_RETRY);
            AsoKernel.CancelTimer(bag, AsoK.T_SPEED);
            RearmRetry(bag);
            bagI[AsoK.I_SPEED_RELOAD_PENDING] = 0;
            bagI[AsoK.I_LOCAL_FAIL_CLASS] = AsoK.FAIL_NONE;
            SetLocal(bag, AsoK.L_NONE);
        }

        public static void BeginLoad(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            double[] bagD = (double[])bag[AsoK.BAG_D];
            Pick(bag);
            bagI[AsoK.I_LOCAL_FAIL_CLASS] = AsoK.FAIL_NONE;
            // The duration of the previous media must not decide the retry plan of a first load that fails.
            bagD[AsoK.D_LOCAL_DURATION] = 0.0;
            bagD[AsoK.D_DUR_AT_READY] = AsoK.NO_TIME;
            int failClass = Blocked(bag, bagI[AsoK.I_RETRY_URL_SLOT], false);
            if (failClass != AsoK.FAIL_NONE)
            {
                Stop(bag, failClass);
                return;
            }
            Select(bag, bagI[AsoK.I_RETRY_BACKEND]);
            RequestSlot(bag, AsoK.PRIO_ACTIVE, false);
            SetReport(bag, AsoK.REP_TRYING, 0);
            Output(bag, AsoK.OUT_LOADING);
        }

        public static void Reload(object[] bag, int priority)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            KeepPosition(bag);
            InvalidateLoad(bag);
            AsoKernel.CancelTimer(bag, AsoK.T_RETRY);
            // Only the viewer's own reload picks again; any other reload keeps the backend and URL that last loaded.
            if (priority == AsoK.PRIO_USER || bagI[AsoK.I_RETRY_BACKEND] == AsoK.BACKEND_AUTO)
            {
                Pick(bag);
                if (priority == AsoK.PRIO_USER) AsoRetry.ForgetDead(bag, bagI[AsoK.I_URL_HASH]);
            }
            bagI[AsoK.I_LOCAL_FAIL_CLASS] = AsoK.FAIL_NONE;
            int failClass = Blocked(bag, bagI[AsoK.I_RETRY_URL_SLOT], priority == AsoK.PRIO_USER);
            if (failClass != AsoK.FAIL_NONE)
            {
                Stop(bag, failClass);
                return;
            }
            Select(bag, bagI[AsoK.I_RETRY_BACKEND]);
            RequestSlot(bag, priority, false);
            SetReport(bag, AsoK.REP_TRYING, 0);
            Output(bag, AsoK.OUT_LOADING);
        }

        public static void OnSlotGranted(object[] bag, int backendKey)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            double[] bagD = (double[])bag[AsoK.BAG_D];
            if (bagI[AsoK.I_LOCAL] != AsoK.L_WAIT_SLOT || backendKey != bagI[AsoK.I_ACTIVE_BACKEND])
            {
                AsoKernel.Emit(bag, AsoK.CMD_SLOT_RESULT, backendKey, AsoK.SLOT_DECLINED, 0, 0.0, null);
                return;
            }
            bagI[AsoK.I_LOAD_SERIAL] = NextSerial(bagI[AsoK.I_LOAD_SERIAL]);
            bagI[AsoK.I_LOAD_MEDIA_ID] = bagI[AsoK.I_APPLIED_MEDIA_ID];
            bool liveHint = (bagI[AsoK.I_FLAGS] & AsoK.F_LIVE_HINT) != 0;
            double speed = bagD[AsoK.D_SPEED];
            if (liveHint || bagD[AsoK.D_DURATION] < 0.0 || bagI[AsoK.I_LOCAL_LIVE] != 0 || !(speed > 0.0)) speed = 1.0;
            bagD[AsoK.D_LOADED_SPEED] = speed;
            AsoKernel.Emit(bag, AsoK.CMD_BACKEND_SPEED, 0, 0, 0, speed, null);
            AsoKernel.Emit(bag, AsoK.CMD_BACKEND_LOOP, AsoSync.NativeLoop(bag) && !liveHint ? 1 : 0, 0, 0, 0.0, null);
            AsoKernel.Emit(bag, AsoK.CMD_BACKEND_LOAD, bagI[AsoK.I_RETRY_URL_SLOT], bagI[AsoK.I_LOAD_SERIAL], 0, 0.0, null);
            SetLocal(bag, AsoK.L_LOADING);
            bagD[AsoK.D_LOAD_ISSUED_AT] = bagD[AsoK.D_NOW_LOCAL];
            bagI[AsoK.I_VARIANT_PENDING] = 0;
            Output(bag, AsoK.OUT_LOADING);
            AsoKernel.Emit(bag, AsoK.CMD_RAISE, AsoK.RAISE_LOADING, 0, 0, 0.0, null);
        }

        public static void OnBackendReady(object[] bag, int serial, int width, int height)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            double[] bagD = (double[])bag[AsoK.BAG_D];
            if (bagI[AsoK.I_LOCAL] != AsoK.L_LOADING || (serial != bagI[AsoK.I_LOAD_SERIAL]
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.LOAD_SERIAL)
#endif
                )) return;
            AsoKernel.Emit(bag, AsoK.CMD_SLOT_RESULT, bagI[AsoK.I_ACTIVE_BACKEND], AsoK.SLOT_READY, 0, 0.0, null);
            bagD[AsoK.D_POS_AT_READY] = AsoNum.IsFinite(bagD[AsoK.D_SAMPLE_POS]) ? bagD[AsoK.D_SAMPLE_POS] : 0.0;
            bagD[AsoK.D_DUR_AT_READY] = AsoK.NO_TIME;
            bagD[AsoK.D_LOCAL_DURATION] = 0.0;
            LatchDuration(bag);
            bagI[AsoK.I_LOCAL_FAIL_CLASS] = AsoK.FAIL_NONE;
            // A retry after the plan may have loaded a URL that Fail had remembered as dead.
            AsoRetry.ForgetDead(bag, AsoUrl.Hash(UrlText(bag, bagI[AsoK.I_PICKED_URL_SLOT])));
            // The retry plan of a file tries the other backend by itself.
            if (bagI[AsoK.I_SWITCH_BACK] == bagI[AsoK.I_ACTIVE_BACKEND] && bagI[AsoK.I_PICKED_BACKEND] != bagI[AsoK.I_SWITCH_BACK])
            {
                SwitchFailed(bag);
                bagI[AsoK.I_PICKED_BACKEND] = bagI[AsoK.I_ACTIVE_BACKEND];
            }
            else StartSwitch(bag, 0, 0);
            SetLocal(bag, AsoK.L_HOLD);
            bagD[AsoK.D_HEALTHY_SINCE] = AsoK.NO_TIME;
            bagD[AsoK.D_PLAY_STARTED_AT] = bagD[AsoK.D_NOW_LOCAL];
            bagI[AsoK.I_SPEED_RELOAD_PENDING] = 0;
            // A load that became ready is at the live edge: the resume must not load it again.
            bagI[AsoK.I_LIVE_PAUSED] = 0;
            AsoSync.ApplyBackendParams(bag);
            AsoSync.ApplyDiscontinuity(bag, Cfg(bag, AsoK.CD_APPLY_EPS), true);
            // ApplyDiscontinuity may have reloaded; then nothing is ready.
            if (!Holds(bagI[AsoK.I_LOCAL])) return;
            Output(bag, PlayingOut(bagI));
            AsoKernel.Emit(bag, AsoK.CMD_RAISE, AsoK.RAISE_READY, 0, 0, 0.0, null);
        }

        public static void OnBackendError(object[] bag, int serial, int videoError)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int local = bagI[AsoK.I_LOCAL];
            if (serial != bagI[AsoK.I_LOAD_SERIAL]
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.LOAD_SERIAL)
#endif
                ) return;
            if (!Holds(local) && local != AsoK.L_LOADING) return;
            // After its end a client needs the backend again only for a loop. Everything else brings a discontinuity, which loads again.
            if (local == AsoK.L_ENDED && !(AsoSync.Looping(bag) && bagI[AsoK.I_FOLLOW_SHARED] != 0
                && (bagI[AsoK.I_PHASE] == AsoK.PHASE_LOADING || bagI[AsoK.I_PHASE] == AsoK.PHASE_PLAYING)))
            {
                InvalidateLoad(bag);
                return;
            }
            Fail(bag, AsoRetry.Classify(videoError));
        }

        public static void OnBackendEnd(object[] bag, int serial)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            double[] bagD = (double[])bag[AsoK.BAG_D];
            int local = bagI[AsoK.I_LOCAL];
            if (serial != bagI[AsoK.I_LOAD_SERIAL]
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.LOAD_SERIAL)
#endif
                ) return;
            if (local != AsoK.L_HOLD && local != AsoK.L_PLAYING) return;
            if ((bagI[AsoK.I_FLAGS] & AsoK.F_LIVE_HINT) != 0)
            {
                Fail(bag, AsoK.FAIL_STREAM_END);
                return;
            }
            // AVPro raises the end of a running MPEG-TS stream without a position. A file misread as a stream has one and keeps its end.
            if (!AsoNum.IsFinite(bagD[AsoK.D_SAMPLE_POS]) && ObservesLive(bag))
            {
                Fail(bag, AsoK.FAIL_STREAM_END);
                return;
            }
            if (bagI[AsoK.I_FOLLOW_SHARED] == 0 && !(AsoSync.NativeLoop(bag) && !LocalLive(bag)))
            {
                AsoKernel.Emit(bag, AsoK.CMD_BACKEND_PAUSE, 0, 0, 0, 0.0, null);
                SetLocal(bag, AsoK.L_ENDED);
                bagD[AsoK.D_ENDED_AT] = bagD[AsoK.D_NOW_LOCAL];
                AsoSync.PrivateReport(bag);
                return;
            }
            if (AsoSync.Looping(bag)
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.LOOP_RESTART)
#endif
                )
            {
                if (LocalLive(bag))
                {
                    // A stream has no loop to rejoin: no seek and no end vote. The last frame stays until END_WAIT reloads it.
                    AsoKernel.Emit(bag, AsoK.CMD_BACKEND_PAUSE, 0, 0, 0, 0.0, null);
                    SetLocal(bag, AsoK.L_ENDED);
                    bagD[AsoK.D_ENDED_AT] = bagD[AsoK.D_NOW_LOCAL];
                    // No tick may have seen the stream yet, and LocalPlayback returns the client to the loop only by this flag.
                    bagI[AsoK.I_LOCAL_LIVE] = 1;
                    return;
                }
                if (AsoSync.NativeLoop(bag)) AsoKernel.Emit(bag, AsoK.CMD_RAISE, AsoK.RAISE_LOOP, 0, 0, 0.0, null);
                AsoSync.LoopRestart(bag, true);
                return;
            }
            AsoKernel.Emit(bag, AsoK.CMD_BACKEND_PAUSE, 0, 0, 0, 0.0, null);
            SetLocal(bag, AsoK.L_ENDED);
            bagD[AsoK.D_ENDED_AT] = bagD[AsoK.D_NOW_LOCAL];
            SetReport(bag, AsoK.REP_ENDED, DurationReport(bag));
        }

        public static void OnBackendTexture(object[] bag, bool hasTexture)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            bagI[AsoK.I_HAS_TEXTURE] = hasTexture ? 1 : 0;
            if (hasTexture && bagI[AsoK.I_OUT_STATE] == AsoK.OUT_AUDIO_ONLY) Output(bag, PlayingOut(bagI));
        }

        public static void Fail(object[] bag, int failClass)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            double[] bagD = (double[])bag[AsoK.BAG_D];
            bool wasLoading = bagI[AsoK.I_LOCAL] == AsoK.L_LOADING;
            string text = UrlText(bag, bagI[AsoK.I_PICKED_URL_SLOT]);
            bool live = LocalLive(bag) || bagI[AsoK.I_LOCAL_LIVE] != 0 || MaybeLive(bag, text);
            KeepPosition(bag);
            InvalidateLoad(bag);
            if (wasLoading)
            {
                int result = failClass == AsoK.FAIL_RATE_LIMITED ? AsoK.SLOT_RATE_LIMITED
                    : failClass == AsoK.FAIL_TIMEOUT ? AsoK.SLOT_TIMEOUT : AsoK.SLOT_ERROR;
                AsoKernel.Emit(bag, AsoK.CMD_SLOT_RESULT, bagI[AsoK.I_ACTIVE_BACKEND], result, 0, 0.0, null);
            }
            bagD[AsoK.D_HEALTHY_SINCE] = AsoK.NO_TIME;

            int picked = bagI[AsoK.I_PICKED_BACKEND];
            int attempt = bagI[AsoK.I_ATTEMPT] < 1 ? 1 : bagI[AsoK.I_ATTEMPT];
            // An alternate this client may not load does not count. The alternate of a variant is the main or alternate URL.
            int altSlot = bagI[AsoK.I_PICKED_URL_SLOT] == AsoK.U_VARIANT ? PairSlot(bag) : 1 - bagI[AsoK.I_PICKED_URL_SLOT];
            bool hasAlt = Blocked(bag, altSlot, false) == AsoK.FAIL_NONE;
            int plan = AsoRetry.Next(failClass, attempt, bagI[AsoK.I_STALL_COUNT], bagI[AsoK.I_RATE_LIMITED_RUN], live,
                hasAlt, CanPlay(bag, Other(picked), text));
            int planClass = (plan >> AsoK.PLAN_CLASS_SHIFT) & 0xF;
            bool stops = (plan & AsoK.PLAN_RETRY) == 0;
            bool givenUp = stops || (plan & AsoK.PLAN_REPORT_FAILED) != 0;
            // The media can end while a load is under way, and then no later change would end the retries.
            if (givenUp && !AsoSync.Active(bagI[AsoK.I_PHASE])) stops = true;
            // Not FAIL_BLOCKED: the viewer can turn on "Allow Untrusted URLs" at any time, and the world is not told.
            if (givenUp && AsoRetry.IsPermanent(planClass) && planClass != AsoK.FAIL_BLOCKED) AsoRetry.RememberDead(bag, AsoUrl.Hash(text));
            if (stops)
            {
                Stop(bag, planClass);
                return;
            }
            if (givenUp && !live && SwitchPending(bagI))
            {
                SwitchBack(bag);
                return;
            }

            bagI[AsoK.I_RATE_LIMITED_RUN] = failClass == AsoK.FAIL_RATE_LIMITED ? bagI[AsoK.I_RATE_LIMITED_RUN] + 1 : 0;
            if (failClass == AsoK.FAIL_STALL) bagI[AsoK.I_STALL_COUNT]++;
            // A retry that costs no attempt repeats the load that just failed, whatever the attempt counter says.
            if ((plan & AsoK.PLAN_COSTS_ATTEMPT) != 0)
            {
                attempt = ((plan >> AsoK.PLAN_BACKOFF_SHIFT) & 0xFF) + 1;
                bagI[AsoK.I_RETRY_BACKEND] = (plan & AsoK.PLAN_OTHER_BACKEND) != 0 ? Other(picked) : picked;
                bagI[AsoK.I_RETRY_URL_SLOT] = bagI[AsoK.I_PICKED_URL_SLOT];
                if ((plan & AsoK.PLAN_USE_ALT) != 0)
                {
                    string altText = UrlText(bag, altSlot);
                    bagI[AsoK.I_RETRY_URL_SLOT] = altSlot;
                    // The alternate keeps the first backend, unless only the other one can play it.
                    if (!CanPlay(bag, picked, altText) && CanPlay(bag, Other(picked), altText)) bagI[AsoK.I_RETRY_BACKEND] = Other(picked);
                }
            }
            bagI[AsoK.I_ATTEMPT] = attempt;
            double delay = AsoRetry.Delay(plan, AsoNum.Random01(bagI));
            bagI[AsoK.I_LOCAL_FAIL_CLASS] = planClass;
            SetLocal(bag, AsoK.L_RETRY_WAIT);
            AsoKernel.ArmTimer(bag, AsoK.T_RETRY, delay);
            if ((plan & AsoK.PLAN_REPORT_FAILED) != 0) SetReport(bag, AsoK.REP_FAILED, planClass);
            // A reported failure stands until the media is ready again.
            else if (bagI[AsoK.I_REPORT_STATE] != AsoK.REP_FAILED) SetReport(bag, AsoK.REP_TRYING, 0);
            if ((plan & AsoK.PLAN_RAISE_ERROR) != 0) AsoKernel.Emit(bag, AsoK.CMD_RAISE, AsoK.RAISE_ERROR, planClass, 0, 0.0, null);
            Output(bag, planClass == AsoK.FAIL_RATE_LIMITED ? AsoK.OUT_RATE_LIMITED : AsoK.OUT_LOADING);
            AsoKernel.Emit(bag, AsoK.CMD_RAISE, AsoK.RAISE_RETRY, planClass, 0, delay, null);
        }

        public static void OnRetryTimer(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            if (bagI[AsoK.I_LOCAL] != AsoK.L_RETRY_WAIT) return;
            if (bagI[AsoK.I_RETRY_BACKEND] == AsoK.BACKEND_AUTO) Pick(bag);
            // The plan goes on with a URL it has itself remembered as dead.
            int failClass = Blocked(bag, bagI[AsoK.I_RETRY_URL_SLOT], true);
            if (failClass != AsoK.FAIL_NONE)
            {
                Stop(bag, failClass);
                return;
            }
            bagI[AsoK.I_URL_HASH] = AsoUrl.Hash(UrlText(bag, bagI[AsoK.I_RETRY_URL_SLOT]));
            Select(bag, bagI[AsoK.I_RETRY_BACKEND]);
            RequestSlot(bag, AsoK.PRIO_RETRY, true);
        }

        public static void OnSpeedTimer(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            double[] bagD = (double[])bag[AsoK.BAG_D];
            if (bagI[AsoK.I_SPEED_RELOAD_PENDING] == 0 || !Holds(bagI[AsoK.I_LOCAL])) return;
            double speed = LocalLive(bag) ? 1.0 : bagD[AsoK.D_SPEED];
            if (bagI[AsoK.I_VARIANT_PENDING] == 0 && speed == bagD[AsoK.D_LOADED_SPEED])
            {
                bagI[AsoK.I_SPEED_RELOAD_PENDING] = 0;
                return;
            }
            // A new variant may have a URL of its own, so PRIO_USER picks again.
            Reload(bag, bagI[AsoK.I_VARIANT_PENDING] != 0 ? AsoK.PRIO_USER : AsoK.PRIO_ACTIVE);
        }

        public static void RearmRetry(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            bagI[AsoK.I_ATTEMPT] = 1;
            bagI[AsoK.I_STALL_COUNT] = 0;
            bagI[AsoK.I_RATE_LIMITED_RUN] = 0;
        }

        public static void ClearReport(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            bagI[AsoK.I_REPORT_STATE] = AsoK.REP_NONE;
            bagI[AsoK.I_REPORT_VALUE] = 0;
        }

        public static void SetReport(object[] bag, int state, int value)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            // A report names the media its load was issued for, not the current synced media.
            int media = bagI[AsoK.I_LOAD_MEDIA_ID] != 0 ? bagI[AsoK.I_LOAD_MEDIA_ID] : bagI[AsoK.I_APPLIED_MEDIA_ID];
            int disc = bagI[AsoK.I_APPLIED_DISC_SEQ];
            if (bagI[AsoK.I_REPORT_MEDIA_ID] == media && bagI[AsoK.I_REPORT_STATE] == state && bagI[AsoK.I_REPORT_VALUE] == value
                && (state != AsoK.REP_ENDED || bagI[AsoK.I_REPORT_DISC] == disc))
            {
                return;
            }
            bagI[AsoK.I_REPORT_MEDIA_ID] = media;
            bagI[AsoK.I_REPORT_DISC] = disc;
            bagI[AsoK.I_REPORT_STATE] = state;
            bagI[AsoK.I_REPORT_VALUE] = value;
            SendReport(bag);
        }

        public static void SendReport(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            double[] bagD = (double[])bag[AsoK.BAG_D];
            if (bagI[AsoK.I_REPORT_STATE] == AsoK.REP_NONE)
            {
                bagI[AsoK.I_REPORT_MEDIA_ID] = bagI[AsoK.I_MEDIA_ID];
                bagI[AsoK.I_REPORT_DISC] = bagI[AsoK.I_APPLIED_DISC_SEQ];
                bagI[AsoK.I_REPORT_VALUE] = 0;
            }
            // An end keeps the discontinuity it was reached in. A ready client is ready for the one it applied last.
            if (bagI[AsoK.I_REPORT_STATE] == AsoK.REP_READY) bagI[AsoK.I_REPORT_DISC] = bagI[AsoK.I_APPLIED_DISC_SEQ];
            if (bagI[AsoK.I_ROLE] == AsoK.R_AUTHORITY)
            {
                AsoGate.OnReport(bag, bagI[AsoK.I_LOCAL_ID], bagI[AsoK.I_REPORT_MEDIA_ID], bagI[AsoK.I_REPORT_DISC],
                    bagI[AsoK.I_REPORT_STATE], bagI[AsoK.I_REPORT_VALUE]);
                return;
            }
            AsoKernel.Emit(bag, AsoK.CMD_SEND_REPORT, 0, 0, 0, 0.0, null);
            bagI[AsoK.I_REPORTED_AUTH_ID] = bagI[AsoK.I_KNOWN_AUTH_ID];
            bagI[AsoK.I_REPORTED_AUTH_SEQ] = bagI[AsoK.I_KNOWN_AUTH_SEQ];
            bagD[AsoK.D_REPORT_SENT_AT] = bagD[AsoK.D_NOW_LOCAL];
            bagD[AsoK.D_REPORT_REFRESH_AT] = bagD[AsoK.D_NOW_LOCAL]
                + Cfg(bag, AsoK.CD_REPORT_REFRESH) * (1.0 + 0.25 * AsoNum.Random01(bagI));
        }

        public static void RekeyReport(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            if (bagI[AsoK.I_REPORT_STATE] == AsoK.REP_NONE) return;
            bagI[AsoK.I_REPORT_MEDIA_ID] = bagI[AsoK.I_MEDIA_ID];
            SendReport(bag);
        }

        public static void ReportRepeat(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            double[] bagD = (double[])bag[AsoK.BAG_D];
            int state = bagI[AsoK.I_REPORT_STATE];
            int phase = bagI[AsoK.I_PHASE];
            if (bagI[AsoK.I_ROLE] == AsoK.R_AUTHORITY || state == AsoK.REP_NONE) return;
            // Before a new start the authority forgets who was ready, and a client that needs no new load has nothing new to report.
            // In every phase: the tallies of media that ended count again when it is resumed.
            if (state == AsoK.REP_READY && bagI[AsoK.I_REPORT_DISC] != bagI[AsoK.I_APPLIED_DISC_SEQ]
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.REPORT_ON_DISC)
#endif
                )
            {
                SendReport(bag);
                return;
            }
            if (phase != AsoK.PHASE_LOADING && phase != AsoK.PHASE_PLAYING) return;
            double now = bagD[AsoK.D_NOW_LOCAL];
            double age = now - bagD[AsoK.D_REPORT_SENT_AT];
            bool due;
            if (state == AsoK.REP_READY && (bagI[AsoK.I_FLAGS] & AsoK.F_START_PENDING) != 0 && age >= Cfg(bag, AsoK.CD_REPORT_REPEAT)) due = true;
            else if (state == AsoK.REP_ENDED && bagI[AsoK.I_LOCAL] == AsoK.L_ENDED && age >= Cfg(bag, AsoK.CD_REPORT_REPEAT)) due = true;
            else if (state == AsoK.REP_FAILED && age >= Cfg(bag, AsoK.CD_FAIL_REPEAT)) due = true;
            else due = now >= bagD[AsoK.D_REPORT_REFRESH_AT]
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.REPORT_REFRESH)
#endif
                ;
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.REPORT_REPEAT)) due = now >= bagD[AsoK.D_REPORT_REFRESH_AT];
#endif
            if (due) SendReport(bag);
        }

        public static bool ObservesLive(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            double[] bagD = (double[])bag[AsoK.BAG_D];
            // A backend that lost its media reports no duration either, and that is not a stream.
            if (!Holds(bagI[AsoK.I_LOCAL]) || (bagI[AsoK.I_LOCAL] == AsoK.L_ENDED && bagI[AsoK.I_LOAD_MEDIA_ID] == 0)) return false;
            double d = bagD[AsoK.D_SAMPLE_DUR];
            double atReady = bagD[AsoK.D_DUR_AT_READY];
            // Zero after a known duration means the backend lost its media without an error event. The stall test handles that.
            if (bagI[AsoK.I_ACTIVE_BACKEND] == AsoK.BACKEND_AVPRO && (!AsoNum.IsFinite(d) || d < 0.0 || (d == 0.0 && !(atReady > 0.0)))) return true;
            if (!(atReady > 0.0)) return false;
            if (d - atReady > 0.5) return true;
            double posAtReady = bagD[AsoK.D_POS_AT_READY];
            return posAtReady > 1.0 && atReady - posAtReady < Cfg(bag, AsoK.CD_LIVE_EDGE);
        }

        public static bool LocalLive(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            double[] bagD = (double[])bag[AsoK.BAG_D];
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.LOCAL_LIVE)) return false;
#endif
            return (bagI[AsoK.I_FLAGS] & AsoK.F_LIVE_HINT) != 0 || bagD[AsoK.D_DURATION] < 0.0 || ObservesLive(bag);
        }

        public static void LatchDuration(object[] bag)
        {
            double[] bagD = (double[])bag[AsoK.BAG_D];
            double d = bagD[AsoK.D_SAMPLE_DUR];
            if (!AsoNum.IsFinite(d) || d <= 0.0) return;
            if (!(bagD[AsoK.D_DUR_AT_READY] > 0.0))
            {
                bagD[AsoK.D_DUR_AT_READY] = d;
                bagD[AsoK.D_LOCAL_DURATION] = d;
                return;
            }
            double change = d - bagD[AsoK.D_LOCAL_DURATION];
            if ((change > 0.5 || change < -0.5) && !ObservesLive(bag)) bagD[AsoK.D_LOCAL_DURATION] = d;
        }

        public static int DurationReport(object[] bag)
        {
            if (ObservesLive(bag)) return -1;
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.SAT_CASTS) && !(System.Math.Abs(((double[])bag[AsoK.BAG_D])[AsoK.D_LOCAL_DURATION] * 1000.0) <= int.MaxValue)) throw new System.OverflowException();
#endif
            return AsoNum.ToIntSat(((double[])bag[AsoK.BAG_D])[AsoK.D_LOCAL_DURATION] * 1000.0);
        }

        public static void LiveCheck(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            LatchDuration(bag);
            if (LocalLive(bag) != (bagI[AsoK.I_LOCAL_LIVE] != 0))
            {
                AsoSync.ApplyDiscontinuity(bag, Cfg(bag, AsoK.CD_APPLY_EPS), false);
                return;
            }
            int state = bagI[AsoK.I_REPORT_STATE];
            if (state != AsoK.REP_READY && state != AsoK.REP_ENDED) return;
            int value = DurationReport(bag);
            if (value != bagI[AsoK.I_REPORT_VALUE]) SetReport(bag, state, value);
        }

        // Asked before every slot request, so no slot is spent on a load that cannot work.
        private static int Blocked(object[] bag, int slot, bool viewerInitiated)
        {
            string text = UrlText(bag, slot);
            if (text.Length == 0) return AsoK.FAIL_INVALID;
            return AsoUrl.LocalBlock(text, ((int[])bag[AsoK.BAG_I])[AsoK.I_PLATFORM], AnyCanPlay(bag, text),
                AsoRetry.IsKnownDead(bag, AsoUrl.Hash(text)), viewerInitiated);
        }

        private static void Stop(object[] bag, int failClass)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            if (SwitchPending(bagI))
            {
                SwitchBack(bag);
                return;
            }
            ShowStopped(bag, failClass);
            SetReport(bag, AsoK.REP_FAILED, failClass);
            AsoKernel.Emit(bag, AsoK.CMD_RAISE, AsoK.RAISE_ERROR, failClass, 0, 0.0, null);
        }

        public static void ShowStopped(object[] bag, int failClass)
        {
            ((int[])bag[AsoK.BAG_I])[AsoK.I_LOCAL_FAIL_CLASS] = failClass;
            SetLocal(bag, AsoK.L_STOPPED);
            Output(bag, failClass == AsoK.FAIL_BLOCKED ? AsoK.OUT_BLOCKED
                : failClass == AsoK.FAIL_RATE_LIMITED ? AsoK.OUT_RATE_LIMITED : AsoK.OUT_ERROR);
        }

        private static void SetLocal(object[] bag, int state)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            double[] bagD = (double[])bag[AsoK.BAG_D];
            if (state == AsoK.L_WAIT_SLOT) bagD[AsoK.D_WAIT_SLOT_SINCE] = bagD[AsoK.D_NOW_LOCAL];
            if (bagI[AsoK.I_LOCAL] == state) return;
            bagI[AsoK.I_LOCAL] = state;
            AsoKernel.Emit(bag, AsoK.CMD_LOCAL_STATE, state, bagI[AsoK.I_LOCAL_FAIL_CLASS], 0, 0.0, null);
            AsoKernel.Emit(bag, AsoK.CMD_RAISE, AsoK.RAISE_LOCAL_STATE_CHANGED, state, 0, 0.0, null);
        }

        private static void Output(object[] bag, int state)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            bagI[AsoK.I_OUT_STATE] = state;
            AsoKernel.Emit(bag, AsoK.CMD_OUTPUT_STATE, state, bagI[AsoK.I_LOCAL] == AsoK.L_PLAYING ? 1 : 0, 0, 0.0, null);
        }

        private static int PlayingOut(int[] bagI)
        {
            return bagI[AsoK.I_LOCAL] == AsoK.L_PLAYING ? AsoK.OUT_PLAYING : AsoK.OUT_PAUSED;
        }

        private static void Select(object[] bag, int backend)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            if (backend != bagI[AsoK.I_ACTIVE_BACKEND]) AsoSync.SwapSeekLead(bag);
            bagI[AsoK.I_ACTIVE_BACKEND] = backend;
            AsoKernel.Emit(bag, AsoK.CMD_BACKEND_SELECT, backend, 0, 0, 0.0, null);
        }

        private static void RequestSlot(object[] bag, int priority, bool isRetry)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int flags = isRetry ? AsoK.LOAD_IS_RETRY : 0;
            SetLocal(bag, AsoK.L_WAIT_SLOT);
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.SLOT_BUDGET))
            {
                OnSlotGranted(bag, bagI[AsoK.I_ACTIVE_BACKEND]);
                return;
            }
#endif
            bagI[AsoK.I_WAIT_PRIO] = priority;
            bagI[AsoK.I_WAIT_FLAGS] = flags;
            AsoKernel.Emit(bag, AsoK.CMD_LOAD_REQUEST, priority, flags, bagI[AsoK.I_ACTIVE_BACKEND], 0.0, null);
        }

        // The retry plan counts from this URL and backend.
        private static void Pick(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int slot = PairSlot(bag);
            string text = UrlText(bag, slot);
            int backend = PickBackend(bag, text);
            bagI[AsoK.I_PICKED_VARIANT] = PickVariant(bag, backend);
            if (bagI[AsoK.I_PICKED_VARIANT] > 0)
            {
                slot = AsoK.U_VARIANT;
                text = UrlText(bag, slot);
                int[] rules = (int[])((object[])bag[AsoK.BAG_CONTENT])[AsoK.CT_VARIANT_RULE];
                // A rule that names a backend was matched against the one picked above.
                if ((rules[bagI[AsoK.I_PICKED_VARIANT] - 1] & AsoRemap.VR_BACKEND_MASK) == 0) backend = PickBackend(bag, text);
            }
            bagI[AsoK.I_PICKED_URL_SLOT] = slot;
            bagI[AsoK.I_PICKED_BACKEND] = backend;
            bagI[AsoK.I_RETRY_URL_SLOT] = slot;
            bagI[AsoK.I_RETRY_BACKEND] = backend;
            bagI[AsoK.I_URL_HASH] = AsoUrl.Hash(text);
        }

        private static int PairSlot(object[] bag)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            return AsoRemap.PickUrl(bagI[AsoK.I_URL_CHOICE], bagI[AsoK.I_PLATFORM], UrlText(bag, AsoK.U_ALT).Length > 0) == 1 ? AsoK.U_ALT : AsoK.U_MAIN;
        }

        private static int PickBackend(object[] bag, string text)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int[] cfgI = (int[])bag[AsoK.BAG_CFG_I];
            int flags = bagI[AsoK.I_FLAGS];
            int backend = AsoUrl.PickBackend(text, (flags & AsoK.F_LIVE_HINT) != 0 ? AsoK.EF_LIVE : 0,
                (flags & AsoK.F_BACKEND_HINT_MASK) >> AsoK.F_BACKEND_HINT_SHIFT, bagI[AsoK.I_LOCAL_BACKEND],
                cfgI[AsoK.CI_DEFAULT_BACKEND], cfgI[AsoK.CI_PREFER_UNITY_FILES] != 0, bagI[AsoK.I_IN_EDITOR] != 0);
            if (backend != AsoK.BACKEND_UNITY && backend != AsoK.BACKEND_SIM) backend = AsoK.BACKEND_AVPRO;
            if (!CanPlay(bag, backend, text) && CanPlay(bag, Other(backend), text)) backend = Other(backend);
            return backend;
        }

        // The variant index plus 1, or 0 without a match or when the viewer chose the main or alternate URL.
        private static int PickVariant(object[] bag, int backend)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            object[] content = (object[])bag[AsoK.BAG_CONTENT];
            int list = bagI[AsoK.I_LIST_INDEX];
            int track = bagI[AsoK.I_TRACK_INDEX];
            if (content == null || content.Length <= AsoK.CT_VARIANT_RULE || bagI[AsoK.I_URL_CHOICE] != AsoK.URL_AUTO) return 0;
            if (list < 0 || track < 0 || bagI[AsoK.I_ENTRY_ID] != AsoQueue.PlaylistEntryId(list, track)) return 0;
            int[] lists = (int[])content[AsoK.CT_LIST_START];
            int[] starts = (int[])content[AsoK.CT_VARIANT_START];
            VRCUrl[] urls = (VRCUrl[])content[AsoK.CT_VARIANT_URL];
            if (lists == null || starts == null || urls == null || list >= lists.Length) return 0;
            int at = lists[list] + track;
            if (at + 1 >= starts.Length) return 0;
            int limit = bagI[AsoK.I_VARIANT_RES] > 0 ? bagI[AsoK.I_VARIANT_RES] : bagI[AsoK.I_DEFAULT_RES];
            bool lowLatency = bagI[AsoK.I_VARIANT_LOWLAT] != 0 || bagI[AsoK.I_DEFAULT_LOWLAT] != 0;
            int variant = AsoRemap.PickVariant((int[])content[AsoK.CT_VARIANT_RULE], starts[at], starts[at + 1], bagI[AsoK.I_PLATFORM],
                backend, limit, lowLatency);
            return variant >= 0 && variant < urls.Length && urls[variant] != null && Known(urls[variant].Get()).Length > 0 ? variant + 1 : 0;
        }

        // What the kernel can know of AsoBackend._CanPlay. The Unity player cannot play streams.
        private static bool CanPlay(object[] bag, int backend, string text)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            int mask = bagI[AsoK.I_BACKEND_MASK];
            if (mask == 0) mask = (1 << AsoK.BACKEND_UNITY) | (1 << AsoK.BACKEND_AVPRO);
            if (backend < AsoK.BACKEND_UNITY || backend > AsoK.BACKEND_SIM || (mask & (1 << backend)) == 0) return false;
            if (backend == AsoK.BACKEND_AVPRO) return bagI[AsoK.I_IN_EDITOR] == 0;
            if (backend == AsoK.BACKEND_UNITY)
            {
                return (bagI[AsoK.I_FLAGS] & AsoK.F_LIVE_HINT) == 0 && !AsoUrl.IsLiveScheme(text) && !IsManifest(text);
            }
            return true;
        }

        private static bool AnyCanPlay(object[] bag, string text)
        {
            return CanPlay(bag, AsoK.BACKEND_UNITY, text) || CanPlay(bag, AsoK.BACKEND_AVPRO, text) || CanPlay(bag, AsoK.BACKEND_SIM, text);
        }

        private static int Other(int backend)
        {
            return backend == AsoK.BACKEND_UNITY ? AsoK.BACKEND_AVPRO : AsoK.BACKEND_UNITY;
        }

        private static bool IsManifest(string text)
        {
            return AsoUrl.PathEndsWith(text, ".m3u8") || AsoUrl.PathEndsWith(text, ".mpd");
        }

        // A manifest may be live until a finite duration is known.
        private static bool MaybeLive(object[] bag, string text)
        {
            double[] bagD = (double[])bag[AsoK.BAG_D];
            return IsManifest(text) && !(bagD[AsoK.D_DURATION] > 0.0) && !(bagD[AsoK.D_LOCAL_DURATION] > 0.0);
        }

        public static bool MainMaybeLive(object[] bag)
        {
            return MaybeLive(bag, UrlText(bag, AsoK.U_MAIN));
        }

        // slot is a U_* slot, the argument of CMD_BACKEND_LOAD.
        public static VRCUrl Url(object[] bag, int slot)
        {
            if (slot != AsoK.U_VARIANT) return ((VRCUrl[])bag[AsoK.BAG_U])[slot];
            int variant = ((int[])bag[AsoK.BAG_I])[AsoK.I_PICKED_VARIANT];
            return variant > 0 ? ((VRCUrl[])((object[])bag[AsoK.BAG_CONTENT])[AsoK.CT_VARIANT_URL])[variant - 1] : VRCUrl.Empty;
        }

        private static string UrlText(object[] bag, int slot)
        {
            VRCUrl url = Url(bag, slot);
            if (url == null) return "";
            return Known(url.Get());
        }

        private static string Known(string text)
        {
            return text == null ? "" : text;
        }

        private static bool Holds(int local)
        {
            return local == AsoK.L_HOLD || local == AsoK.L_PLAYING || local == AsoK.L_ENDED;
        }

        private static int NextSerial(int serial)
        {
            // 0 is the serial of a disarmed backend.
            return serial == int.MaxValue ? 1 : serial + 1;
        }

        private static double Cfg(object[] bag, int index)
        {
            return ((double[])bag[AsoK.BAG_CFG_D])[index];
        }
    }
}
