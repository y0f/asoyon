# Permissions

All settings are on the tab **Permissions** of the player.

## Levels

From low to high. A person has the highest level that fits.

| Level | Who |
|---|---|
| Everyone | Every player |
| Granted | Someone who was given control in the instance. At most 16 people, until they leave or it is taken back |
| Master | The instance master, the person who has been there longest |
| Instance Owner | The person who opened the instance. Public and group instances have none |
| Allowlist | The VRChat display names in **Allowlist** |

Write allowlist names exactly as VRChat shows them, with the same capitals. Someone who changes their display name has to be entered again.

Turn off **Instance master** or **Instance owner** and that person no longer gets the level.

## The lock

Unlocked, everyone can control the player. Locked, only people at the level of **Who can lock and unlock** and above can, and the people who were given control. The default is Master.

- **Locked at the start** locks the player when an instance opens.
- **Others can still queue** lets everyone add videos while it is locked.

The lock does not touch a viewer's own settings, such as volume and subtitles.

If only the instance owner can unlock, nobody can in a public or group instance. Add your own name to the allowlist for those.

## What each level may do

| Action | Unlocked | Locked |
|---|---|---|
| Play, pause, seek, speed, A-B loop, next and previous, stop, repeat, shuffle, 3D and 360, backend | Everyone | Control level |
| Add to the queue | Everyone | Control level, or everyone with **Others can still queue** |
| Remove your own queue entry | Everyone | Everyone |
| Remove other entries, reorder or clear the queue | Control level | Control level |
| Add or remove subtitles, change the title | Whoever added the video, or lock level | The same |
| Lock and unlock, reload for everyone | Lock level | Lock level |
| Start a video again that failed for everyone | Everyone | Control level |
| Give someone control | **Who can give control**, by default Master | The same |
| Roll call | **Who can check viewers**, by default Master | The same |

"Lock level" is what you chose under **Who can lock and unlock**. "Control level" is Granted. If **Who can give control** is lower than the lock level, the control level is the lock level, so nobody can hand out more than they have.

**Every action** at the bottom of the tab lists all 24 actions, each with a level for unlocked and for locked. A level marked **(auto)** follows the settings above. Choose **Default** to put a changed level back.

## Limits on links

**Filter** checks the site of every link a viewer enters, subtitle links too:

- **Off** accepts every link. This is the default.
- **Allow List** accepts only the sites under **Sites**.
- **Block List** refuses them.

`youtube.com` matches only that name, not `www.youtube.com`. `*.youtube.com` matches the name and everything below it. The filter sees the link that was entered. A short link or a redirect on an allowed site can still lead somewhere else.

For the queue, set **Per person** on the tab **Playback** to limit how many videos one person can have waiting.

## How far this goes

Every request is checked by the client that keeps the state of the player, not only by the buttons. This holds against people who use the normal VRChat client. It does not protect against modified clients.

**Host change** on the tab Permissions sets when another client may take over keeping that state. With **Open** it may at any time. With **Strict** it may only when the current one has left or is away.
