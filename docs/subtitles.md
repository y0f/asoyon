# Subtitles

asoyon reads SubRip (`.srt`) and WebVTT (`.vtt`).

## Add files to a video

1. Open **Tools > asoyon > Playlist Editor** and select a video.
2. Drop the files on **Drop .srt or .vtt files here**.
3. Check the language code of each file, such as `en` or `ja`. A name like `film.ja.srt` fills it in.

The text becomes part of the world. It works on every device, without a download and without **Allow Untrusted URLs**.

If the preview is garbled, the file is not UTF-8. Choose the encoding above the preview until it reads well.

A file from outside the project is copied to `Assets/AsoyonData/Subtitles`. After you edit the file in the project, press **Read again**.

## Add a link to a video

**Add link** stores the address of a subtitle file instead. Each viewer downloads it. The file has to be UTF-8. VRChat loads text for everyone from GitHub Pages, GitHub Gist, Pastebin, VRCDN and Disbridge. For any other site a viewer needs **Allow Untrusted URLs**.

## Subtitles from viewers

Whoever added the current video can add a link to a subtitle file in the controls. So can anyone who can unlock the player. **Add subtitles** under **Every action** on the tab [**Permissions**](permissions.md) changes that level. A video holds four links, counting the links from its playlist. Links from viewers appear in the list of tracks with the name of the person who added them, and load only for a viewer who picks them. **Hide viewer subtitles** removes them from a viewer's list.

## What viewers see

- **On from the start** on the tab **Subtitles** turns subtitles on for everyone at first. Each viewer can switch them off.
- The player picks the track in the viewer's language from the tracks of the playlist. The viewer can choose another.
- **Size** and **Subtitle offset** (up to 10 seconds either way) are personal. In VR, **Attach to view** keeps the text in front of the viewer.

A flat screen added on the tab **Screens** gets its text for subtitles by itself. If you added the component **Aso Screen** by hand, press **Add it** in its inspector.

## Limits

- 512 KB per file in a playlist. A larger file stops the build with [ASO0027](codes.md#aso0027).
- 524,288 characters per file from a link. The rest is cut, with a notice.
- 5,000 lines of dialogue per file. The rest is cut, with a notice.
- A line of dialogue shows at most three rows and 200 characters.
- Bold, italic and underline are kept. Positions, colours and other styles are ignored.
- Right-to-left languages such as Arabic and Hebrew are not supported.
- Live streams have no subtitles.
- The packaged fonts hold Latin, Greek, Cyrillic, kana and Thai letters. Of kanji, Chinese characters and hangul they hold only those that the controls use. If one of your files needs other letters, the check stops the build with [ASO0052](codes.md#aso0052). Its button **Make a font** makes one from a font file that you add to the project.
