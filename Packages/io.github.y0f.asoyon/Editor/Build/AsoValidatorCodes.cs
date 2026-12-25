// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;

namespace Asoyon.Editor
{
    // Never reuse a code number for something else.
    public static class AsoValidatorCodes
    {
        public const string Pages = "https://github.com/y0f/asoyon/blob/main/docs/codes.md#";

        public static readonly string[][] All =
        {
            new[] { "ASO0001", "A part of the player is missing" },
            new[] { "ASO0002", "The shared state is not sent the right way" },
            new[] { "ASO0003", "A video component is missing" },
            new[] { "ASO0004", "A backend has no speaker" },
            new[] { "ASO0005", "The scene needs exactly one load scheduler" },
            new[] { "ASO0006", "Two players share a video texture" },
            new[] { "ASO0007", "Two players share their video with avatars" },
            new[] { "ASO0008", "A video texture does not work" },
            new[] { "ASO0009", "Something belongs to no player" },
            new[] { "ASO0010", "Something else is on the Sync object" },
            new[] { "ASO0011", "A list has an empty line" },
            new[] { "ASO0012", "A direct screen has another material" },
            new[] { "ASO0013", "A setup component is left in the build" },
            new[] { "ASO0014", "The player is switched off" },
            new[] { "ASO0015", "Speed does not work on AVPro" },
            new[] { "ASO0016", "The build changed the scripts of the scene" },
            new[] { "ASO0017", "An area has no trigger" },
            new[] { "ASO0019", "A test script is in the scene" },
            new[] { "ASO0020", "A link is empty" },
            new[] { "ASO0021", "A link is too long" },
            new[] { "ASO0022", "A link is not secure" },
            new[] { "ASO0023", "Viewers must allow a site" },
            new[] { "ASO0024", "The player has very many videos" },
            new[] { "ASO0026", "A live stream is set to the Unity backend" },
            new[] { "ASO0027", "A subtitle file does not work" },
            new[] { "ASO0028", "A screen has no text for subtitles" },
            new[] { "ASO0030", "A name on the allowlist is empty or double" },
            new[] { "ASO0031", "Nobody can unlock in public and group instances" },
            new[] { "ASO0032", "A number is outside its limits" },
            new[] { "ASO0033", "Nobody can unlock the player" },
            new[] { "ASO0034", "A site in the link filter is no site name" },
            new[] { "ASO0040", "AudioLink does not hear the player" },
            new[] { "ASO0041", "LTCGI does not show the video" },
            new[] { "ASO0042", "The video has no mipmaps for LTCGI" },
            new[] { "ASO0043", "A light does not follow the video" },
            new[] { "ASO0044", "VRSL does not get the video" },
            new[] { "ASO0045", "The DMX screen shows no video" },
            new[] { "ASO0046", "Two players feed one AudioLink" },
            new[] { "ASO0047", "The video texture has another shape or size" },
            new[] { "ASO0050", "A text of the controls is unknown" },
            new[] { "ASO0051", "A language has letters the font cannot draw" },
            new[] { "ASO0052", "Subtitles have letters the font cannot draw" },
            new[] { "ASO0053", "The colours are hard to read" },
            new[] { "ASO0054", "Letters of other fonts lose their outline" },
            new[] { "ASO0055", "The fonts of VRChat are not used" },
            new[] { "ASO0060", "This VRChat SDK was not tested" },
            new[] { "ASO0062", "Another video player is in the scene" },
        };

        public static string Title(string code)
        {
            string[] entry = Array.Find(All, item => item[0] == code);
            return entry != null ? entry[1] : code;
        }

        public static string Page(string code)
        {
            return Pages + code.ToLowerInvariant();
        }
    }
}
