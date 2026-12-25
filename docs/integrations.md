# Integrations

Open **Tools > asoyon > Set Up Integrations**. The window shows which packages are installed and what is still missing. **Set up** connects one of them, **Set up everything** all of them. Each run can be undone, and you can run it again after a change.

Install the packages first, from their own pages:

| Package | What it does with the player |
|---|---|
| [AudioLink](https://github.com/llealloo/audiolink) | Lights and shaders react to the sound |
| [LTCGI](https://github.com/PiMaker/ltcgi) | The screen lights the room and shows in reflections |
| [VRC Light Volumes](https://github.com/REDSIM/VRCLightVolumes) | The screen colours the light around it |
| [VRSL](https://github.com/AcChosen/VR-Stage-Lighting) | Stage lights follow the video or read DMX from it |

## AudioLink

The setup adds the AudioLink object if the scene has none, and connects the speakers of the player. AudioLink follows one player at a time.

A viewer who mutes the player also stops their AudioLink lights. **Keep lights moving when a viewer mutes** adds a nearly silent speaker that only AudioLink uses. It works for videos that play with AVPro, not for files on the Unity backend.

## LTCGI

The setup adds the LTCGI Controller, gives it the video texture and marks the largest flat screen as a light. Tick other screens in the window. On Quest and phones LTCGI works with one screen.

Only floors and walls with a shader that supports LTCGI show the light. A screen has to be a flat rectangle with four corners.

## VRC Light Volumes

The setup adds a manager if there is none and makes a light that follows the screen. **Create area light for this screen** in the inspector of a screen does the same for one screen.

Point lights cannot show a flat picture. Use a spot or area light. Version 1 of the package has no lights that show a picture; there the setup connects a Light Volume TVGI component that is already in the scene.

## VRSL

Add the VRSL control panel to the scene yourself. The setup then gives it the video texture. For DMX inside a video, also add one of the DMX reader prefabs of VRSL. The setup points it at the raw texture, which has the unchanged picture.

## Other shaders

With **Share with avatars** on the tab **Screens**, the player sets `_Udon_VideoTex` and `_Udon_VideoTex_ST` for every shader. On Quest and phones it does so only when a shader in the scene reads it. For a material of your own you can also use the output texture under **Render textures** on the same tab.

To react to the player from a script, see [Scripting](scripting.md).
