// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using Asoyon.Core;
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Data;
using VRC.SDK3.Persistence;
using VRC.SDKBase;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoPrefs : UdonSharpBehaviour
    {
        public const int SCHEMA = 1;
        public const float WRITE_DELAY = 2f;
        public const string EVENT_RESTORED = "_OnAsoPrefsRestored";
        public const string EVENT_COLOURS = "_OnAsoColoursChanged";

        public const string KEY_VERSION = "v";
        public const string KEY_VOLUME = "vol";
        public const string KEY_MUTE = "mute";
        public const string KEY_OFFSET = "offset";
        public const string KEY_BACKEND = "backend";
        public const string KEY_RESOLUTION = "res";
        public const string KEY_LOW_LATENCY = "lowlat";
        public const string KEY_URL_CHOICE = "url";
        public const string KEY_SPATIAL = "spatial";
        public const string KEY_BRIGHTNESS = "bright";
        public const string KEY_LANG = "lang";
        public const string KEY_SUB_ON = "sub.on";
        public const string KEY_SUB_LANG = "sub.lang";
        public const string KEY_SUB_SIZE = "sub.size";
        public const string KEY_SUB_OFFSET = "sub.offset";
        public const string KEY_SUB_ATTACH = "sub.attach";
        public const string KEY_SUB_HIDE_VIEWER = "sub.hideviewer";
        public const string KEY_UI_REMOTE = "ui.remote";
        public const string KEY_UI_COLOURS = "ui.colours";

        public string scope;
        public UdonSharpBehaviour[] subscribers;

        // Every value read or set in this session, because PlayerData may not return a value that was just written.
        private DataDictionary values;
        private DataDictionary dirty;
        private string prefix;
        private VRCPlayerApi local;
        private bool restored;
        private bool timerRunning;
        private float writeAt;

        public bool Restored
        {
            get { return restored; }
        }

        public float _GetFloat(string key, float fallback)
        {
            DataToken token;
            return Read(key, TokenType.Float, out token) ? token.Float : fallback;
        }

        public bool _GetBool(string key, bool fallback)
        {
            DataToken token;
            return Read(key, TokenType.Boolean, out token) ? token.Boolean : fallback;
        }

        public int _GetInt(string key, int fallback)
        {
            DataToken token;
            return Read(key, TokenType.Int, out token) ? token.Int : fallback;
        }

        public string _GetString(string key, string fallback)
        {
            DataToken token;
            return Read(key, TokenType.String, out token) ? token.String : fallback;
        }

        public void _SetFloat(string key, float value)
        {
            if (!AsoNum.IsFinite(value)) return;
            DataToken token;
            if (Read(key, TokenType.Float, out token) && token.Float == value) return;
            Put(key, new DataToken(value));
        }

        public void _SetBool(string key, bool value)
        {
            DataToken token;
            if (Read(key, TokenType.Boolean, out token) && token.Boolean == value) return;
            Put(key, new DataToken(value));
        }

        public void _SetInt(string key, int value)
        {
            DataToken token;
            if (Read(key, TokenType.Int, out token) && token.Int == value) return;
            Put(key, new DataToken(value));
        }

        public void _SetString(string key, string value)
        {
            if (value == null) value = "";
            DataToken token;
            if (Read(key, TokenType.String, out token) && token.String == value) return;
            Put(key, new DataToken(value));
        }

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (restored || !Utilities.IsValid(player) || !player.isLocal) return;
            EnsureInit();
            local = player;
            restored = true;
            if (dirty.Count > 0) Arm(WRITE_DELAY);
            Tell(EVENT_RESTORED);
        }

        public void _SetColours(int choice)
        {
            _SetInt(KEY_UI_COLOURS, choice);
            Tell(EVENT_COLOURS);
        }

        public void _T_Write()
        {
            timerRunning = false;
            if (!restored || dirty.Count == 0) return;
            float wait = writeAt - Time.realtimeSinceStartup;
            if (wait > 0.05f)
            {
                Arm(wait);
                return;
            }
            Write();
        }

        private void Tell(string happened)
        {
            if (subscribers == null) return;
            for (int i = 0; i < subscribers.Length; i++)
            {
                if (Utilities.IsValid(subscribers[i])) subscribers[i].SendCustomEvent(happened);
            }
        }

        private void EnsureInit()
        {
            if (values != null) return;
            values = new DataDictionary();
            dirty = new DataDictionary();
            prefix = "aso:" + scope;
        }

        private bool Read(string key, TokenType type, out DataToken token)
        {
            EnsureInit();
            if (values.TryGetValue(key, out token)) return token.TokenType == type;
            if (!restored) return false;
            string stored = prefix + key;
            if (type == TokenType.Float)
            {
                float f;
                if (!PlayerData.TryGetFloat(local, stored, out f) || !AsoNum.IsFinite(f)) return false;
                token = new DataToken(f);
            }
            else if (type == TokenType.Boolean)
            {
                bool b;
                if (!PlayerData.TryGetBool(local, stored, out b)) return false;
                token = new DataToken(b);
            }
            else if (type == TokenType.Int)
            {
                int n;
                if (!PlayerData.TryGetInt(local, stored, out n)) return false;
                token = new DataToken(n);
            }
            else
            {
                string s;
                if (!PlayerData.TryGetString(local, stored, out s) || s == null) return false;
                token = new DataToken(s);
            }
            values.SetValue(key, token);
            return true;
        }

        private void Put(string key, DataToken token)
        {
            values.SetValue(key, token);
            dirty.SetValue(key, true);
            writeAt = Time.realtimeSinceStartup + WRITE_DELAY;
            if (restored) Arm(WRITE_DELAY);
        }

        private void Arm(float delay)
        {
            if (timerRunning) return;
            timerRunning = true;
            SendCustomEventDelayedSeconds(nameof(_T_Write), delay);
        }

        private void Write()
        {
            DataList keys = dirty.GetKeys();
            for (int i = 0; i < keys.Count; i++)
            {
                DataToken key;
                DataToken token;
                if (!keys.TryGetValue(i, out key) || !values.TryGetValue(key, out token)) continue;
                string stored = prefix + key.String;
                if (token.TokenType == TokenType.Float) PlayerData.SetFloat(stored, token.Float);
                else if (token.TokenType == TokenType.Boolean) PlayerData.SetBool(stored, token.Boolean);
                else if (token.TokenType == TokenType.Int) PlayerData.SetInt(stored, token.Int);
                else PlayerData.SetString(stored, token.String);
            }
            dirty.Clear();

            string versionKey = prefix + KEY_VERSION;
            int version;
            if (!PlayerData.TryGetInt(local, versionKey, out version) || version < SCHEMA) PlayerData.SetInt(versionKey, SCHEMA);
        }
    }
}
