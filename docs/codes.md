# Error codes

asoyon checks your scene when you choose **Tools > asoyon > Validate Scene** and before every build. Each message has one of these codes.

## ASO0001

**A part of the player is missing.** Error. The build stops.

The player is made of objects with fixed names: Sync, Backends, Output, Audio, Content, Subtitles, Prefs, Strings and Diagnostics. One of them, or a script on it, was deleted or renamed, or a script lost its Udon Behaviour.

**What to do:** Press **Restore**. It brings back what is missing from the asoyon prefab and leaves your settings and your other objects alone.

To hide something, switch it off or move it. Do not delete it.

## ASO0002

**The shared state is not sent the right way.** Error. The build stops.

The scripts on the object `Sync` keep everyone at the same moment of the video. They send their state with the sync method Manual. Another method overwrites that state or sends it too often.

**What to do:** Press **Set to Manual**.

## ASO0003

**A video component is missing.** Error. The build stops.

A video backend needs the video component of the VRChat SDK, a mesh renderer and an animator. For AVPro also a VRC AVPro Video Screen. Without them the player hears about a video but cannot show it.

**What to do:** Press **Restore**. The missing component comes back as it is in the asoyon prefab.

## ASO0004

**A backend has no speaker.** Error. The build stops.

VRChat has two video backends, and each sends its sound to its own speakers. No speaker of this player is set to the backend in the message, so its videos are silent.

**What to do:** Press **Add default speakers**, or select one of your speakers and tick the backend in its Aso Speaker component.

## ASO0005

**The scene needs exactly one load scheduler.** Error. The build stops.

VRChat allows each viewer to load one video every five seconds, for the whole world together. One object, `AsoyonScheduler`, hands out those turns. Without it no video loads. With two of them the loads get in each other's way and fail with a rate limit.

**What to do:** Press the button. It creates the object, keeps one of several, or switches it on. Leave the object in the scene when you copy or delete players.

## ASO0006

**Two players share a video texture.** Error. The build stops.

Two players draw into the same render texture. Screens, mirrors and lights of one player then show the video of the other. It happens when you copy a player with Ctrl+D.

**What to do:** Press **Make own copies**. The second player gets textures of its own in `Assets/AsoyonData`. To avoid it, add players with **GameObject > asoyon**.

## ASO0007

**Two players share their video with avatars.** Error. The build stops.

Many avatars and shaders read the video from one shared place, `_Udon_VideoTex`. Two players write to it, so the picture jumps between them.

**What to do:** Press **Keep the first**, or choose the player yourself: turn off **Share with avatars** on the tab Screens of the others.

## ASO0008

**A video texture does not work.** Error. The build stops.

The player draws the video into Custom Render Textures. One of them was deleted, or uses a material with another shader, and stays black.

**What to do:** Press **Use the default** to go back to the texture of the package. If you need your own texture, copy one of the textures of the package and its material.

## ASO0009

**Something belongs to no player.** Error. The build stops.

A screen, speaker, control panel, Aso Area or Aso Graph Bridge does not know which player it belongs to. With one player in the scene it finds that player by itself. With more players you have to choose.

**What to do:** Press **Select** and set the player in the inspector, or make the object a child of the player.

## ASO0010

**Something else is on the Sync object.** Error. The build stops.

The object `Sync` belongs to the player alone. Everything on one object shares one owner in VRChat. Another synced script or a VRC Object Sync there takes that ownership away, and then nobody can control the video. An Aso Graph Bridge also needs an object of its own.

**What to do:** Move the other component to its own object. If the player should move or be picked up, put the VRC Object Sync on the parent. Remove a second Aso Config if there is one.

## ASO0011

**A list has an empty line.** Error if a script that was there is missing. Otherwise a warning.

A list on the tab Integrations has an empty line. The build leaves it out. If a script was deleted, the player would run without it, so the build stops.

**What to do:** Press **Remove empty lines**, or fill the line with the right script.

## ASO0012

**A direct screen has another material.** Warning. The build goes on.

A screen in the mode Direct needs the asoyon screen material. This one has a material with another shader and will not show the video.

**What to do:** Press **Use Output Texture** to keep your material. Then the material has to read the shared video texture. Or give the screen the material `asoyon Screen`.

## ASO0013

**A setup component is left in the build.** Error. The build stops.

The components you set up, such as Aso Config, are only for the editor. During the build asoyon copies their settings and removes them. One was left over, because something added it after that step.

**What to do:** Look for an editor script or package that creates objects during the build, and create the asoyon objects before it. If you have no such script, please report it.

## ASO0014

**The player is switched off.** Warning. The build goes on.

The player is switched off in the saved scene. VRChat gives objects that start switched off their state late, so someone who joins may see nothing until the next change.

**What to do:** Press **Switch it on**. To hide a player or to stop it for one visitor, toggle its screens, speakers and controls and leave the object `Sync` on. An object that is off sends nothing to the others: when the visitor who runs the player switches it off, another visitor has to take over first.

## ASO0015

**Speed does not work on AVPro.** Warning. The build goes on.

