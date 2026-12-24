# Screens and speakers

## Add a screen

Drop any object with a mesh on **Add a screen** on the tab **Screens** of the player, or add the component **Aso Screen** to it. A screen may lie anywhere in the scene. With more than one player, set **Player** on the screen or make it a child of the player.

| Setting | Meaning |
|---|---|
| Mode | **Direct** draws the video itself: the sharpest picture, with 3D and 360. It needs the material `asoyon Screen`. **Output Texture** puts the shared video texture into any material |
| Shape | **Flat** for a normal screen, **Sphere** for a dome that shows 360 video around the viewer |
| Fit | **Contain** shows bars, **Cover** cuts the edges, **Stretch** distorts. **Default** uses the setting of the player |
| Width divided by height | 0 measures the object. Set it when the picture looks squeezed, for example on a curved screen |
| Subtitles | Show subtitles on this screen |
| Light the room | Realtime GI. The scene has to use realtime global illumination, and it costs performance |

If your material reads the picture from a property other than `_MainTex`, set **Texture name** under **Advanced**.

A host turns on 3D and 360 for a video in the controls, under **Host** in the settings.

## The shared video texture

Lights, mirrors, other shaders and screens in the mode Output Texture read one texture.

- **Shape** and **Follow the video size** decide its size. By default it has 1080 lines.
- **Mipmaps** can stay on **Auto**.
- **Share with avatars** sets `_Udon_VideoTex` and `_Udon_VideoTex_ST`, which many avatars and shaders read. Only one player in a scene may do this.

To use your own pictures for standby, loading and errors, open **Pictures for waiting and errors**.

## More than one player

Add the second player with **GameObject > asoyon** and not with Ctrl+D. The menu gives it textures of its own. After a copy, the check offers **Make own copies**.

## More than one control panel

Drag the prefab `Controls` from `Packages/io.github.y0f.asoyon/Runtime/Prefabs/Parts` into the scene. With several players in the scene, set the **Player** of its component **Aso UI**.

## Speakers

Drop an Audio Source on **Add a speaker** on the tab **Audio**, or add the component **Aso Speaker** to it.

- **Used by** chooses the backends. VRChat has two, and each needs at least one speaker.
- **Channel** is what the speaker plays with AVPro: **Stereo Mix** for everything, **Left**, **Right**, or a number for surround sound. The Unity backend always sends its full sound.
- **Role** marks speakers for [AudioLink](integrations.md).

Distance and volume curves are set on the Audio Source and the VRC Spatial Audio Source. Viewers set their own volume, and can switch from sound in the room to the same sound everywhere with **Spatial audio**.

## Background music

Add the audio sources of your world music to **Music** on the tab **Audio**. They fade out while a video plays and return afterwards.
