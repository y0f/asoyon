// asoyon by y0f (jonathan)
using System;
using VRC.SDKBase;

namespace Asoyon.Core
{
    public static class AsoSync
    {
        private const double LOCAL_END_MARGIN = 0.25;
        private const double HOLD_SLACK = 0.05;
        private const double STALL_EPS = 0.01;
        private const double OFFSET_MAX = 5.0;
        private const double SPEED_DEBOUNCE = 1.0;
        private const double SHORT_FILE_MARGIN = 1.0;
        private const double WRAP_EARLY = 0.1;

        public static double Elapsed(object[] bag)
        {
            double[] bd = BD(bag);
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.WRAP_DELTA)) return bd[AsoK.D_NOW_SERVER] - bd[AsoK.D_ANCHOR_SERVER] - bd[AsoK.D_START_DELAY];
#endif
            return AsoTime.Delta(bd[AsoK.D_NOW_SERVER], bd[AsoK.D_ANCHOR_SERVER]) - bd[AsoK.D_START_DELAY];
        }

        public static bool Moving(object[] bag)
        {
            return !Paused(bag) && Active(BI(bag)[AsoK.I_PHASE]) && Elapsed(bag) > 0.0;
        }

        public static double RawPosition(object[] bag)
        {
            double[] bd = BD(bag);
            double p = bd[AsoK.D_ANCHOR_MEDIA];
            if (Moving(bag)) p += Elapsed(bag) * bd[AsoK.D_SPEED];
            return p;
        }

        public static double LoopLength(object[] bag)
        {
            double[] bd = BD(bag);
            double a = bd[AsoK.D_AB_START];
            double b = bd[AsoK.D_AB_END];
            if (b > a) return b - a;
            double duration = bd[AsoK.D_DURATION];
            return Repeat(bag) == AsoK.REPEAT_ONE && duration > 0.0 ? duration : 0.0;
        }

        public static bool Looping(object[] bag)
        {
            double[] bd = BD(bag);
            return bd[AsoK.D_AB_END] > bd[AsoK.D_AB_START] || Repeat(bag) == AsoK.REPEAT_ONE;
        }

        public static bool NativeLoop(object[] bag)
        {
            double[] bd = BD(bag);
            return Repeat(bag) == AsoK.REPEAT_ONE && bd[AsoK.D_AB_END] <= bd[AsoK.D_AB_START];
        }

        public static double LoopStart(object[] bag)
        {
            double[] bd = BD(bag);
            return bd[AsoK.D_AB_END] > bd[AsoK.D_AB_START] ? bd[AsoK.D_AB_START] : 0.0;
        }

        public static double LoopEnd(object[] bag)
        {
            double[] bd = BD(bag);
            if (bd[AsoK.D_AB_END] > bd[AsoK.D_AB_START]) return bd[AsoK.D_AB_END];
            return bd[AsoK.D_DURATION] > 0.0 ? bd[AsoK.D_DURATION] : 0.0;
        }

        public static double Fold(object[] bag, double p)
        {
            double[] bd = BD(bag);
            double a = bd[AsoK.D_AB_START];
            double b = bd[AsoK.D_AB_END];
            double duration = bd[AsoK.D_DURATION];
            if (b > a) return p >= b ? a + Mod(p - a, b - a) : Math.Max(p, 0.0);
            if (duration > 0.0)
            {
                if (Repeat(bag) == AsoK.REPEAT_ONE) return p >= duration ? Mod(p, duration) : Math.Max(p, 0.0);
                return Clamp(p, 0.0, duration);
            }
            return Math.Max(p, 0.0);
        }

        public static double SharedTarget(object[] bag)
        {
            return Fold(bag, RawPosition(bag));
        }

        public static double LocalTarget(object[] bag)
        {
            return ClampLocal(bag, Folded(bag));
        }

        private static double Folded(object[] bag)
        {
            return Fold(bag, RawPosition(bag) + BD(bag)[AsoK.D_USER_OFFSET]);
        }

        public static double LocalDelay(object[] bag)
        {
            if (Paused(bag)) return double.PositiveInfinity;
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.DEADLINE_START)) if ((BI(bag)[AsoK.I_FLAGS] & AsoK.F_START_PENDING) != 0) return double.PositiveInfinity;
#endif
            return Math.Max(-Elapsed(bag), -(RawPosition(bag) + BD(bag)[AsoK.D_USER_OFFSET]) / Speed(bag));
        }

        public static double Err(object[] bag, double pos, double target)
        {
            double e = pos - target;
            double length = LoopLength(bag);
            // Before A nothing wraps: a distance of whole loop lengths is a real distance there.
            double a = LoopStart(bag);
            return length > 0.0 && pos >= a && target >= a ? e - length * Math.Round(e / length) : e;
        }

        public static bool PastLocalEnd(object[] bag)
        {
            double[] bd = BD(bag);
            double localDuration = bd[AsoK.D_LOCAL_DURATION];
            return localDuration > 0.0
                && Fold(bag, RawPosition(bag) + bd[AsoK.D_USER_OFFSET]) >= localDuration - Cfg(bag, AsoK.CD_END_EPS);
        }

        public static double Pos(object[] bag)
        {
            int local = BI(bag)[AsoK.I_LOCAL];
            if (!Backed(local)) return AsoK.UNKNOWN_POS;
            double[] bd = BD(bag);
            double now = bd[AsoK.D_NOW_LOCAL];
            if (now < bd[AsoK.D_SEEK_SETTLE_UNTIL])
            {
                double p = bd[AsoK.D_SEEK_TARGET];
                if (local == AsoK.L_PLAYING) p += (now - bd[AsoK.D_SEEK_ISSUED_AT]) * bd[AsoK.D_SPEED];
                return p;
            }
            double sample = bd[AsoK.D_SAMPLE_POS];
            return AsoNum.IsFinite(sample) ? sample : AsoK.UNKNOWN_POS;
        }


        public static void ApplyCore(object[] bag, bool forced, bool hard)
        {
            EnsureInit(bag);
            int[] bi = BI(bag);
            double[] bd = BD(bag);
            // Both targets are taken back to the moment the new anchor was written. Compared now they differ by the time the core
            // travelled times the change of speed, which is no move of the anchor and passes APPLY_EPS after 0.2 s (I16a).
            double since = Elapsed(bag);
            if (!(since > 0.0)) since = 0.0;
            double rate = Moving(bag) ? Speed(bag) : 0.0;
            // The time is added to the other side instead: a position before A is not on the loop for Err.
            // Not clamped to this client's file: in a file that repeats as a whole the margin at the end would read as a move of the anchor.
            double target = Folded(bag);
            double moved = Math.Abs(Err(bag, target + since * bd[AsoK.D_PREV_RATE], bd[AsoK.D_PREV_TARGET] + since * rate));
            // An anchor that did move, long ago or by whole passes of a loop, may still ask for the position this client is at.
            moved = Math.Min(moved, Math.Abs(Err(bag, target, bd[AsoK.D_PREV_TARGET])));
            bool follows = Paused(bag) == (bi[AsoK.I_PREV_PAUSED] != 0) && moved <= Cfg(bag, AsoK.CD_APPLY_EPS);
            ApplyLocal(bag, forced, hard, follows);
            RaiseChanges(bag, follows);
        }

        private static void ApplyLocal(object[] bag, bool forced, bool hard, bool follows)
        {
            int[] bi = BI(bag);
            double[] bd = BD(bag);
            int mediaId = bi[AsoK.I_MEDIA_ID];
            bool wantLoad = mediaId != 0 && Active(bi[AsoK.I_PHASE]);
            // The authority starts the successor in the step in which the media ended, so the phase never shows the end.
            bool playedOut = bi[AsoK.I_LOCAL] == AsoK.L_ENDED && bi[AsoK.I_FOLLOW_SHARED] != 0 && Active(bi[AsoK.I_SEEN_PHASE])
                && !SeenLoop(bag);

            if (AsoLoad.SourceChanged(bag)
#if !COMPILER_UDONSHARP
                && !(Backed(bi[AsoK.I_LOCAL]) && AsoMut.Off(bag, AsoMut.SOURCE_IDENTITY))
#endif
                )
            {
                bool switched = Backed(bi[AsoK.I_LOCAL]) && AsoLoad.OnlyBackendChanged(bag);
                AsoLoad.StartSwitch(bag, switched ? bi[AsoK.I_ACTIVE_BACKEND] : 0, 0);
                AsoLoad.InvalidateLoad(bag);
                AsoKernel.CancelTimer(bag, AsoK.T_HOLD);
                AsoKernel.CancelTimer(bag, AsoK.T_WRAP);
                AsoKernel.CancelTimer(bag, AsoK.T_RETRY);
                AsoKernel.CancelTimer(bag, AsoK.T_SPEED);
                ResetMedia(bag);
                bd[AsoK.D_BUFFER_SINCE] = AsoK.NO_TIME;
                bd[AsoK.D_HEALTHY_SINCE] = AsoK.NO_TIME;
                bd[AsoK.D_LOCAL_DURATION] = 0.0;
                bd[AsoK.D_SEEK_SETTLE_UNTIL] = 0.0;
                bd[AsoK.D_SEEK_COOLDOWN_UNTIL] = 0.0;
                bi[AsoK.I_LANDING_CHECK_PENDING] = 0;
                AsoLoad.ClearReport(bag);
                bi[AsoK.I_LOCAL_PAUSED] = 0;
                bi[AsoK.I_LOCAL_LIVE] = 0;
                bi[AsoK.I_LIVE_PAUSED] = 0;
                bi[AsoK.I_SPEED_RELOAD_PENDING] = 0;
                RememberSource(bag);
                bi[AsoK.I_APPLIED_MEDIA_ID] = mediaId;
                SetLocal(bag, AsoK.L_NONE);
                if (playedOut) Raise(bag, AsoK.RAISE_END, 0, 0, 0.0);
                Raise(bag, AsoK.RAISE_MEDIA_CHANGED, mediaId, 0, 0.0);
                if (mediaId == 0)
                {
                    Output(bag, AsoK.OUT_STANDBY);
                    return;
                }
            }
            else if (mediaId != bi[AsoK.I_APPLIED_MEDIA_ID])
            {
                bi[AsoK.I_APPLIED_MEDIA_ID] = mediaId;
                if (bi[AsoK.I_LOAD_MEDIA_ID] != 0) bi[AsoK.I_LOAD_MEDIA_ID] = mediaId;
                ResetMedia(bag);
                if (bi[AsoK.I_LOCAL] == AsoK.L_STOPPED) SetLocal(bag, AsoK.L_NONE);
                AsoLoad.RekeyReport(bag);
                forced = true;
                if (playedOut) Raise(bag, AsoK.RAISE_END, 0, 0, 0.0);
                Raise(bag, AsoK.RAISE_MEDIA_CHANGED, mediaId, 0, 0.0);
            }

            if (bi[AsoK.I_RELOAD_SEQ] != bi[AsoK.I_APPLIED_RELOAD_SEQ])
            {
                bi[AsoK.I_APPLIED_RELOAD_SEQ] = bi[AsoK.I_RELOAD_SEQ];
                AsoLoad.RearmRetry(bag);
                if (bi[AsoK.I_LOCAL] == AsoK.L_STOPPED)
                {
                    SetLocal(bag, AsoK.L_NONE);
                    // The authority may have forgotten the failure: a client that fails at once again has to say so, and one that loads
                    // nothing, because the media ended before the re-arm came here, repeats what it knows (I24).
                    if (wantLoad) AsoLoad.ClearReport(bag);
                    else AsoLoad.SendReport(bag);
                }
            }
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.STOPPED_LATCH)) if (bi[AsoK.I_LOCAL] == AsoK.L_STOPPED) SetLocal(bag, AsoK.L_NONE);
#endif

            int local = bi[AsoK.I_LOCAL];
            if (wantLoad && local == AsoK.L_NONE)
            {
                AsoLoad.BeginLoad(bag);
                return;
            }
            if (!wantLoad && (local == AsoK.L_WAIT_SLOT || local == AsoK.L_RETRY_WAIT))
            {
                Emit(bag, AsoK.CMD_LOAD_CANCEL, bi[AsoK.I_ACTIVE_BACKEND], 0, 0.0);
                AsoKernel.CancelTimer(bag, AsoK.T_RETRY);
                SetLocal(bag, AsoK.L_NONE);
                local = AsoK.L_NONE;
            }
            // Nothing is loaded and nothing is wanted: without this the screen keeps the loading state of a load that was cancelled.
            if (!wantLoad && local == AsoK.L_NONE && bi[AsoK.I_OUT_STATE] != AsoK.OUT_STANDBY) Output(bag, AsoK.OUT_STANDBY);

            ApplyBackendParams(bag);
            if (!Backed(local)) return;
            bool sameSeq = bi[AsoK.I_DISC_SEQ] == bi[AsoK.I_APPLIED_DISC_SEQ];
            if (sameSeq && !forced) return;
            double eps = Cfg(bag, AsoK.CD_APPLY_EPS);
            if ((sameSeq || follows) && !hard)
            {
                eps = Math.Max(eps, Tol(bag));
                // The tolerance is that of the target the client was following: the rewritten anchor reads later by the time the core
                // travelled times the change of speed, and a client that was inside its tolerance does not seek for that (I16a).
                if (!sameSeq) eps += Math.Abs(Err(bag, Folded(bag), bd[AsoK.D_PREV_TARGET]));
            }
