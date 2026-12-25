using System;
using System.Collections.Generic;
using System.Linq;
using Asoyon.Core;
using Asoyon.Editor;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using Object = UnityEngine.Object;

namespace Asoyon.Tests
{
    // The real prefab with a stand-in for the player.
    public abstract class AsoUiRig
    {
        protected const int Me = 1;
        protected const int Other = 2;

        protected AsoUiDouble twin;
        protected AsoUI ui;
        protected bool inVr;
        private readonly List<GameObject> made = new List<GameObject>();
        private Func<VRCPlayerApi> localBefore;
        private Func<VRCPlayerApi, bool> vrBefore;
        private Func<VRCPlayerApi, Vector3> positionBefore;

        [SetUp]
        public void MakePanel()
        {
            AsoUiText.Ensure();
            VRCPlayerApi me = AsoUiDouble.Join(Me, "Mirelle");
            AsoUiDouble.Join(Other, "Tomo_07");
            localBefore = Networking._LocalPlayer;
            vrBefore = VRCPlayerApi._IsUserInVR;
            Networking._LocalPlayer = () => me;
            VRCPlayerApi._IsUserInVR = _ => inVr;
            positionBefore = VRCPlayerApi._GetPosition;
            VRCPlayerApi._GetPosition = _ => Vector3.zero;
            inVr = false;
            twin = new AsoUiDouble();
            Playing();
            ui = Panel(AsoUiBuilder.ControlsPath);
            ui._Activate(AsoUI.LAYOUT_DESKTOP);
            Draw();
        }

        [TearDown]
        public void DropPanel()
        {
            foreach (GameObject one in made) Object.DestroyImmediate(one);
            made.Clear();
            twin.Dispose();
            AsoUiDouble.Everyone();
            Networking._LocalPlayer = localBefore;
            VRCPlayerApi._IsUserInVR = vrBefore;
            VRCPlayerApi._GetPosition = positionBefore;
        }

        protected AsoUI Panel(string path)
        {
            GameObject panel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            made.Add(panel);
            AsoUI copy = panel.GetComponent<AsoUI>();
            AsoUiExample.Connect(copy, twin);
            return copy;
        }

        protected void Playing()
        {
            twin["AsoPlayer.MediaId"] = 7;
            twin["AsoPlayer.Title"] = "Night ferry";
            twin["AsoPlayer.AddedBy"] = Other;
            twin["AsoPlayer.Phase"] = AsoK.PHASE_PLAYING;
            twin["AsoPlayer.LocalState"] = AsoK.L_PLAYING;
            twin["AsoPlayer.Position"] = 65f;
            twin["AsoPlayer.Duration"] = 200f;
        }

        protected void Queue(params int[] ids)
        {
            twin.Queue(ids.Select(id => new AsoUiDouble.Entry { id = id, title = "Entry " + id, addedBy = id % 2 == 0 ? Other : Me }).ToArray());
        }

        // A media change redraws everything.
        protected void Draw()
        {
            ui.OnAsoMediaChanged(twin.player);
            AsoUiExample.Settle(ui);
        }

        protected Button Key(int k)
        {
            return ui.keyButton[ui.Slot * AsoUI.K_COUNT + k];
        }

        protected bool Usable(int k)
        {
            AsoUiExample.Settle(ui);
            return Key(k).interactable;
        }

        protected bool Pending(int k)
        {
            AsoUiExample.Settle(ui);
            return ui.keyDot[ui.Slot * AsoUI.K_COUNT + k].enabled;
        }

        protected bool On(int k)
        {
            AsoUiExample.Settle(ui);
            return ui.keyMark[ui.Slot * AsoUI.K_COUNT + k].enabled;
        }

        protected string Text(int id)
        {
            AsoUiExample.Settle(ui);
            return ui.texts[ui.Slot * AsoUI.T_COUNT + id].text;
        }

        // The status is shown as one line, or as an icon with two lines.
        protected string Status()
        {
            AsoUiExample.Settle(ui);
            int at = ui.Slot * AsoUI.T_COUNT;
            TextMeshProUGUI two = ui.texts[at + AsoUI.T_STATUS_LONG];
            string shown = two != null && two.gameObject.activeSelf ? two.text : ui.texts[at + AsoUI.T_STATUS].text;
            return Words(shown).Replace("\u00A0", " ");
        }

        // Without the tag that makes a text bold.
        protected static string Words(string text)
        {
            return text.Replace("<font-weight=600>", "");
        }

        protected string Said(int id)
        {
            return twin.strings._Get(id);
        }

        protected string LastCall()
        {
            return twin.calls.Count == 0 ? "" : twin.calls[twin.calls.Count - 1];
        }

        protected AsoUIRow[] Rows(int pool)
        {
            AsoUiExample.Settle(ui);
            int at = ui.Slot * 2 + pool;
            return ui.poolRows.Skip(ui.poolStart[at]).Take(ui.poolStart[at + 1] - ui.poolStart[at]).Where(r => r.gameObject.activeSelf)
                .OrderByDescending(r => ((RectTransform)r.transform).anchoredPosition.y).ToArray();
        }

        protected void Type(int f, string link)
        {
            ui.field[ui.Slot * AsoUI.F_COUNT + f].SetUrl(new VRCUrl(link));
            ui._UI_LinkChanged();
            AsoUiExample.Settle(ui);
        }
    }
}