The SDK has no script for AVPro in the editor. asoyon needs a small file for it to change the speed of a video in the finished world. Without the file everything plays, at normal speed.

**What to do:** Press **Install**.

## ASO0016

**The build changed the scripts of the scene.** Error. The build stops.

During the build the number of scripts in the scene changed in a way that asoyon did not do. The world could then behave differently for some viewers.

**What to do:** Build again. If it returns, look for an editor script or package that adds or removes Udon scripts during the build. If you have none, please report it.

## ASO0017

**An area has no trigger.** Error. The build stops.

An Aso Area notices a viewer who walks into a collider on the same object that has **Is Trigger** on. This area has no collider, or only solid ones, so it would notice nobody.

In a world that was built anyway, such an area keeps nobody out: the player loads the video for every viewer, as it does without areas.

**What to do:** Press **Turn on Is Trigger**. If the object has no collider, add one that covers the room, such as a Box Collider, and turn on **Is Trigger**.

## ASO0019

**A test script is in the scene.** Error. The build stops.

This script is for testing asoyon itself. It is not part of a world build.

**What to do:** Press **Remove**.

## ASO0020

**A link is empty.** Error. The build stops.

A video in a playlist, or the link the player starts with, has no address.

**What to do:** Press the button to open it and paste the link, or remove the line.

## ASO0021

**A link is too long.** Error. The build stops.

The link is longer than the player sends to others. The usual limit is 512 characters, and 256 for subtitles.

**What to do:** Press the button to open it and use a shorter link. Often everything after the video id can go. If you need long links, raise **Longest link** on the tab Advanced.

## ASO0022

**A link is not secure.** Error on Android and iOS if neither of the two links starts with `https://`. Otherwise a warning.

The link starts with `http://`. Quest and phones refuse such links. On PC they work.

**What to do:** Use a link that starts with `https://`. If the site has none, enter another one in **Link for Quest and phones**.

## ASO0023

**Viewers must allow a site.** Warning. The build goes on.

VRChat has a list of sites that everyone may load. This link leads to another site. Viewers then have to turn on **Allow Untrusted URLs** in their settings, and in public instances even that is not enough by itself.

**What to do:**

1. Press the button to copy the names of the sites.
2. Open your world on vrchat.com and add them to the allowed domains.

Or move the videos to a site that VRChat trusts, such as YouTube, Vimeo or VRCDN.

## ASO0024

**The player has very many videos.** Warning. The build goes on.

Every video of a playlist is stored in the world. With more than 5,000 the world gets larger, and joining takes longer.

**What to do:** Remove videos nobody picks, or spread the lists over more worlds.

## ASO0026

**A live stream is set to the Unity backend.** Warning. The build goes on.

Links with `rtsp://`, `rtspt://` or `rtmp://` are live streams. The Unity backend cannot play them.

**What to do:** Press **Set to AVPro**, or set the backend of the video to Auto.

## ASO0027

**A subtitle file does not work.** Error. The build stops.

A subtitle file is missing, is larger than 512 KB, is not UTF-8 text, or has no line with a time in it.

**What to do:** Drop the original `.srt` or `.vtt` file on the subtitle again. asoyon then converts it to text it can read. Check in a text editor that it has lines such as `00:00:01,000 --> 00:00:04,000`. An empty line can simply be removed.

## ASO0028

**A screen has no text for subtitles.** Warning. The build goes on.

Your playlists have subtitles, but this screen has no text object to show them on.

**What to do:** Press **Add it**, or turn off **Subtitles** on the screen.

## ASO0030

**A name on the allowlist is empty or double.** Warning. The build goes on.

The list of trusted names has an empty line or the same name twice. Someone may have been forgotten.

**What to do:** Press **Clean up** and check that everyone is on the list. The names must be written exactly as VRChat shows them.

## ASO0031

**Nobody can unlock in public and group instances.** Warning. The build goes on.

Only the owner of the instance can lock and unlock the player. Public and group instances have no owner, so there nobody can.

**What to do:** Open the tab Permissions and add your VRChat name to the allowlist, or let the instance master do it: turn on **Instance master** and set **Who can lock and unlock** to Master.

## ASO0032

**A number is outside its limits.** Error. The build stops.

A setting has a value that the player does not support, or the longest links together do not fit in what the player can send. A script or an old version may have written it.

**What to do:** Press **Bring within limits**, then check the tab Advanced and the speeds on the tab Playback.

## ASO0033

**Nobody can unlock the player.** Warning. The build goes on.

The player starts locked, and with these settings nobody who joins can unlock it.

**What to do:** Open the tab Permissions and add your VRChat name to the allowlist, or lower **Who can lock and unlock**.

## ASO0034

**A site in the link filter is no site name.** Error. The build stops.

The filter compares the name of a site. This line is not such a name, for example because it is a whole link, so it matches nothing.

**What to do:** Press the button to use the suggested name. Write `youtube.com` for one site, or `*.youtube.com` for everything below it.

## ASO0040

**AudioLink does not hear the player.** Warning. The build goes on.

AudioLink is in the scene but no player is connected to it. Shaders and lights that follow the music stay still.

