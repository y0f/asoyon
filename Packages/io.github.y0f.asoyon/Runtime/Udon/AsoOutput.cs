// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using Asoyon.Core;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoOutput : UdonSharpBehaviour
    {
        public const int SHOW_VIDEO = 0;
        public const int SHOW_STATE = 1;
        public const int SHOW_BLACK = 2;

        public const int MAX_SIDE = 4096;
        public const float DEFAULT_ASPECT = 16f / 9f;
        public const float DEFAULT_GI_INTERVAL = 0.2f;
        public const float MIN_GI_INTERVAL = 0.05f;
        public const float SETTLE_SECONDS = 0.25f;

        public AsoPlayer player;
        public CustomRenderTexture outputTexture;
        public CustomRenderTexture globalTexture;
        public CustomRenderTexture rawTexture;
        public Renderer[] screenRenderers;
        public int[] screenMaterialIndex;
        public string[] screenTextureProperty;
        public int[] screenMode;
        public int[] screenFit;
        public int[] screenKind;
        public float[] screenAspect;
        public bool[] screenGI;
        public bool[] screenSubtitles;
        public Texture[] stateTextures;
        // Nothing in the scene reads the output texture, so it is drawn only on demand until someone asks for it.
        public bool outputUnread;
        public bool publishGlobals;
        // Seconds between two updates of the global texture; 0 keeps the setting of the texture.
        public float globalInterval;
        public int defaultFit;
        public bool matchVideoResolution;
        public float giInterval;
        public Material skyboxMaterial;

        public Texture OutputTexture
        {
            get
            {
                _KeepOutputLive();
                return outputTexture;
            }
        }

        public Texture GlobalTexture => publishGlobals ? globalTexture : null;
        public Texture RawTexture => rawTexture;

        private bool ready;
        private MaterialPropertyBlock block;
        private Material outputMaterial;
        private Material globalMaterial;
        private Material rawMaterial;
        private int[] screenTextureId;

        private int idMainTex;
        private int idStateTex;
        private int idST;
        private int idStereo;
        private int idVideoAspect;
        private int idScreenAspect;
        private int idFit;
        private int idFlipY;
        private int idGamma;
        private int idState;
        private int idBrightness;
        private int idProjection;
        private int idGlobalTex;
        private int idGlobalST;
        private int idGlobalData;

        private Texture source;
        private bool flipY;
        private bool needsGamma;
        private int width;
        private int height;
        private int outState;
        private int stereoMode;
        private bool stereoFull;
        private int projection;
        private bool animating;
        private float brightness = 1f;
        private bool immersive;
        private Material previousSkybox;

        private bool dataLocked;
        private bool dataMuted;
        private bool dataLive;
        private float dataVolume;
        private float dataProgress;
        private float dataSpeed = 1f;

        private bool live;
        private int outputViews;
        private Vector4 eyeLeft;
        private Vector4 eyeRight;
        private float videoAspect;
        private int settleTimers;
        private bool giPending;

        private void Start()
        {
            EnsureInit();
            Refresh();
        }

        public void _SetSource(Texture texture, bool flip, bool gamma, int videoWidth, int videoHeight)
        {
            EnsureInit();
            source = texture;
            flipY = flip;
            needsGamma = gamma;
            width = videoWidth;
            height = videoHeight;
            if (Utilities.IsValid(texture) && (width <= 0 || height <= 0))
            {
                width = texture.width;
                height = texture.height;
            }
            Refresh();
        }

        public void _ClearSource()
        {
            EnsureInit();
            source = null;
            width = 0;
            height = 0;
            Refresh();
        }

        public void _SetState(int state)
        {
            EnsureInit();
            outState = state;
            Refresh();
        }

        public void _SetVideoMode(int stereo, bool full, int videoProjection)
        {
            EnsureInit();
            stereoMode = stereo < AsoK.STEREO_NONE || stereo > AsoK.STEREO_OU_SWAPPED ? AsoK.STEREO_NONE : stereo;
            stereoFull = full;
            projection = videoProjection < AsoK.PROJECTION_FLAT || videoProjection > AsoK.PROJECTION_180 ? AsoK.PROJECTION_FLAT : videoProjection;
            Refresh();
        }

        public void _SetAnimating(bool value)
        {
            EnsureInit();
            animating = value;
            Refresh();
        }

        public void _SetBrightness(float value)
        {
            EnsureInit();
            brightness = Mathf.Clamp01(value);
            Refresh();
        }

        // For good: a reader that got the texture once can show it at any time.
        public void _KeepOutputLive()
        {
            if (!outputUnread) return;
            EnsureInit();
            outputUnread = false;
            Refresh();
        }

        // For a view that opens and closes. Every call with true needs one with false.
        public void _ViewOutput(bool on)
        {
            EnsureInit();
            outputViews += on ? 1 : -1;
            Refresh();
        }

        // Sets only what the output does not know itself; WriteVideoData adds the rest of _Udon_VideoData.
        public void _SetVideoData(bool locked, bool muted, bool isLive, float volume, float progress01, float speed)
        {
            EnsureInit();
            dataLocked = locked;
            dataMuted = muted;
            dataLive = isLive;
            dataVolume = Mathf.Clamp01(volume);
            dataProgress = Mathf.Clamp01(progress01);
            dataSpeed = speed;
            WriteVideoData();
        }

        public void _AddScreen(Renderer renderer, int materialIndex, string textureProperty, int mode)
        {
            EnsureInit();
            if (!Utilities.IsValid(renderer)) return;
            if (string.IsNullOrEmpty(textureProperty)) textureProperty = "_MainTex";

            int i = FindScreen(renderer, materialIndex);
            if (i < 0)
            {
                i = screenRenderers.Length;
                ResizeScreens(i + 1);
                screenRenderers[i] = renderer;
                screenMaterialIndex[i] = materialIndex;
            }
            screenTextureProperty[i] = textureProperty;
            screenTextureId[i] = VRCShader.PropertyToID(textureProperty);
            screenMode[i] = mode == AsoK.SCREEN_OUTPUT_TEXTURE ? AsoK.SCREEN_OUTPUT_TEXTURE : AsoK.SCREEN_DIRECT;

            if (screenMode[i] == AsoK.SCREEN_OUTPUT_TEXTURE)
            {
                // A baked screen of this mode has the output texture in its material; one added at runtime does not.
                block.Clear();
                if (Utilities.IsValid(outputTexture)) block.SetTexture(screenTextureId[i], outputTexture);
                renderer.SetPropertyBlock(block, materialIndex);
                _KeepOutputLive();
                return;
            }
            Refresh();
        }

        public void _RemoveScreen(Renderer renderer)
        {
            EnsureInit();
            int count = screenRenderers.Length;
            int kept = 0;
            block.Clear();
            for (int i = 0; i < count; i++)
            {
                if (screenRenderers[i] == renderer)
                {
                    if (Utilities.IsValid(renderer)) renderer.SetPropertyBlock(block, screenMaterialIndex[i]);
                    continue;
                }
                screenRenderers[kept] = screenRenderers[i];
                screenMaterialIndex[kept] = screenMaterialIndex[i];
                screenTextureProperty[kept] = screenTextureProperty[i];
                screenTextureId[kept] = screenTextureId[i];
                screenMode[kept] = screenMode[i];
                screenFit[kept] = screenFit[i];
                screenKind[kept] = screenKind[i];
                screenAspect[kept] = screenAspect[i];
                screenGI[kept] = screenGI[i];
                screenSubtitles[kept] = screenSubtitles[i];
                kept++;
            }
            if (kept != count) ResizeScreens(kept);
        }

        public void _SetImmersive(bool on)
        {
            EnsureInit();
            if (on == immersive || !Utilities.IsValid(skyboxMaterial)) return;
            immersive = on;
            if (on)
            {
                previousSkybox = RenderSettings.skybox;
                RenderSettings.skybox = skyboxMaterial;
                Refresh();
                return;
            }
            // Restore the skybox only if no other script changed it meanwhile.
            if (RenderSettings.skybox == skyboxMaterial) RenderSettings.skybox = previousSkybox;
            previousSkybox = null;
        }

        public void _T_Settle()
        {
            // Only the timer of the latest refresh may finish the settling.
            if (settleTimers > 1)
            {
                settleTimers--;
                return;
            }
            settleTimers = 0;
            if (!live) UpdateTextures();
        }

        public void _T_GI()
        {
            giPending = false;
            if (!live) return;
            UpdateGI();
            ScheduleGI();
        }

        private void EnsureInit()
        {
            if (ready) return;
            ready = true;

            block = new MaterialPropertyBlock();
            idMainTex = VRCShader.PropertyToID("_MainTex");
            idStateTex = VRCShader.PropertyToID("_AsoStateTex");
            idST = VRCShader.PropertyToID("_AsoST");
            idStereo = VRCShader.PropertyToID("_AsoStereo");
            idVideoAspect = VRCShader.PropertyToID("_AsoVideoAspect");
            idScreenAspect = VRCShader.PropertyToID("_AsoScreenAspect");
            idFit = VRCShader.PropertyToID("_AsoFit");
            idFlipY = VRCShader.PropertyToID("_AsoFlipY");
            idGamma = VRCShader.PropertyToID("_AsoGamma");
            idState = VRCShader.PropertyToID("_AsoState");
            idBrightness = VRCShader.PropertyToID("_AsoBrightness");
            idProjection = VRCShader.PropertyToID("_AsoProjection");
            idGlobalTex = VRCShader.PropertyToID("_Udon_VideoTex");
            idGlobalST = VRCShader.PropertyToID("_Udon_VideoTex_ST");
            idGlobalData = VRCShader.PropertyToID("_Udon_VideoData");

            if (Utilities.IsValid(outputTexture)) outputMaterial = outputTexture.material;
            if (Utilities.IsValid(globalTexture)) globalMaterial = globalTexture.material;
            if (Utilities.IsValid(rawTexture)) rawMaterial = rawTexture.material;
            if (Utilities.IsValid(globalTexture) && globalInterval > 0f) globalTexture.updatePeriod = globalInterval;

            if (screenRenderers == null) screenRenderers = new Renderer[0];
            if (stateTextures == null) stateTextures = new Texture[0];
            int count = screenRenderers.Length;
            ResizeScreens(count);
            for (int i = 0; i < count; i++)
            {
                if (string.IsNullOrEmpty(screenTextureProperty[i])) screenTextureProperty[i] = "_MainTex";
                screenTextureId[i] = VRCShader.PropertyToID(screenTextureProperty[i]);
            }
        }

        private bool HasFrame()
        {
            return Utilities.IsValid(source) && (outState == AsoK.OUT_PLAYING || outState == AsoK.OUT_PAUSED);
        }

        private Texture StateTexture()
        {
            int index = -1;
            if (outState == AsoK.OUT_STANDBY) index = AsoK.TEX_STANDBY;
            else if (outState == AsoK.OUT_LOADING) index = AsoK.TEX_LOADING;
            else if (outState == AsoK.OUT_ERROR) index = AsoK.TEX_ERROR;
            else if (outState == AsoK.OUT_BLOCKED) index = AsoK.TEX_BLOCKED;
            else if (outState == AsoK.OUT_RATE_LIMITED) index = AsoK.TEX_RATE_LIMITED;
            else if (outState == AsoK.OUT_AUDIO_ONLY) index = AsoK.TEX_AUDIO_ONLY;
            // No frame yet; the kernel changes to audio-only if none comes.
            else if (outState == AsoK.OUT_PLAYING || outState == AsoK.OUT_PAUSED) index = AsoK.TEX_LOADING;
            if (index < 0 || index >= stateTextures.Length) return null;
            Texture texture = stateTextures[index];
            return Utilities.IsValid(texture) ? texture : null;
        }

        private void ComputeEyes()
        {
            float w = width;
            float aspect = width > 0 && height > 0 ? w / height : DEFAULT_ASPECT;
            Vector4 first = new Vector4(1f, 1f, 0f, 0f);
            Vector4 second = first;
            if (stereoMode == AsoK.STEREO_SBS || stereoMode == AsoK.STEREO_SBS_SWAPPED)
            {
                first = new Vector4(0.5f, 1f, 0f, 0f);
                second = new Vector4(0.5f, 1f, 0.5f, 0f);
                if (stereoFull) aspect *= 0.5f;
            }
            else if (stereoMode == AsoK.STEREO_OU || stereoMode == AsoK.STEREO_OU_SWAPPED)
            {
                first = new Vector4(1f, 0.5f, 0f, 0.5f);
                second = new Vector4(1f, 0.5f, 0f, 0f);
                if (stereoFull) aspect *= 2f;
            }
            bool swapped = stereoMode == AsoK.STEREO_SBS_SWAPPED || stereoMode == AsoK.STEREO_OU_SWAPPED;
            eyeLeft = swapped ? second : first;
            eyeRight = swapped ? first : second;
            videoAspect = aspect;
        }

        private void Refresh()
        {
            bool show = HasFrame();
            Texture stateTexture = show ? null : StateTexture();
            int shown = show ? SHOW_VIDEO : (stateTexture != null ? SHOW_STATE : SHOW_BLACK);
            Vector4 whole = new Vector4(1f, 1f, 0f, 0f);
            ComputeEyes();

            if (show)
            {
                if (publishGlobals) Resize(globalTexture, width, height);
                if (matchVideoResolution) Resize(outputTexture, EyeWidth(), EyeHeight());
            }

            WriteMaterial(outputMaterial, show ? source : null, shown, stateTexture, eyeLeft, eyeLeft);
            WriteMaterial(globalMaterial, show ? source : null, show ? SHOW_VIDEO : SHOW_BLACK, null, whole, whole);
            WriteMaterial(rawMaterial, show ? source : null, show ? SHOW_VIDEO : SHOW_BLACK, null, whole, whole);
            if (immersive) WriteMaterial(skyboxMaterial, show ? source : null, shown, stateTexture, eyeLeft, eyeRight);

            int count = screenRenderers.Length;
            for (int i = 0; i < count; i++)
            {
                if (screenMode[i] == AsoK.SCREEN_DIRECT) WriteScreen(i, show, shown, stateTexture);
            }

            if (publishGlobals)
            {
                VRCShader.SetGlobalTexture(idGlobalTex, show ? globalTexture : null);
                VRCShader.SetGlobalVector(idGlobalST, whole);
                WriteVideoData();
            }

            live = animating && show;
            SetUpdateMode(outputTexture, live && (!outputUnread || outputViews > 0));
            SetUpdateMode(rawTexture, live);
            SetUpdateMode(globalTexture, live && publishGlobals);
            if (live)
            {
                ScheduleGI();
                return;
            }
            UpdateTextures();
            UpdateGI();
            settleTimers++;
            // A paused backend can present the frame of a seek a moment after it reports the new position.
            SendCustomEventDelayedSeconds(nameof(_T_Settle), SETTLE_SECONDS);
        }

        private void WriteMaterial(Material material, Texture texture, int shown, Texture stateTexture, Vector4 left, Vector4 right)
        {
            if (!Utilities.IsValid(material)) return;
            material.SetTexture(idMainTex, texture);
            material.SetTexture(idStateTex, stateTexture);
            material.SetVector(idST, left);
            material.SetVector(idStereo, right);
            material.SetFloat(idVideoAspect, videoAspect);
            material.SetFloat(idFlipY, flipY ? 1f : 0f);
            material.SetFloat(idGamma, needsGamma ? 1f : 0f);
            material.SetFloat(idState, shown);
            material.SetFloat(idBrightness, brightness);
            material.SetFloat(idProjection, projection);
        }

        private void WriteScreen(int i, bool show, int shown, Texture stateTexture)
        {
            Renderer renderer = screenRenderers[i];
            if (!Utilities.IsValid(renderer)) return;
            // MaterialPropertyBlock.SetTexture rejects null, so an absent texture is left out and _AsoState says what to draw.
            block.Clear();
            if (show) block.SetTexture(screenTextureId[i], source);
            if (stateTexture != null) block.SetTexture(idStateTex, stateTexture);
            block.SetVector(idST, eyeLeft);
            block.SetVector(idStereo, eyeRight);
            block.SetFloat(idVideoAspect, videoAspect);
            block.SetFloat(idFlipY, flipY ? 1f : 0f);
            block.SetFloat(idGamma, needsGamma ? 1f : 0f);
            block.SetFloat(idState, shown);
            block.SetFloat(idBrightness, brightness);
            block.SetFloat(idProjection, projection);
            block.SetFloat(idFit, screenFit[i] < 0 ? defaultFit : screenFit[i]);
            if (screenAspect[i] > 0f) block.SetFloat(idScreenAspect, screenAspect[i]);
            renderer.SetPropertyBlock(block, screenMaterialIndex[i]);
        }

        private void WriteVideoData()
        {
            if (!publishGlobals) return;
            int flags = (dataLocked ? 1 : 0) | (dataMuted ? 2 : 0) | (dataLive ? 4 : 0) | (outState == AsoK.OUT_LOADING ? 8 : 0);

            int playState = 1;
            if (outState == AsoK.OUT_LOADING) playState = 0;
            else if (outState == AsoK.OUT_PLAYING || outState == AsoK.OUT_AUDIO_ONLY) playState = 2;
            else if (outState == AsoK.OUT_PAUSED) playState = 3;

            int errorState = 0;
            if (outState == AsoK.OUT_RATE_LIMITED) errorState = 1;
            else if (outState == AsoK.OUT_BLOCKED) errorState = 2;
            else if (outState == AsoK.OUT_ERROR) errorState = 3;

            bool isReady = playState >= 2;
            // Built from columns: Udon does not write back a struct that is changed in place.
            Matrix4x4 data = new Matrix4x4(
                new Vector4(flags, dataVolume, 0f, stereoFull ? -stereoMode : stereoMode),
                new Vector4(playState, dataLive ? 0f : dataProgress, 0f, 0f),
                new Vector4(errorState, dataSpeed, 0f, 0f),
                new Vector4(isReady ? 1f : 0f, 0f, 0f, 0f));
            VRCShader.SetGlobalMatrix(idGlobalData, data);
        }

        private int EyeWidth()
        {
            bool sbs = stereoMode == AsoK.STEREO_SBS || stereoMode == AsoK.STEREO_SBS_SWAPPED;
            return stereoFull && sbs ? width / 2 : width;
        }

        private int EyeHeight()
        {
            bool ou = stereoMode == AsoK.STEREO_OU || stereoMode == AsoK.STEREO_OU_SWAPPED;
            return stereoFull && ou ? height / 2 : height;
        }

        private void Resize(CustomRenderTexture texture, int w, int h)
        {
            if (!Utilities.IsValid(texture) || w <= 0 || h <= 0) return;
            int longSide = Mathf.Max(w, h);
            if (longSide > MAX_SIDE)
            {
                float scale = MAX_SIDE;
                scale /= longSide;
                w = Mathf.Max(1, Mathf.RoundToInt(w * scale));
                h = Mathf.Max(1, Mathf.RoundToInt(h * scale));
            }
            if (texture.width == w && texture.height == h) return;
            texture.Release();
            texture.width = w;
            texture.height = h;
            texture.Create();
        }

        private void SetUpdateMode(CustomRenderTexture texture, bool realtime)
        {
            if (!Utilities.IsValid(texture)) return;
            CustomRenderTextureUpdateMode mode = realtime ? CustomRenderTextureUpdateMode.Realtime : CustomRenderTextureUpdateMode.OnDemand;
            if (texture.updateMode != mode) texture.updateMode = mode;
        }

        private void UpdateTextures()
        {
            if (Utilities.IsValid(outputTexture)) outputTexture.Update();
            if (Utilities.IsValid(rawTexture)) rawTexture.Update();
            if (publishGlobals && Utilities.IsValid(globalTexture)) globalTexture.Update();
        }

        private void UpdateGI()
        {
            int count = screenRenderers.Length;
            for (int i = 0; i < count; i++)
            {
                if (screenGI[i] && Utilities.IsValid(screenRenderers[i])) RendererExtensions.UpdateGIMaterials(screenRenderers[i]);
            }
        }

        private void ScheduleGI()
        {
            if (giPending || !HasGI()) return;
            giPending = true;
            float interval = giInterval > 0f ? giInterval : DEFAULT_GI_INTERVAL;
            SendCustomEventDelayedSeconds(nameof(_T_GI), Mathf.Max(interval, MIN_GI_INTERVAL));
        }

        private bool HasGI()
        {
            int count = screenGI.Length;
            for (int i = 0; i < count; i++)
            {
                if (screenGI[i]) return true;
            }
            return false;
        }

        private int FindScreen(Renderer renderer, int materialIndex)
        {
            int count = screenRenderers.Length;
            for (int i = 0; i < count; i++)
            {
                if (screenRenderers[i] == renderer && screenMaterialIndex[i] == materialIndex) return i;
            }
            return -1;
        }

        private void ResizeScreens(int count)
        {
            Renderer[] renderers = new Renderer[count];
            int[] materialIndex = new int[count];
            string[] textureProperty = new string[count];
            int[] textureId = new int[count];
            int[] mode = new int[count];
            int[] fit = new int[count];
            int[] kind = new int[count];
            float[] aspect = new float[count];
            bool[] gi = new bool[count];
            bool[] subtitles = new bool[count];
            for (int i = 0; i < count; i++)
            {
                fit[i] = AsoK.FIT_DEFAULT;
                if (i < screenRenderers.Length) renderers[i] = screenRenderers[i];
                if (screenMaterialIndex != null && i < screenMaterialIndex.Length) materialIndex[i] = screenMaterialIndex[i];
                if (screenTextureProperty != null && i < screenTextureProperty.Length) textureProperty[i] = screenTextureProperty[i];
                if (screenTextureId != null && i < screenTextureId.Length) textureId[i] = screenTextureId[i];
                if (screenMode != null && i < screenMode.Length) mode[i] = screenMode[i];
                if (screenFit != null && i < screenFit.Length) fit[i] = screenFit[i];
                if (screenKind != null && i < screenKind.Length) kind[i] = screenKind[i];
                if (screenAspect != null && i < screenAspect.Length) aspect[i] = screenAspect[i];
                if (screenGI != null && i < screenGI.Length) gi[i] = screenGI[i];
                if (screenSubtitles != null && i < screenSubtitles.Length) subtitles[i] = screenSubtitles[i];
            }
            screenRenderers = renderers;
            screenMaterialIndex = materialIndex;
            screenTextureProperty = textureProperty;
            screenTextureId = textureId;
            screenMode = mode;
            screenFit = fit;
            screenKind = kind;
            screenAspect = aspect;
            screenGI = gi;
            screenSubtitles = subtitles;
        }
    }
}