#if !COMPILER_UDONSHARP
            if (!AsoMut.Off(bag, AsoMut.APPLY_DISCONTINUITY))
#endif
            ApplyDiscontinuity(bag, eps, false);
        }

        public static void ApplyBackendParams(object[] bag)
        {
            int[] bi = BI(bag);
            double[] bd = BD(bag);
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.BACKEND_PARAMS)) return;
#endif
            bool live = AsoLoad.LocalLive(bag);
            double speed = live ? 1.0 : Speed(bag);
            Emit(bag, AsoK.CMD_BACKEND_SPEED, 0, 0, speed);
            Emit(bag, AsoK.CMD_BACKEND_LOOP, NativeLoop(bag) && !live ? 1 : 0, 0, 0.0);
            if (Backed(bi[AsoK.I_LOCAL])
                && (bi[AsoK.I_SAMPLE_FLAGS] & AsoK.SAMPLE_SPEED_FIXED) != 0
                && speed != bd[AsoK.D_LOADED_SPEED]
                && bi[AsoK.I_SPEED_RELOAD_PENDING] == 0)
            {
                bi[AsoK.I_SPEED_RELOAD_PENDING] = 1;
                AsoKernel.ArmTimer(bag, AsoK.T_SPEED, SPEED_DEBOUNCE);
            }
        }

        public static void ApplyDiscontinuity(object[] bag, double eps, bool fromReady)
        {
            EnsureInit(bag);
            int[] bi = BI(bag);
            double[] bd = BD(bag);
            if (!Backed(bi[AsoK.I_LOCAL])) return;

            bi[AsoK.I_APPLIED_DISC_SEQ] = bi[AsoK.I_DISC_SEQ];
            bi[AsoK.I_OUT_TICKS] = 0;
            bi[AsoK.I_MISS_COUNT] = 0;
            bi[AsoK.I_DRIFT_SEEKS] = 0;
            bi[AsoK.I_SYNC_GAVE_UP] = 0;
            AsoKernel.CancelTimer(bag, AsoK.T_HOLD);
            AsoKernel.CancelTimer(bag, AsoK.T_WRAP);
            bool live = AsoLoad.LocalLive(bag);
            bi[AsoK.I_LOCAL_LIVE] = live ? 1 : 0;
            bool paused = Paused(bag);

            if (bi[AsoK.I_FOLLOW_SHARED] == 0)
            {
                bool localPaused = bi[AsoK.I_LOCAL_PAUSED] != 0;
                if (fromReady || (bi[AsoK.I_LOCAL] == AsoK.L_HOLD && !localPaused))
                {
                    if (localPaused) Hold(bag);
                    else Play(bag);
                }
                PrivateReport(bag);
                return;
            }
            if (!Active(bi[AsoK.I_PHASE]))
            {
                Emit(bag, AsoK.CMD_BACKEND_PAUSE, 0, 0, 0.0);
                SetLocal(bag, AsoK.L_ENDED);
                return;
            }
            bool lost = bi[AsoK.I_LOCAL] == AsoK.L_ENDED && bi[AsoK.I_LOAD_MEDIA_ID] == 0;
            if (lost && (live || paused || Looping(bag) || !AtOwnEnd(bag)))
            {
                AsoLoad.Reload(bag, AsoK.PRIO_ACTIVE);
                return;
            }
            if (live)
            {
                if (paused)
                {
                    Hold(bag);
                    bi[AsoK.I_LIVE_PAUSED] = 1;
                    ReportReady(bag);
                    return;
                }
                if (bi[AsoK.I_LIVE_PAUSED] != 0)
                {
                    bi[AsoK.I_LIVE_PAUSED] = 0;
                    AsoLoad.Reload(bag, AsoK.PRIO_ACTIVE);
                    return;
                }
                Play(bag);
                ReportReady(bag);
                return;
            }
            if (Looping(bag) && PastLocalEnd(bag)
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.LOOP_RESTART)
#endif
                )
            {
                double wait = paused ? 0.0 : LocalDelay(bag);
                if (paused) Hold(bag);
                else if (wait > 0.0)
                {
                    // The start is still ahead: the loop is rejoined when it comes, and nothing plays before it (I7).
                    Hold(bag);
                    Arm(bag, AsoK.T_HOLD, wait);
                }
                else LoopRestart(bag, bi[AsoK.I_LOCAL] == AsoK.L_ENDED);
                ReportReady(bag);
                return;
            }
            double offset = bd[AsoK.D_USER_OFFSET];
            // Repeat one without a shared duration has no shared loop: every client loops its own file, is paused where it is and
            // is not sought. The anchor is not folded then and would send it to the end of its file.
            bool free = NativeLoop(bag) && !(bd[AsoK.D_DURATION] > 0.0);
            if (paused)
            {
                Emit(bag, AsoK.CMD_BACKEND_PAUSE, 0, 0, 0.0);
                if (!free) SeekIfFar(bag, ClampLocal(bag, Fold(bag, bd[AsoK.D_ANCHOR_MEDIA] + offset)), eps, 0.0);
                SetLocal(bag, AsoK.L_HOLD);
                ReportReady(bag);
                return;
            }
            if (!Looping(bag) && AtOwnEnd(bag))
            {
                Emit(bag, AsoK.CMD_BACKEND_PAUSE, 0, 0, 0.0);
                SetLocal(bag, AsoK.L_ENDED);
                bd[AsoK.D_ENDED_AT] = bd[AsoK.D_NOW_LOCAL];
                AsoLoad.SetReport(bag, AsoK.REP_ENDED, AsoLoad.DurationReport(bag));
                return;
            }
            double delay = LocalDelay(bag);
            if (delay > 0.0)
            {
                Emit(bag, AsoK.CMD_BACKEND_PAUSE, 0, 0, 0.0);
                if (!free) SeekIfFar(bag, LocalTarget(bag), eps, 0.0);
                SetLocal(bag, AsoK.L_HOLD);
                Arm(bag, AsoK.T_HOLD, delay);
            }
            else
            {
                if (!free) SeekIfFar(bag, LocalTarget(bag), eps, bd[AsoK.D_SEEK_LEAD] * Speed(bag));
                Play(bag);
                ArmLoopWrap(bag);
            }
            ReportReady(bag);
        }

        private static bool AtOwnEnd(object[] bag)
        {
            double[] bd = BD(bag);
            double localDuration = bd[AsoK.D_LOCAL_DURATION];
            return localDuration > 0.0 && RawPosition(bag) + bd[AsoK.D_USER_OFFSET] >= localDuration - Cfg(bag, AsoK.CD_END_EPS);
        }

        public static void Seek(object[] bag, double p)
        {
            if (!AsoNum.IsFinite(p)) return;
            if (p < 0.0) p = 0.0;
            int[] bi = BI(bag);
            double[] bd = BD(bag);
            double now = bd[AsoK.D_NOW_LOCAL];
            Emit(bag, AsoK.CMD_BACKEND_SEEK, 0, 0, p);
            bd[AsoK.D_SEEK_TARGET] = p;
            bd[AsoK.D_SEEK_ISSUED_AT] = now;
            bd[AsoK.D_SEEK_SETTLE_UNTIL] = now + Cfg(bag, AsoK.CD_SEEK_SETTLE);
            bd[AsoK.D_SEEK_COOLDOWN_UNTIL] = now + Cfg(bag, AsoK.CD_SEEK_COOLDOWN);
            bi[AsoK.I_LANDING_CHECK_PENDING] = 1;
        }

        public static void SeekIfFar(object[] bag, double target, double eps, double lead)
        {
            double pos = Pos(bag);
            double[] bd = BD(bag);
            if (pos == AsoK.UNKNOWN_POS || Unwrapped(bag, pos, target) || (Math.Abs(Err(bag, pos, target)) > eps && !Settling(bag, target + lead, eps))
#if !COMPILER_UDONSHARP
                || AsoMut.Off(bag, AsoMut.SEEK_TARGET_TEST)
#endif
                ) Seek(bag, target + lead);
        }

        // Until a seek has settled, its destination stands for the position, and that is ahead of the target by the lead it was given.
        private static bool Settling(object[] bag, double to, double eps)
        {
            double[] bd = BD(bag);
            double pos = Pos(bag);
            return bd[AsoK.D_NOW_LOCAL] < bd[AsoK.D_SEEK_SETTLE_UNTIL] && !Unwrapped(bag, pos, to) && Math.Abs(Err(bag, pos, to)) <= eps;
        }

        // No decoder wraps at B by itself. One that stands just before B while the target has wrapped is close to it on the loop, but it
        // would play on past B for a whole pass: the timer of this wrap is cancelled by the discontinuity that asks.
        private static bool Unwrapped(object[] bag, double pos, double target)
        {
            double[] bd = BD(bag);
            return bd[AsoK.D_AB_END] > bd[AsoK.D_AB_START] && pos - target > 0.5 * LoopLength(bag);
        }

        public static void OnHoldTimer(object[] bag)
        {
            int[] bi = BI(bag);
            if (bi[AsoK.I_LOCAL] != AsoK.L_HOLD || Paused(bag) || bi[AsoK.I_FOLLOW_SHARED] == 0 || AsoLoad.LocalLive(bag)) return;
            double delay = LocalDelay(bag);
            if (delay > HOLD_SLACK)
            {
                Arm(bag, AsoK.T_HOLD, delay);
                return;
            }
            if (Looping(bag) && PastLocalEnd(bag))
            {
                LoopRestart(bag, false);
                return;
            }
            Play(bag);
            ArmLoopWrap(bag);
        }


        public static void OnWrapTimer(object[] bag)
        {
            int[] bi = BI(bag);
            double[] bd = BD(bag);
            if (!Looping(bag) || Paused(bag) || bi[AsoK.I_FOLLOW_SHARED] == 0) return;
            if (AsoLoad.LocalLive(bag))
            {
                // This timer is spent, and no tick may have seen the stream yet: noted here, its end places the client again and arms the next.
                if (bi[AsoK.I_LOCAL] == AsoK.L_PLAYING) AsoLoad.LiveCheck(bag);
                return;
            }
            // A start that this same step moved ahead: the core is applied after the timer has run, and that takes the client to it (I16c).
            if (LocalDelay(bag) > 0.0) return;
            if (bi[AsoK.I_LOCAL] == AsoK.L_ENDED
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.WRAP_WATCHDOG)
#endif
                )
            {
                LoopRestart(bag, true);
                return;
            }
            double a = bd[AsoK.D_AB_START];
            double b = bd[AsoK.D_AB_END];
            if (bi[AsoK.I_LOCAL] != AsoK.L_PLAYING || b <= a) return;
            double speed = Speed(bag);
            double wrapMin = Cfg(bag, AsoK.CD_WRAP_MIN);
            if (PastLocalEnd(bag) && (b - Fold(bag, RawPosition(bag) + bd[AsoK.D_USER_OFFSET])) / speed > wrapMin) return;
            // Tested before the clamp to this client's file: a target held back from the end of the file never reads as "about to wrap".
            double t = Fold(bag, RawPosition(bag) + bd[AsoK.D_USER_OFFSET]);
            double wait = (b - t) / speed;
            // A wrap taken early is still followed by the shared one a full pass later: the time that was left counts, or every pass fires earlier.
            bool early = b - t < WRAP_EARLY * speed;
            if (early)
            {
                t = a;
                wait += (b - a) / speed;
            }
            // A timer that comes at another moment than the wrap (the watchdog ran it late, or the local clock stood still while the
            // client slept) may find the decoder where it belongs: that is no wrap and costs no seek (I16c). At a wrap the decoder
            // stands a whole range from the target.
            double pos = Pos(bag);
            double near = Math.Min(Tol(bag), 0.5 * (b - a));
            double to = ClampLocal(bag, t) + bd[AsoK.D_SEEK_LEAD] * speed;
            if (early || pos == AsoK.UNKNOWN_POS || (Math.Abs(pos - ClampLocal(bag, t)) > near && !Settling(bag, to, near))
#if !COMPILER_UDONSHARP
                || AsoMut.Off(bag, AsoMut.WRAP_FROM_TARGET)
#endif
                )
            {
                LogSeek(bag, AsoK.SEEK_WRAP, pos == AsoK.UNKNOWN_POS ? 0.0 : pos - ClampLocal(bag, t));
                Seek(bag, to);
                bi[AsoK.I_LANDING_CHECK_PENDING] = 0;
            }
            // A decoder that reached the end of its file and whose end event was lost stands still, and every wrap seek would look
            // like progress to the stall test: the wrap starts it again (I20).
            Emit(bag, AsoK.CMD_BACKEND_PLAY, 0, 0, 0.0);
            Arm(bag, AsoK.T_WRAP, Math.Max(wait, wrapMin));
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.WRAP_FROM_TARGET)) Arm(bag, AsoK.T_WRAP, Math.Max((b - bd[AsoK.D_SAMPLE_POS]) / speed, wrapMin));
#endif
        }

        private static void LogSeek(object[] bag, int cause, double err)
        {
            if (!AsoNum.IsFinite(err)) return;
            AsoKernel.Emit(bag, AsoK.CMD_LOG, AsoK.LOG_INFO, AsoK.LC_SYNC_SEEK, cause, err, null);
        }

        public static void ArmLoopWrap(object[] bag)
        {
            double[] bd = BD(bag);
            double b = bd[AsoK.D_AB_END];
            if (b <= bd[AsoK.D_AB_START]) return;
            double t = Fold(bag, RawPosition(bag) + bd[AsoK.D_USER_OFFSET]);
            Arm(bag, AsoK.T_WRAP, Math.Max((b - t) / Speed(bag), Cfg(bag, AsoK.CD_WRAP_MIN)));
        }

        public static void LoopRestart(object[] bag, bool atEnd)
        {
            int[] bi = BI(bag);
            double[] bd = BD(bag);
            double a = LoopStart(bag);
            double b = LoopEnd(bag);
            // A viewer who watches privately goes round the file on their own.
            if (b <= a || bi[AsoK.I_FOLLOW_SHARED] == 0)
            {
                if (atEnd) Seek(bag, 0.0);
                Play(bag);
                return;
            }
            double speed = Speed(bag);
            double wrapMin = Cfg(bag, AsoK.CD_WRAP_MIN);
            double t = Fold(bag, RawPosition(bag) + bd[AsoK.D_USER_OFFSET]);
            double remaining = (b - t) / speed;
            // A decoder that ended ahead of the shared clock but inside its tolerance is where it should be:
            // a seek back to the last moments of the file would only end again. Half the range bounds it: a wider tolerance holds at A as
            // well, and the client would park again on every pass (I18).
            double end = bd[AsoK.D_LOCAL_DURATION] > 0.0 ? bd[AsoK.D_LOCAL_DURATION] : b;
            if (PastLocalEnd(bag) || (atEnd && t >= end - Math.Min(Tol(bag), 0.5 * (b - a))))
            {
                if (remaining > wrapMin)
                {
                    Emit(bag, AsoK.CMD_BACKEND_PAUSE, 0, 0, 0.0);
                    SetLocal(bag, AsoK.L_ENDED);
                    Arm(bag, AsoK.T_WRAP, remaining);
                    return;
                }
                t = a;
                remaining += (b - a) / speed;
            }
            // The wrap timer may have taken this wrap a moment ago, early, and a discontinuity of the same step comes here while the
            // shared position still lies at the end: the seek that would be issued is the one that is settling (I16c).
            double to = ClampLocal(bag, t) + bd[AsoK.D_SEEK_LEAD] * speed;
            bool taken = !atEnd && bd[AsoK.D_NOW_LOCAL] < bd[AsoK.D_SEEK_SETTLE_UNTIL] && Math.Abs(bd[AsoK.D_SEEK_TARGET] - to) < HOLD_SLACK;
            if (!taken)
            {
                double pos = Pos(bag);
                if (bd[AsoK.D_AB_END] > bd[AsoK.D_AB_START]) LogSeek(bag, AsoK.SEEK_WRAP, pos == AsoK.UNKNOWN_POS ? 0.0 : pos - ClampLocal(bag, t));
                Seek(bag, to);
                bi[AsoK.I_LANDING_CHECK_PENDING] = 0;
            }
            Play(bag);
            if (bd[AsoK.D_AB_END] > bd[AsoK.D_AB_START]) Arm(bag, AsoK.T_WRAP, Math.Max(remaining, wrapMin));
        }


        public static void LocalPlayback(object[] bag)
        {
            EnsureInit(bag);
            int[] bi = BI(bag);
            double[] bd = BD(bag);
            double now = bd[AsoK.D_NOW_LOCAL];
            int local = bi[AsoK.I_LOCAL];
            bool follow = bi[AsoK.I_FOLLOW_SHARED] != 0;

            if (local == AsoK.L_LOADING && now - bd[AsoK.D_LOAD_ISSUED_AT] > Cfg(bag, AsoK.CD_LOAD_TIMEOUT))
            {
                AsoLoad.Fail(bag, AsoK.FAIL_TIMEOUT);
                return;
            }
            if (local == AsoK.L_ENDED && follow && AsoLoad.LocalLive(bag) && (bi[AsoK.I_FLAGS] & AsoK.F_LIVE_HINT) == 0
                && Active(bi[AsoK.I_PHASE]) && now - bd[AsoK.D_ENDED_AT] > Cfg(bag, AsoK.CD_END_WAIT))
            {
                AsoLoad.Fail(bag, AsoK.FAIL_STREAM_END);
                return;
            }
            if (!follow && Backed(local)) PrivateReport(bag);
            // LiveCheck below sees a playing client only. One that stands at its end, or in a hold, because the media was a stream for it
            // is placed again when the shared duration says it is a file after all, or it stays where it is for good (I18).
            if (follow && (local == AsoK.L_ENDED || local == AsoK.L_HOLD) && bi[AsoK.I_LOCAL_LIVE] != 0 && !AsoLoad.LocalLive(bag))
            {
                ApplyDiscontinuity(bag, Cfg(bag, AsoK.CD_APPLY_EPS), false);
                return;
            }
            if (local == AsoK.L_HOLD)
            {
                Healthy(bag);
                // A duration that came after the ready event is reported during a pause as well: until then the client counts as one that sees a stream.
                if (follow) AsoLoad.LiveCheck(bag);
                return;
            }
            if (local != AsoK.L_PLAYING) return;
            // Ahead of the stall test and of a reload that waits: neither is a reason to play before the start (I7).
            if (follow && !AsoLoad.LocalLive(bag) && LocalDelay(bag) > HOLD_SLACK
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.RETURN_TO_HOLD)
#endif
                )
            {
                ApplyDiscontinuity(bag, Cfg(bag, AsoK.CD_APPLY_EPS), false);
                return;
            }

            double pos = Pos(bag);
            bool known = pos != AsoK.UNKNOWN_POS;
            // A backend that gives no usable position is judged by its playing flag instead.
            bool stalled = known ? Math.Abs(pos - bd[AsoK.D_LAST_POS]) < STALL_EPS : (bi[AsoK.I_SAMPLE_FLAGS] & AsoK.SAMPLE_PLAYING) == 0;
            bd[AsoK.D_LAST_POS] = pos;
            // A pass on a backend without a loop of its own ends in an event, and one that is lost would hold the last frame until the reload.
            if (stalled && known && follow && NativeLoop(bag) && !AsoLoad.LocalLive(bag) && (bi[AsoK.I_SAMPLE_FLAGS] & AsoK.SAMPLE_PLAYING) == 0
                && bd[AsoK.D_LOCAL_DURATION] > 0.0 && pos >= bd[AsoK.D_LOCAL_DURATION] - Cfg(bag, AsoK.CD_END_EPS))
            {
                LoopRestart(bag, true);
                return;
            }
            if (stalled)
            {
                if (bd[AsoK.D_BUFFER_SINCE] < 0.0) bd[AsoK.D_BUFFER_SINCE] = now;
                bd[AsoK.D_HEALTHY_SINCE] = AsoK.NO_TIME;
                if (now - bd[AsoK.D_BUFFER_SINCE] > Cfg(bag, AsoK.CD_STALL_RELOAD)) AsoLoad.Fail(bag, AsoK.FAIL_STALL);
                return;
            }
            bd[AsoK.D_BUFFER_SINCE] = AsoK.NO_TIME;
            Healthy(bag);

            if (bi[AsoK.I_OUT_STATE] != AsoK.OUT_AUDIO_ONLY && AudioOnly(bag)) Output(bag, AsoK.OUT_AUDIO_ONLY);
            AsoLoad.LiveCheck(bag);
            if (bi[AsoK.I_LOCAL] != AsoK.L_PLAYING) return;
            if (AsoLoad.LocalLive(bag) || bi[AsoK.I_SYNC_GAVE_UP] != 0 || bi[AsoK.I_SPEED_RELOAD_PENDING] != 0 || !follow) return;
            double localDuration = bd[AsoK.D_LOCAL_DURATION];
            bool looping = Looping(bag);
            if (NativeLoop(bag) && (bd[AsoK.D_DURATION] <= 0.0 || (localDuration > 0.0 && localDuration < Cfg(bag, AsoK.CD_SHORT_LOOP)))) return;
            if (looping && PastLocalEnd(bag))
            {
                if (localDuration < LoopEnd(bag) - SHORT_FILE_MARGIN) LoopRestart(bag, false);
                return;
            }
            if (!known) return;
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.DRIFT_CHECK)) return;
#endif

            double target = LocalTarget(bag);
            if (!looping && localDuration > 0.0 && target > localDuration - Cfg(bag, AsoK.CD_END_SKIP_WINDOW)) return;
            double err = Err(bag, pos, target);
            if (!AsoNum.IsFinite(err)) return;
            if (now < bd[AsoK.D_SEEK_COOLDOWN_UNTIL]) return;
            double speed = Speed(bag);
            if (bi[AsoK.I_LANDING_CHECK_PENDING] != 0)
            {
                bi[AsoK.I_LANDING_CHECK_PENDING] = 0;
                bd[AsoK.D_SEEK_LEAD] = Clamp(bd[AsoK.D_SEEK_LEAD] - 0.5 * err / speed, 0.0, Cfg(bag, AsoK.CD_SEEK_LEAD_MAX));
                if (Math.Abs(err) > Tol(bag))
                {
                    bi[AsoK.I_MISS_COUNT]++;
                    if (bi[AsoK.I_MISS_COUNT] >= CfgI(bag, AsoK.CI_MISS_LIMIT))
                    {
                        bi[AsoK.I_MISS_COUNT] = 0;
                        if (!Widen(bag, Math.Abs(err) * 1.5)) return;
                    }
                }
                else
                {
                    bi[AsoK.I_MISS_COUNT] = 0;
                }
            }
            if (Math.Abs(err) <= Tol(bag))
            {
                bi[AsoK.I_OUT_TICKS] = 0;
                return;
            }
            bi[AsoK.I_OUT_TICKS]++;
            if (bi[AsoK.I_OUT_TICKS] < CfgI(bag, AsoK.CI_OUT_TICKS)) return;
            bi[AsoK.I_OUT_TICKS] = 0;
            if (now - bd[AsoK.D_DRIFT_WINDOW_START] > Cfg(bag, AsoK.CD_DRIFT_SEEK_WINDOW))
            {
                bd[AsoK.D_DRIFT_WINDOW_START] = now;
                bi[AsoK.I_DRIFT_SEEKS] = 0;
            }
            bi[AsoK.I_DRIFT_SEEKS]++;
            if (bi[AsoK.I_DRIFT_SEEKS] > CfgI(bag, AsoK.CI_DRIFT_SEEK_MAX)
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.DRIFT_SEEK_LIMIT)
#endif
                )
            {
                bi[AsoK.I_DRIFT_SEEKS] = 0;
                bd[AsoK.D_DRIFT_WINDOW_START] = now;
                if (!Widen(bag, 0.0) || Math.Abs(err) <= Tol(bag)) return;
            }
            LogSeek(bag, AsoK.SEEK_DRIFT, err);
            Seek(bag, target + bd[AsoK.D_SEEK_LEAD] * speed);
        }

        // Errors an hour apart are not one series, also when the media is held in between.
        private static void Healthy(object[] bag)
        {
            double[] bd = BD(bag);
            double now = bd[AsoK.D_NOW_LOCAL];
            if (bd[AsoK.D_HEALTHY_SINCE] < 0.0) bd[AsoK.D_HEALTHY_SINCE] = now;
            if (now - bd[AsoK.D_HEALTHY_SINCE] > Cfg(bag, AsoK.CD_HEALTHY_RESET)) AsoLoad.RearmRetry(bag);
        }

        public static bool Widen(object[] bag, double atLeast)
        {
            double[] bd = BD(bag);
            double max = Cfg(bag, AsoK.CD_TOL_MAX);
            double tol = Tol(bag);
            if (tol >= max)
            {
                BI(bag)[AsoK.I_SYNC_GAVE_UP] = 1;
                Emit(bag, AsoK.CMD_LOG, AsoK.LOG_WARN, AsoK.LC_SYNC_GAVE_UP, tol);
                return false;
            }
            bd[AsoK.D_TOL] = Math.Min(max, Math.Max(tol * 2.0, atLeast));
            return true;
        }

        // The overdue-timer rule of 5.7 needs the dispatch table and lives with it in AsoKernel (C.7).
        public static void Watchdogs(object[] bag)
        {
            EnsureInit(bag);
            int[] bi = BI(bag);
            double[] bd = BD(bag);
            int local = bi[AsoK.I_LOCAL];
            if (local == AsoK.L_HOLD && bi[AsoK.I_FOLLOW_SHARED] != 0 && !Paused(bag) && !AsoLoad.LocalLive(bag) && LocalDelay(bag) <= 0.0)
            {
                AsoKernel.CancelTimer(bag, AsoK.T_HOLD);
                OnHoldTimer(bag);
            }
            double now = bd[AsoK.D_NOW_LOCAL];
            if (local == AsoK.L_WAIT_SLOT && now - bd[AsoK.D_WAIT_SLOT_SINCE] > Cfg(bag, AsoK.CD_SLOT_WATCHDOG))
            {
                bd[AsoK.D_WAIT_SLOT_SINCE] = now;
                AsoKernel.Emit(bag, AsoK.CMD_LOAD_REQUEST, bi[AsoK.I_WAIT_PRIO], bi[AsoK.I_WAIT_FLAGS] | AsoK.LOAD_ENSURE_ONLY,
                    bi[AsoK.I_ACTIVE_BACKEND], 0.0, null);
            }
        }

        public static void PrivateReport(object[] bag)
        {
            int[] bi = BI(bag);
            double[] bd = BD(bag);
            double localDuration = bd[AsoK.D_LOCAL_DURATION];
            bool over = localDuration > 0.0
                ? RawPosition(bag) + bd[AsoK.D_USER_OFFSET] >= localDuration - Cfg(bag, AsoK.CD_END_EPS)
                : bi[AsoK.I_LOCAL] == AsoK.L_ENDED;
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.PRIVATE_REPORT)) over = bi[AsoK.I_LOCAL] == AsoK.L_ENDED;
#endif
            bool ended = over && !Looping(bag) && !AsoLoad.LocalLive(bag) && !Paused(bag) && Active(bi[AsoK.I_PHASE]);
            AsoLoad.SetReport(bag, ended ? AsoK.REP_ENDED : AsoK.REP_READY, AsoLoad.DurationReport(bag));
        }


        public static void OnUser(object[] bag, int kind, int intValue, double floatValue)
        {
            EnsureInit(bag);
            int[] bi = BI(bag);
            double[] bd = BD(bag);
            int local = bi[AsoK.I_LOCAL];
            bool wanted = bi[AsoK.I_MEDIA_ID] != 0 && Active(bi[AsoK.I_PHASE]);
            bool follow = bi[AsoK.I_FOLLOW_SHARED] != 0;

            if (kind == AsoK.USER_OFFSET)
            {
                if (!AsoNum.IsFinite(floatValue)) return;
                bd[AsoK.D_USER_OFFSET] = Clamp(floatValue, -OFFSET_MAX, OFFSET_MAX);
                if (Backed(local)) ApplyDiscontinuity(bag, Cfg(bag, AsoK.CD_APPLY_EPS), false);
            }
            else if (kind == AsoK.USER_RESYNC)
            {
                ApplyCore(bag, true, true);
            }
            else if (kind == AsoK.USER_RELOAD)
            {
                AsoLoad.RearmRetry(bag);
                AsoRetry.ForgetDead(bag, bi[AsoK.I_URL_HASH]);
                bi[AsoK.I_SYNC_GAVE_UP] = 0;
                if (wanted) AsoLoad.Reload(bag, AsoK.PRIO_USER);
            }
            else if (kind == AsoK.USER_BACKEND || kind == AsoK.USER_VARIANT || kind == AsoK.USER_URL_CHOICE)
            {
                if (kind == AsoK.USER_BACKEND)
                {
                    // While a switch still loads, what it leaves stays the backend that worked.
                    if (wanted && Backed(local) && intValue != bi[AsoK.I_LOCAL_BACKEND]) AsoLoad.StartSwitch(bag, bi[AsoK.I_ACTIVE_BACKEND], bi[AsoK.I_LOCAL_BACKEND] + 1);
                    bi[AsoK.I_LOCAL_BACKEND] = intValue;
                }
                else if (kind == AsoK.USER_URL_CHOICE) bi[AsoK.I_URL_CHOICE] = intValue;
                else
                {
                    bi[AsoK.I_VARIANT_RES] = intValue;
                    bi[AsoK.I_VARIANT_LOWLAT] = floatValue != 0.0 ? 1 : 0;
                    // What plays goes on while the viewer steps through the resolutions.
                    if (wanted && Backed(local))
                    {
                        bi[AsoK.I_VARIANT_PENDING] = 1;
                        bi[AsoK.I_SPEED_RELOAD_PENDING] = 1;
                        AsoKernel.ArmTimer(bag, AsoK.T_SPEED, SPEED_DEBOUNCE);
                        return;
                    }
                }
                if (wanted && local != AsoK.L_NONE && local != AsoK.L_STOPPED) AsoLoad.Reload(bag, AsoK.PRIO_USER);
            }
            else if (kind == AsoK.USER_FOLLOW)
            {
                bool value = intValue != 0;
                if (value == follow) return;
                bi[AsoK.I_FOLLOW_SHARED] = value ? 1 : 0;
                if (!value)
                {
                    bi[AsoK.I_LOCAL_PAUSED] = local == AsoK.L_HOLD ? 1 : 0;
                    return;
                }
                bi[AsoK.I_LOCAL_PAUSED] = 0;
                if (Backed(local)) ApplyDiscontinuity(bag, Cfg(bag, AsoK.CD_APPLY_EPS), false);
            }
            else if (kind == AsoK.USER_LOCAL_PAUSE)
            {
                if (follow || (local != AsoK.L_HOLD && local != AsoK.L_PLAYING)) return;
                bi[AsoK.I_LOCAL_PAUSED] = intValue != 0 ? 1 : 0;
#if !COMPILER_UDONSHARP
                if (intValue != 0 && AsoMut.Off(bag, AsoMut.PRIVATE_HOLD))
                {
                    Emit(bag, AsoK.CMD_BACKEND_PAUSE, 0, 0, 0.0);
                    return;
                }
#endif
                if (intValue != 0) Hold(bag);
                else Play(bag);
            }
            else if (kind == AsoK.USER_LOCAL_SEEK)
            {
                if (follow || !Backed(local) || !AsoNum.IsFinite(floatValue)) return;
                if (local == AsoK.L_ENDED && bi[AsoK.I_LOAD_MEDIA_ID] == 0)
                {
                    if (wanted) AsoLoad.Reload(bag, AsoK.PRIO_USER);
                    return;
                }
                Seek(bag, ClampLocal(bag, floatValue));
                if (local == AsoK.L_ENDED)
                {
                    if (bi[AsoK.I_LOCAL_PAUSED] != 0) Hold(bag);
                    else Play(bag);
                }
                PrivateReport(bag);
            }
        }


        private static int[] BI(object[] bag)
        {
            return (int[])bag[AsoK.BAG_I];
        }

        private static double[] BD(object[] bag)
        {
            return (double[])bag[AsoK.BAG_D];
        }

        private static double Cfg(object[] bag, int index)
        {
            return ((double[])bag[AsoK.BAG_CFG_D])[index];
        }

        private static int CfgI(object[] bag, int index)
        {
            return ((int[])bag[AsoK.BAG_CFG_I])[index];
        }

        private static bool Active(int phase)
        {
            return phase == AsoK.PHASE_LOADING || phase == AsoK.PHASE_PLAYING;
        }

        private static bool Backed(int local)
        {
            return local == AsoK.L_HOLD || local == AsoK.L_PLAYING || local == AsoK.L_ENDED;
        }

        private static bool Paused(object[] bag)
        {
            return (BI(bag)[AsoK.I_FLAGS] & AsoK.F_PAUSED) != 0;
        }

        private static int Repeat(object[] bag)
        {
            return (BI(bag)[AsoK.I_FLAGS] & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT;
        }

        // A core that was never applied has speed 0; no division and no backend may see it.
        private static double Speed(object[] bag)
        {
            double speed = BD(bag)[AsoK.D_SPEED];
            return speed > 0.0 && AsoNum.IsFinite(speed) ? speed : 1.0;
        }

        private static double Mod(double x, double length)
        {
            double m = x % length;
            return m < 0.0 ? m + length : m;
        }

        private static double Clamp(double v, double low, double high)
        {
            return Math.Max(low, Math.Min(v, high));
        }

        private static double ClampLocal(object[] bag, double p)
        {
            double localDuration = BD(bag)[AsoK.D_LOCAL_DURATION];
            return localDuration > 0.0 ? Clamp(p, 0.0, localDuration - LOCAL_END_MARGIN) : Math.Max(p, 0.0);
        }

        // The tolerance is per backend, and the backend is only known once a load was issued, so a reset
        // stores 0 and the floor is applied on use. A retry that moved to the looser backend is raised too.
        private static double Tol(object[] bag)
        {
            double[] bd = BD(bag);
            double floor = Cfg(bag, BI(bag)[AsoK.I_ACTIVE_BACKEND] == AsoK.BACKEND_AVPRO ? AsoK.CD_TOL_AVPRO : AsoK.CD_TOL_UNITY);
            if (bd[AsoK.D_TOL] < floor) bd[AsoK.D_TOL] = floor;
            return bd[AsoK.D_TOL];
        }

        // The kernel's Init does not know this module's defaults; the first entry sets them.
        private static void EnsureInit(object[] bag)
        {
            int[] bi = BI(bag);
            if (bi[AsoK.I_SYNC_INIT] != 0) return;
            bi[AsoK.I_SYNC_INIT] = 1;
            bi[AsoK.I_FOLLOW_SHARED] = 1;
            double[] bd = BD(bag);
            bd[AsoK.D_BUFFER_SINCE] = AsoK.NO_TIME;
            bd[AsoK.D_HEALTHY_SINCE] = AsoK.NO_TIME;
            bd[AsoK.D_DUR_AT_READY] = AsoK.NO_TIME;
            bd[AsoK.D_SEEN_SPEED] = 1.0;
            bi[AsoK.I_SEEN_TITLE] = TextHash("");
            bi[AsoK.I_SEEN_SUBS] = 0;
        }

        private static void Emit(object[] bag, int code, int i0, int i1, double d)
        {
            AsoKernel.Emit(bag, code, i0, i1, 0, d, null);
        }

        private static void Raise(object[] bag, int what, int i1, int i2, double d)
        {
            AsoKernel.Emit(bag, AsoK.CMD_RAISE, what, i1, i2, AsoNum.IsFinite(d) ? d : 0.0, null);
        }

        // A delay computed from a non-finite synced value arms nothing; the next valid core arms it again.
        private static void Arm(object[] bag, int id, double delay)
        {
            if (AsoNum.IsFinite(delay)) AsoKernel.ArmTimer(bag, id, delay);
        }

        private static void Output(object[] bag, int state)
        {
            BI(bag)[AsoK.I_OUT_STATE] = state;
            Emit(bag, AsoK.CMD_OUTPUT_STATE, state, state == AsoK.OUT_PLAYING ? 1 : 0, 0.0);
        }

        private static void SetLocal(object[] bag, int local)
        {
            int[] bi = BI(bag);
            if (bi[AsoK.I_LOCAL] == local) return;
            bi[AsoK.I_LOCAL] = local;
            if (local == AsoK.L_PLAYING)
            {
                // A stall that was being timed before a pause must not be charged to the time spent paused.
                double[] bd = BD(bag);
                bd[AsoK.D_BUFFER_SINCE] = AsoK.NO_TIME;
                bd[AsoK.D_LAST_POS] = Pos(bag);
            }
            Emit(bag, AsoK.CMD_LOCAL_STATE, local, 0, 0.0);
            Raise(bag, AsoK.RAISE_LOCAL_STATE_CHANGED, local, 0, 0.0);
            // 5.6 sets the output state at ready only; a later pause or resume has to reach the screen as well.
            if (!Backed(local)) return;
            if (local != AsoK.L_PLAYING) Output(bag, AsoK.OUT_PAUSED);
            else Output(bag, AudioOnly(bag) ? AsoK.OUT_AUDIO_ONLY : AsoK.OUT_PLAYING);
        }

        private static bool AudioOnly(object[] bag)
        {
            double[] bd = BD(bag);
            return BI(bag)[AsoK.I_HAS_TEXTURE] == 0
                && bd[AsoK.D_NOW_LOCAL] - bd[AsoK.D_PLAY_STARTED_AT] > Cfg(bag, AsoK.CD_AUDIO_ONLY_WAIT);
        }

        private static void Play(object[] bag)
        {
            Emit(bag, AsoK.CMD_BACKEND_PLAY, 0, 0, 0.0);
            SetLocal(bag, AsoK.L_PLAYING);
        }

        private static void Hold(object[] bag)
        {
            Emit(bag, AsoK.CMD_BACKEND_PAUSE, 0, 0, 0.0);
            SetLocal(bag, AsoK.L_HOLD);
        }

        private static void ReportReady(object[] bag)
        {
            AsoLoad.SetReport(bag, AsoK.REP_READY, AsoLoad.DurationReport(bag));
        }

        private static void ResetMedia(object[] bag)
        {
            int[] bi = BI(bag);
            double[] bd = BD(bag);
            AsoLoad.RearmRetry(bag);
            bd[AsoK.D_TOL] = 0.0;
            bd[AsoK.D_SEEK_LEAD] = 0.0;
            bi[AsoK.I_OUT_TICKS] = 0;
            bi[AsoK.I_MISS_COUNT] = 0;
            bi[AsoK.I_DRIFT_SEEKS] = 0;
            bi[AsoK.I_SYNC_GAVE_UP] = 0;
        }

        private static void RememberSource(object[] bag)
        {
            string[] bs = (string[])bag[AsoK.BAG_S];
            VRCUrl[] bu = (VRCUrl[])bag[AsoK.BAG_U];
            int[] bi = BI(bag);
            bs[AsoK.S_APPLIED_MAIN] = UrlText(bu[AsoK.U_MAIN]);
            bs[AsoK.S_APPLIED_ALT] = UrlText(bu[AsoK.U_ALT]);
            bi[AsoK.I_APPLIED_HINTS] = bi[AsoK.I_FLAGS] & (AsoK.F_LIVE_HINT | AsoK.F_BACKEND_HINT_MASK);
        }

        private static string UrlText(VRCUrl url)
        {
            if (url == null) return "";
            string text = url.Get();
            return text == null ? "" : text;
        }

        private static int TextHash(string text)
        {
            if (text == null) return AsoNum.FNV_OFFSET;
            char[] chars = text.ToCharArray();
            return AsoNum.Fnv1a(chars, chars.Length);
        }

        // 0 for no tracks, whether the arrays are missing, empty or hold empty entries.
        private static int SubtitleHash(object[] bag)
        {
            VRCUrl[] urls = (VRCUrl[])bag[AsoK.BAG_SUB_URL];
            string[] langs = (string[])bag[AsoK.BAG_SUB_LANG];
            int count = urls == null ? 0 : urls.Length;
            int h = 0;
            for (int i = 0; i < count; i++)
            {
                string url = UrlText(urls[i]);
                if (url == "") continue;
                h = AsoNum.Mix(h ^ TextHash(url));
                if (langs != null && i < langs.Length) h = AsoNum.Mix(h ^ TextHash(langs[i]));
            }
            return h;
        }

        private static bool SeenLoop(object[] bag)
        {
            double[] bd = BD(bag);
            return bd[AsoK.D_SEEN_AB_END] > bd[AsoK.D_SEEN_AB_START]
                || (BI(bag)[AsoK.I_SEEN_FLAGS] & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT == AsoK.REPEAT_ONE;
        }

        // Listener events for what the applied core changed, against the values of the previous apply.
        private static void RaiseChanges(object[] bag, bool follows)
        {
            int[] bi = BI(bag);
            double[] bd = BD(bag);
            int phase = bi[AsoK.I_PHASE];
            int flags = bi[AsoK.I_FLAGS];
            int oldPhase = bi[AsoK.I_SEEN_PHASE];
            int oldFlags = bi[AsoK.I_SEEN_FLAGS];
            int changed = flags ^ oldFlags;
            bool paused = (flags & AsoK.F_PAUSED) != 0;
            bool wasPaused = (oldFlags & AsoK.F_PAUSED) != 0;

            if (phase != oldPhase)
            {
                if (phase == AsoK.PHASE_ENDED) Raise(bag, AsoK.RAISE_END, 0, 0, 0.0);
                else if (phase == AsoK.PHASE_IDLE) Raise(bag, AsoK.RAISE_STOP, 0, 0, 0.0);
            }
            bool playing = phase == AsoK.PHASE_PLAYING && !paused;
            if (playing && !(oldPhase == AsoK.PHASE_PLAYING && !wasPaused)) Raise(bag, AsoK.RAISE_PLAY, 0, 0, 0.0);
            if (Active(phase) && paused && !(Active(oldPhase) && wasPaused)) Raise(bag, AsoK.RAISE_PAUSE, 0, 0, 0.0);
            if (!follows && bi[AsoK.I_MEDIA_ID] == bi[AsoK.I_SEEN_MEDIA_ID] && bi[AsoK.I_DISC_SEQ] != bi[AsoK.I_SEEN_DISC_SEQ]
                && Active(phase) && Active(oldPhase) && paused == wasPaused)
            {
                double sought = SharedTarget(bag);
                if (AsoNum.IsFinite(sought)) Raise(bag, AsoK.RAISE_SEEK, 0, 0, sought);
            }

            double duration = bd[AsoK.D_DURATION];
            double oldDuration = bd[AsoK.D_SEEN_DURATION];
            bool live = (flags & AsoK.F_LIVE_HINT) != 0 || duration == -1.0;
            bool wasLive = (oldFlags & AsoK.F_LIVE_HINT) != 0 || oldDuration == -1.0;
            if (duration != oldDuration) Raise(bag, AsoK.RAISE_DURATION_CHANGED, 0, 0, duration);
            if (live != wasLive) Raise(bag, AsoK.RAISE_LIVE_CHANGED, live ? 1 : 0, 0, 0.0);
            double speed = Speed(bag);
            if (speed != bd[AsoK.D_SEEN_SPEED]) Raise(bag, AsoK.RAISE_SPEED_CHANGED, 0, 0, speed);
            if ((changed & (AsoK.F_REPEAT_MASK | AsoK.F_SHUFFLE)) != 0)
            {
                Raise(bag, AsoK.RAISE_REPEAT_CHANGED, Repeat(bag), (flags & AsoK.F_SHUFFLE) != 0 ? 1 : 0, 0.0);
            }
            if (bd[AsoK.D_AB_START] != bd[AsoK.D_SEEN_AB_START] || bd[AsoK.D_AB_END] != bd[AsoK.D_SEEN_AB_END])
            {
                Raise(bag, AsoK.RAISE_AB_CHANGED, 0, 0, bd[AsoK.D_AB_START]);
            }
            if ((changed & (AsoK.F_STEREO_MASK | AsoK.F_STEREO_FULL | AsoK.F_PROJECTION_MASK)) != 0)
            {
                Raise(bag, AsoK.RAISE_VIDEO_MODE_CHANGED, (flags & (AsoK.F_STEREO_MASK | AsoK.F_STEREO_FULL)) >> AsoK.F_STEREO_SHIFT,
                    (flags & AsoK.F_PROJECTION_MASK) >> AsoK.F_PROJECTION_SHIFT, 0.0);
            }
            if ((changed & AsoK.F_LOCKED) != 0) Raise(bag, AsoK.RAISE_LOCK_CHANGED, flags & AsoK.F_LOCKED, 0, 0.0);
            int title = TextHash(((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE]);
            if (title != bi[AsoK.I_SEEN_TITLE]) Raise(bag, AsoK.RAISE_TITLE_CHANGED, 0, 0, 0.0);
            int subs = SubtitleHash(bag);
            if (subs != bi[AsoK.I_SEEN_SUBS]) Raise(bag, AsoK.RAISE_SUBTITLE_TRACKS_CHANGED, 0, 0, 0.0);

            bi[AsoK.I_SEEN_MEDIA_ID] = bi[AsoK.I_MEDIA_ID];
            bi[AsoK.I_SEEN_DISC_SEQ] = bi[AsoK.I_DISC_SEQ];
            bi[AsoK.I_SEEN_PHASE] = phase;
            bi[AsoK.I_SEEN_FLAGS] = flags;
            bi[AsoK.I_SEEN_TITLE] = title;
            bi[AsoK.I_SEEN_SUBS] = subs;
            bd[AsoK.D_SEEN_SPEED] = speed;
            bd[AsoK.D_SEEN_DURATION] = duration;
            bd[AsoK.D_SEEN_AB_START] = bd[AsoK.D_AB_START];
            bd[AsoK.D_SEEN_AB_END] = bd[AsoK.D_AB_END];
        }
    }
}