**What to do:** Press **Connect**. The player then gives its sound to AudioLink. If AudioLink should follow something else, leave it as it is.

## ASO0041

**LTCGI does not show the video.** Warning. The build goes on.

LTCGI gets its video from another texture than the one of the player, so floors and walls do not reflect the video.

**What to do:** Press **Connect**. If LTCGI should show something else, leave it as it is.

## ASO0042

**The video has no mipmaps for LTCGI.** Error on Android and iOS, warning on PC with Fast Sampling.

LTCGI reads small versions of the video, the mipmaps, to blur a reflection. The video texture has none, so reflections flicker and look sharp where they should be soft.

**What to do:** Press **Turn on mipmaps**.

## ASO0043

**A light does not follow the video.** Error. The build stops.

A Light Volumes light takes its colours from the video, but the option to follow changes is off. It would keep the colours of the first moment.

**What to do:** Press **Follow the video**.

## ASO0044

**VRSL does not get the video.** Warning. The build goes on.

The VRSL control panel can give lights the colours of the video, but it has no video texture.

**What to do:** Press **Connect**. If you do not use this in VRSL, leave it as it is.

## ASO0045

**The DMX screen shows no video.** Error. The build stops.

VRSL reads DMX from an unchanged picture of the video, the raw texture. The DMX screen shows another texture, for example after a player got textures of its own.

**What to do:** Press **Connect**. With more than one player, check that the DMX screen shows the player that plays the DMX video.

## ASO0046

**Two players feed one AudioLink.** Warning. The build goes on.

Two or more players are connected to the same AudioLink. It can hear one of them, so the others do nothing.

**What to do:** Press **Pick this one** at the player that AudioLink should follow.

## ASO0047

**The video texture has another shape or size.** Warning. The build goes on.

Screens in the mode Output Texture, lights and mirrors share one texture. Its size or its mipmaps do not fit the settings, or a screen has another shape than the texture. The picture is then stretched or less sharp, or the texture costs more than it has to.

**What to do:** Press **Apply** to change the texture. If a single screen has another shape, set it to Direct.

## ASO0050

**A text of the controls is unknown.** Error. The build stops.

A text of the controls is missing or unknown, or the files with the texts are damaged.

**What to do:** If the message names an object, select it and choose a text that exists. Otherwise install the package again in the Creator Companion.

## ASO0051

**A language has letters the font cannot draw.** Warning. The build goes on.

The controls use a font that lacks letters of a language you switched on. Viewers with that language see empty boxes.

**What to do:** Give the texts of the controls the fonts of asoyon again, add a fallback font to yours, or switch the language off on the tab Subtitles.

## ASO0052

**Subtitles have letters the font cannot draw.** Error. The build stops.

Your subtitles use letters that the font of the player does not have. asoyon brings the common letters of its languages. Rare characters are left out to keep the package small.

**What to do:**

1. Drop a font that has the letters into the project, as `.ttf` or `.otf`. Noto Sans CJK is free and has almost all Japanese, Chinese and Korean characters.
2. Press **Make a font**, pick it and press the button.

asoyon makes a small font of only the missing letters in `Assets/AsoyonData/Fonts`. Subtitles that viewers bring themselves are not checked: a letter without a picture shows as a dot, with a short notice.

## ASO0053

**The colours are hard to read.** Warning. The build goes on.

Two of the colours you picked are close to each other, so text or buttons are hard to see.

**What to do:** Open the tab Appearance and move the text and the background further apart, or press one of the presets, such as **Grayish black**.

## ASO0054

**Letters of other fonts lose their outline.** Warning. The build goes on.

TextMesh Pro takes letters that a font lacks from another font. With **Match Material Presets** off, those letters lose the outline. This concerns Japanese, Chinese, Korean and Thai subtitles.

**What to do:** Press **Turn it on**. It is a setting of the whole project, under **Edit > Project Settings > TextMesh Pro > Settings**.

## ASO0055

**The fonts of VRChat are not used.** Warning. The build goes on.

VRChat has fonts for almost every script and uses them for letters that your fonts lack. It does so only while the list **Fallback Font Assets** in the TextMesh Pro settings is empty. Subtitles that visitors add by link can otherwise miss letters, for example in Japanese, Chinese or Korean.

**What to do:** Press **Empty the list**. It is a setting of the whole project, under **Edit > Project Settings > TextMesh Pro > Settings**. If other texts of your world need those fonts, add them as fallbacks to the font of those texts instead.

## ASO0060

**This VRChat SDK was not tested.** Error with an SDK before 3.10.7, warning from 3.11.

asoyon was made for the VRChat Worlds SDK 3.10.7 and later versions of 3.10. Older ones lack functions it needs. Newer ones were not tested.

**What to do:** Open the project in the Creator Companion and update the Worlds SDK or asoyon. If you use a newer SDK, test your world before you publish it.

## ASO0062

**Another video player is in the scene.** Warning. The build goes on.

Another video player is active in the scene. VRChat counts the loads of all players together, one in five seconds, and the other player does not wait for the turn of asoyon. Both can fail with a rate limit.

**What to do:** Remove the other player or switch it off. If you keep both, do not start them at the same time.
