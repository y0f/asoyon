// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using Asoyon.Core;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoAudio : UdonSharpBehaviour
    {
        private const float BGM_STEP = 0.05f;
        private const float BGM_LOOP_LOST = 1f;
        private const float BGM_LISTEN = 1f;
        // A viewer at the edge would switch the music on and off without this margin.
        private const float REACH_MARGIN = 1.1f;
        private const float PITCH_MAX = 3f;
        // Unmuting goes back to a volume that was kept this long and can be heard, not to the last step of a drag to 0.
        private const float VOLUME_KEPT_SECONDS = 1f;
        private const float VOLUME_HEARD = 0.05f;
        private const float VOLUME_FALLBACK = 0.5f;
        // The panel shows a volume below this as 0.
        private const float VOLUME_SILENT = 0.005f;

        public AsoPlayer player;
        public AudioSource[] speakers;
        public int[] speakerBackends;
        public int[] speakerAudioLinkRole;
        // -1 for a speaker that plays only the left channel, 1 for the right one, else 0.
        public int[] speakerSides;
        // Without a baked value the level is 1 and the reach is the maxDistance of the source.
        public float[] speakerLevels;
        public float[] speakerReach;
        public UdonSharpBehaviour audioLink;
        public bool claimsAudioLink;
        public float defaultVolume;
        public bool defaultSpatial;
        public AudioSource[] bgmSources;
        public float bgmFadeSeconds;
        public float bgmResumeDelay;
        public bool muteAudioLinkDuringSilence;

        [NonSerialized] public float Volume;
        [NonSerialized] public bool Muted;
        [NonSerialized] public bool Spatial;

        private bool ready;
        private int count;
        private int[] masks;
        private int[] roles;
        private int activeKind;
        private float speakerPitch = 1f;
        private float keptVolume;
        private float volumeSetAt;
        private bool mediaPlaying;

        private bool playingAudible;
        private bool ducking;
        private float[] bgmVolumes;
        private float bgmLevel = 1f;
        private float bgmTarget = 1f;
        private bool bgmFading;
        private float bgmLastTime;
        private bool bgmResumeArmed;
        private float bgmResumeAt;
        private bool bgmListening;

#if ASOYON_AUDIOLINK
        private AudioLink.AudioLink link;
        private int mediaState;
        private float mediaProgress;
        private int mediaLoop;
#endif

        private void Start()
        {
            Init();
        }

        // Another behaviour's Start may call this one before its own Start.
        private void Init()
        {
            if (ready) return;
            ready = true;

            if (speakers == null) speakers = new AudioSource[0];
            count = speakers.Length;
            masks = new int[count];
            roles = new int[count];
            for (int i = 0; i < count; i++)
            {
                // A speaker without a baked backend list plays for every backend.
                masks[i] = speakerBackends != null && i < speakerBackends.Length && speakerBackends[i] != 0 ? speakerBackends[i] : -1;
                roles[i] = speakerAudioLinkRole != null && i < speakerAudioLinkRole.Length ? speakerAudioLinkRole[i] : AsoK.SPK_ROLE_NONE;
            }
            if (bgmSources == null) bgmSources = new AudioSource[0];
            bgmVolumes = new float[bgmSources.Length];

            Volume = Clamp01(defaultVolume);
            keptVolume = Volume > 0f ? Volume : VOLUME_FALLBACK;
            Spatial = defaultSpatial;
            ApplyVolume();
            ApplySpatial();
            ApplyPitch();

#if ASOYON_AUDIOLINK
            if (Utilities.IsValid(audioLink))
            {
                link = (AudioLink.AudioLink)audioLink;
                // Resetting the AudioLink prefab restores autoSetMediaState to true.
                link.autoSetMediaState = false;
                if (claimsAudioLink) PointAudioLink();
                PushMedia();
            }
#endif
            ApplyMutes();
        }

        public void _SetVolume(float volume01)
        {
            Init();
            float now = Time.realtimeSinceStartup;
            if (Volume >= VOLUME_HEARD && now - volumeSetAt >= VOLUME_KEPT_SECONDS) keptVolume = Volume;
            volumeSetAt = now;
            Volume = Clamp01(volume01);
            ApplyVolume();
            PushVolume();
            UpdateDucking();
            NotifyPlayer();
        }

        public void _SetMuted(bool muted)
        {
            Init();
            Muted = muted;
            ApplyMutes();
            PushVolume();
            UpdateDucking();
            NotifyPlayer();
        }

        // A volume of 0 counts as muted, so one press always brings the sound back.
        public void _ToggleMute()
        {
            Init();
            bool atZero = Volume < VOLUME_SILENT;
            bool silent = Muted || atZero;
            if (atZero) _SetVolume(keptVolume);
            _SetMuted(!silent);
        }

        public void _SetSpatial(bool spatial)
        {
            Init();
            Spatial = spatial;
            ApplySpatial();
            UpdateDucking();
            NotifyPlayer();
        }

        public void _SetPitch(float pitch)
        {
            Init();
            if (!(pitch > 0f)) pitch = 1f;
            speakerPitch = pitch > PITCH_MAX ? PITCH_MAX : pitch;
            ApplyPitch();
        }

        public void _OnBackendActive(int backendKind)
        {
            Init();
            activeKind = backendKind;
            // Back to normal; the next backend sets the pitch again if it needs one.
            speakerPitch = 1f;
            ApplyPitch();
#if ASOYON_AUDIOLINK
            if (FeedsAudioLink())
            {
                PointAudioLink();
                PushMedia();
            }
#endif
            ApplyMutes();
            UpdateDucking();
        }

        public void _OnMediaState(int alState, float progress01, int alLoop)
        {
            Init();
            bool playing = alState == AsoK.AL_PLAYING || alState == AsoK.AL_STREAMING;
            if (playing != mediaPlaying)
            {
                mediaPlaying = playing;
                ApplyMutes();
            }
#if ASOYON_AUDIOLINK
            mediaState = alState < AsoK.AL_NONE || alState > AsoK.AL_ERROR ? AsoK.AL_NONE : alState;
            mediaLoop = alLoop < AsoK.AL_LOOP_NONE || alLoop > AsoK.AL_LOOP_RANDOM_ALL ? AsoK.AL_LOOP_NONE : alLoop;
            mediaProgress = Clamp01(progress01);
            if (FeedsAudioLink()) PushState();
#endif
        }

        public void _OnAudible(bool audible)
        {
            Init();
            playingAudible = audible;
            UpdateDucking();
            ListenLater();
        }

        public void _ClaimAudioLink()
        {
            Init();
#if ASOYON_AUDIOLINK
            if (!Utilities.IsValid(link)) return;
            PointAudioLink();
            PushMedia();
            ApplyMutes();
#endif
        }

        // The viewer walks in and out of reach without an event.
        public void _BgmListen()
        {
            bgmListening = false;
            UpdateDucking();
            ListenLater();
        }

        public void _BgmResume()
        {
            if (!bgmResumeArmed || ducking) return;
            // A superseded timer arrives before the current deadline.
            if (Time.time + BGM_STEP * 0.5f < bgmResumeAt) return;
            bgmResumeArmed = false;
            FadeBgm(1f);
        }

        public void _BgmFade()
        {
            if (!bgmFading) return;
            float now = Time.time;
            AdvanceBgm(now - bgmLastTime);
            bgmLastTime = now;
            if (bgmFading) SendCustomEventDelayedSeconds(nameof(_BgmFade), BGM_STEP);
        }

        private static float Clamp01(float value)
        {
            if (!(value > 0f)) return 0f;
            return value > 1f ? 1f : value;
        }

        private bool Uses(int index, int backendKind)
        {
            return backendKind > 0 && backendKind < 31 && (masks[index] & (1 << backendKind)) != 0;
        }

        private void ApplyVolume()
        {
            float gain = Volume * Volume;
            for (int i = 0; i < count; i++)
            {
                AudioSource speaker = speakers[i];
                if (roles[i] != AsoK.SPK_ROLE_TAP && Utilities.IsValid(speaker)) speaker.volume = gain * Level(i);
            }
        }

        private float Level(int index)
        {
            return speakerLevels == null || index >= speakerLevels.Length ? 1f : Clamp01(speakerLevels[index]);
        }

        private void ApplySpatial()
        {
            float blend = Spatial ? 1f : 0f;
            for (int i = 0; i < count; i++)
            {
                AudioSource speaker = speakers[i];
                if (roles[i] == AsoK.SPK_ROLE_TAP || !Utilities.IsValid(speaker)) continue;
                speaker.spatialBlend = blend;
                // Panning applies to 2D sound only; in 3D the position separates left and right.
                speaker.panStereo = Spatial || speakerSides == null || i >= speakerSides.Length ? 0f : speakerSides[i];
            }
        }

        private void ApplyMutes()
        {
            // A tap that AudioLink does not read must be silent, or a viewer who muted would hear it.
            bool tapSilent = !FeedsAudioLink() || (muteAudioLinkDuringSilence && !mediaPlaying);
            for (int i = 0; i < count; i++)
            {
                AudioSource speaker = speakers[i];
                if (!Utilities.IsValid(speaker)) continue;
                speaker.mute = !Uses(i, activeKind) || (roles[i] == AsoK.SPK_ROLE_TAP ? tapSilent : Muted);
            }
        }

        private void ApplyPitch()
        {
            for (int i = 0; i < count; i++)
            {
                AudioSource speaker = speakers[i];
                if (Utilities.IsValid(speaker)) speaker.pitch = Uses(i, activeKind) ? speakerPitch : 1f;
            }
        }

        private void UpdateDucking()
        {
            if (bgmSources.Length == 0) return;
            bool duck = playingAudible && !Muted && Volume > 0f && InReach();
            if (duck == ducking) return;
            ducking = duck;
            if (duck)
            {
                bgmResumeArmed = false;
                FadeBgm(0f);
                return;
            }
            bgmResumeArmed = true;
            float delay = bgmResumeDelay > 0f ? bgmResumeDelay : 0f;
            bgmResumeAt = Time.time + delay;
            SendCustomEventDelayedSeconds(nameof(_BgmResume), delay);
        }

        private void ListenLater()
        {
            if (bgmListening || !playingAudible || bgmSources.Length == 0) return;
            bgmListening = true;
            SendCustomEventDelayedSeconds(nameof(_BgmListen), BGM_LISTEN);
        }

        private bool InReach()
        {
            VRCPlayerApi viewer = Networking.LocalPlayer;
            if (!Spatial || !Utilities.IsValid(viewer)) return true;
            Vector3 position = viewer.GetPosition();
            for (int i = 0; i < count; i++)
            {
                AudioSource speaker = speakers[i];
                if (roles[i] == AsoK.SPK_ROLE_TAP || !Uses(i, activeKind) || !Utilities.IsValid(speaker) || !(Level(i) > 0f)) continue;
                float reach = Reach(i) * (ducking ? REACH_MARGIN : 1f);
                if (Vector3.Distance(position, speaker.transform.position) <= reach) return true;
            }
            return false;
        }

        private float Reach(int index)
        {
            bool baked = speakerReach != null && index < speakerReach.Length && speakerReach[index] > 0f;
            return baked ? speakerReach[index] : speakers[index].maxDistance;
        }

        private void FadeBgm(float target)
        {
            if (target < 1f && bgmLevel >= 1f)
            {
                for (int i = 0; i < bgmSources.Length; i++)
                {
                    AudioSource source = bgmSources[i];
                    if (Utilities.IsValid(source)) bgmVolumes[i] = source.volume;
                }
            }
            bgmTarget = target;
            if (!(bgmFadeSeconds > 0f))
            {
                AdvanceBgm(0f);
                return;
            }
            float now = Time.time;
            // If the timer event was dropped, a stale bgmFading must not block later fades.
            if (bgmFading && now - bgmLastTime < BGM_LOOP_LOST) return;
            bgmFading = true;
            bgmLastTime = now;
            SendCustomEventDelayedSeconds(nameof(_BgmFade), BGM_STEP);
        }

        private void AdvanceBgm(float seconds)
        {
            if (bgmFadeSeconds > 0f) bgmLevel = Mathf.MoveTowards(bgmLevel, bgmTarget, seconds / bgmFadeSeconds);
            else bgmLevel = bgmTarget;
            if (bgmLevel == bgmTarget) bgmFading = false;
            for (int i = 0; i < bgmSources.Length; i++)
            {
                AudioSource source = bgmSources[i];
                if (Utilities.IsValid(source)) source.volume = bgmVolumes[i] * bgmLevel;
            }
        }

        // Last in every setter: the player may answer by calling back into this behaviour.
        private void NotifyPlayer()
        {
            if (Utilities.IsValid(player)) player._OnAsoAudioChanged();
        }

        private void PushVolume()
        {
#if ASOYON_AUDIOLINK
            if (FeedsAudioLink()) link.SetMediaVolume(Muted ? 0f : Volume);
#endif
        }

        // Two players can be wired to one AudioLink; only the one whose speaker it reads may drive it.
        private bool FeedsAudioLink()
        {
#if ASOYON_AUDIOLINK
            if (!Utilities.IsValid(link)) return false;
            AudioSource source = link.audioSource;
            if (!Utilities.IsValid(source)) return false;
            for (int i = 0; i < count; i++)
            {
                if (speakers[i] == source) return true;
            }
#endif
            return false;
        }

#if ASOYON_AUDIOLINK

        private int FindSpeaker(int role)
        {
            for (int i = 0; i < count; i++)
            {
                if (roles[i] != role || !Utilities.IsValid(speakers[i])) continue;
                if (activeKind == 0 || Uses(i, activeKind)) return i;
            }
            return -1;
        }

        private void PointAudioLink()
        {
            int main = FindSpeaker(AsoK.SPK_ROLE_TAP);
            // A tap is one stereo source; a separate right speaker would follow the viewer's volume.
            int right = -1;
            if (main < 0)
            {
                main = FindSpeaker(AsoK.SPK_ROLE_MAIN);
                right = FindSpeaker(AsoK.SPK_ROLE_RIGHT);
            }
            // Without an AudioLink speaker on this backend the old source stays, so the player keeps its claim.
            if (main < 0) return;
            link.audioSource = speakers[main];
            link.optionalRightAudioSource = right < 0 ? null : speakers[right];
        }

        private void PushMedia()
        {
            if (!FeedsAudioLink()) return;
            link.autoSetMediaState = false;
            link.SetMediaVolume(Muted ? 0f : Volume);
            PushState();
        }

        private void PushState()
        {
            link.SetMediaPlaying((AudioLink.MediaPlaying)mediaState);
            link.SetMediaTime(mediaProgress);
            link.SetMediaLoop((AudioLink.MediaLoop)mediaLoop);
        }
#endif
    }
}
