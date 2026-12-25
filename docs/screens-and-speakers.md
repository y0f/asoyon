# Screens and speakers

## Add a screen

Drop any object with a mesh on **Add a screen** on the tab **Screens** of the player, or add the component **Aso Screen** to it. A screen may lie anywhere in the scene. With more than one player, set **Player** on the screen or make it a child of the player.

On the tab **Screens**, an object with a default material of Unity gets the asoyon screen material and the mode **Direct**. A material of your own stays, in the mode **Output Texture**.

| Setting | Meaning |
|---|---|
| Mode | **Direct** draws the video itself: the sharpest picture, with 3D and 360. It needs one of the `asoyon Screen` materials. **Output Texture** puts the shared video texture into any material |
| Shape | **Flat** for a normal screen, **Sphere** for a dome that shows 360 video around the viewer |
| Fit | **Contain** shows bars, **Cover** cuts the edges, **Stretch** distorts. **Default** uses the setting of the player. Only in the mode Direct |
| Width divided by height | For a flat screen. 0 measures the object. Set it when the picture looks squeezed, for example on a curved screen |
| Subtitles | Show subtitles on this screen |
| Readable in mirrors | Turns the picture and the subtitles around in a mirror, so that text can be read. In the mode Output Texture and on a sphere only the subtitles turn |
| Light the room | Realtime GI. The scene has to use realtime global illumination, and it costs performance |

If your material reads the picture from a property other than `_MainTex`, set **Texture name** under **Advanced**.

A host turns on 3D and 360 for a video in the controls, under **Host** in the settings.

## The shared video texture

Lights, mirrors, other shaders and screens in the mode Output Texture read one texture. Its settings are on the tab **Screens** of the player.

- **Shape** and **Follow the video size** decide its size. By default it has 1080 lines.
- **Mipmaps** can stay on **Auto**.
- The texture is redrawn every frame only while something reads it: an object in the scene, a script or the fullscreen view. Turn on **Always update** if something that you add at runtime shows a still picture.
- **Share with avatars** sets `_Udon_VideoTex` and `_Udon_VideoTex_ST`, which many avatars and shaders read. Only one player in a scene may do this. Avatars on Quest and phones cannot read it, so there it is on only when a shader in the scene reads it. **Also on Quest and phones** turns it on for shaders that you add at runtime.

To use your own pictures for standby, loading and errors, open **Pictures for waiting and errors**.

## More than one player

Add the second player with **GameObject > asoyon** and not with Ctrl+D. The menu gives it textures of its own. After a copy, the check offers **Make own copies**.

## A player per room

In a world with several rooms, a viewer needs to load only the video of the room they are in. Give the room an object with a collider, turn on **Is Trigger** and add the component **Aso Area**. With more than one player in the scene, set its **Player** or make it a child of the player.

A viewer outside loads nothing and sees the standby picture. On entering, the video joins at the shared position. The queue goes on without the viewers outside, and nobody waits for them. While everyone is outside, a video whose length is not known yet waits, and it starts when the first viewer enters.

A player can have several areas: a viewer inside any of them loads the video. Give each area one collider. For a room that one collider cannot cover, add an area per collider. An area that is switched off while the world runs counts as empty. An area without a collider that has **Is Trigger** on stops the build with [ASO0017](codes.md#aso0017).

## More than one control panel

Drag the prefab `Controls` from `Packages/io.github.y0f.asoyon/Runtime/Prefabs/Parts` into the scene. With several players in the scene, set the **Player** of its component **Aso UI**.

## Speakers

Drop an Audio Source on **Add a speaker** on the tab **Audio**, or add the component **Aso Speaker** to it.

- **Used by** chooses the backends. VRChat has two, and each needs at least one speaker.
- **Channel** is what the speaker plays with AVPro: **Stereo Mix** for everything, **Left**, **Right**, or **Three** to **Eight** for surround sound. The Unity backend always sends its full sound.
- **Role** marks speakers for [AudioLink](integrations.md).
- **Level** makes a speaker quieter than the others. The volume of the Audio Source itself is not used.

Distance and volume curves are set on the Audio Source and the VRC Spatial Audio Source. Viewers set their own volume, and can switch from sound in the room to the same sound everywhere with **Spatial audio**.

## Background music

Add the audio sources of your world music to **Music** on the tab **Audio**. They fade out while a viewer can hear a video and return afterwards. They keep playing for a viewer who muted the video or stands out of reach of the speakers.
