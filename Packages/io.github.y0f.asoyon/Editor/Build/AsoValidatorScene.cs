// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // Scene data collected once per run, and the findings. The non-readonly fields are project facts that tests replace.
    public sealed class AsoValidatorScene
    {
        public readonly Scene Scene;
        public readonly bool Mobile;
        public readonly List<AsoPlayerParts> Players;
        public readonly List<MonoBehaviour> Behaviours;
        public readonly List<AsoScreen> Screens;
        public readonly List<AsoSpeaker> Speakers;
        public readonly List<AsoFinding> Findings = new List<AsoFinding>();

        public bool AVProStub = AsoAVProStubInstaller.Present;
        public string Sdk = SdkVersion();
        public string Texts = AsoLocFiles.LocalizationPath;
        // Not TMP_Settings.instance: it opens an import window in a project without the asset.
        public TMP_Settings TextSettings = Resources.Load<TMP_Settings>("TMP Settings");

        public AsoValidatorScene(Scene scene, BuildTarget target)
        {
            Scene = scene;
            Mobile = target == BuildTarget.Android || target == BuildTarget.iOS;
            Behaviours = AsoSceneProcessor.InScene<MonoBehaviour>(scene).Where(behaviour => behaviour != null).ToList();
            Players = Behaviours.OfType<AsoConfig>().Select(config => new AsoPlayerParts(config)).ToList();
            Screens = Behaviours.OfType<AsoScreen>().ToList();
            Speakers = Behaviours.OfType<AsoSpeaker>().ToList();
        }

        public AsoConfig First => Players[0].Config;

        // Same order as AsoSceneLinks: reference, parent player, only player.
        public AsoConfig Owner(Component item, AsoConfig reference)
        {
            AsoConfig owner = reference != null ? reference : item.GetComponentInParent<AsoConfig>(true);
            if (owner == null && Players.Count == 1) owner = First;
            return owner != null && Players.Any(parts => parts.Config == owner) ? owner : null;
        }

        public AsoConfig Owner(Component item, AsoPlayer reference)
        {
            if (reference == null) return Owner(item, (AsoConfig)null);
            return Players.Where(parts => parts.Player == reference).Select(parts => parts.Config).FirstOrDefault();
        }

        public IEnumerable<AsoScreen> ScreensOf(AsoConfig player)
        {
            return Screens.Where(screen => Owner(screen, screen.config) == player);
        }

        public IEnumerable<AsoSpeaker> SpeakersOf(AsoConfig player)
        {
            return Speakers.Where(speaker => Owner(speaker, speaker.config) == player);
        }

        public IEnumerable<AsoUI> PanelsOf(AsoConfig player)
        {
            return Behaviours.OfType<AsoUI>().Where(panel => Owner(panel, panel.player) == player);
        }

        public void Error(string code, AsoConfigTab tab, AsoConfig player, Object target, string message, string label = null, Action fix = null)
        {
            Report(code, MessageType.Error, tab, player, target, message, label, fix);
        }

        public void Warn(string code, AsoConfigTab tab, AsoConfig player, Object target, string message, string label = null, Action fix = null)
        {
            Report(code, MessageType.Warning, tab, player, target, message, label, fix);
        }

        public void Report(string code, MessageType severity, AsoConfigTab tab, AsoConfig player, Object target, string message, string label = null, Action fix = null)
        {
            Findings.Add(new AsoFinding { Code = code, Severity = severity, Tab = tab, Player = player, Target = target, Message = message, FixLabel = label, Fix = fix });
        }

        private static string SdkVersion()
        {
            UnityEditor.PackageManager.PackageInfo package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.vrchat.worlds");
            return package != null ? package.version : "";
        }
    }
}
