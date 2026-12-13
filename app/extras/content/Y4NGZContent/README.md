# Y4NGZ Content

![About Y4NGZ](https://raw.githubusercontent.com/y4ngz313/Y4NGZMedia/main/shared/about-y4ngz.png)

<p align="center"><a href="https://soundcloud.com/y4ngz"><img src="https://img.shields.io/badge/SoundCloud-FF5500?style=for-the-badge&amp;logo=soundcloud&amp;logoColor=white" alt="Y4NGZ on SoundCloud"></a>&nbsp;&nbsp;&nbsp;<a href="https://www.youtube.com/@marylandcollective3007"><img src="https://img.shields.io/badge/YouTube-FF0000?style=for-the-badge&amp;logo=youtube&amp;logoColor=white" alt="Y4NGZ on YouTube"></a>&nbsp;&nbsp;&nbsp;<a href="https://www.instagram.com/officialy4ngz/"><img src="https://img.shields.io/badge/Instagram-E4405F?style=for-the-badge&amp;logo=instagram&amp;logoColor=white" alt="Y4NGZ on Instagram"></a>&nbsp;&nbsp;&nbsp;<a href="https://x.com/TheKiddY4ngz"><img src="https://img.shields.io/badge/X-000000?style=for-the-badge&amp;logo=x&amp;logoColor=white" alt="Y4NGZ on X"></a></p>

I am **Y4NGZ**, an up and coming rapper out of NYC/Detroit. All of my mods are inspired by the music I write. I want to thank all of you in the Lethal Company Modding Community for your kind words and support of all of my music. Without you I would never have been able to accomplish my dream of becoming a full time musician. I will be touring across the global southern hemisphere in Summer 2027. Dates and cities TBA. If there is somewhere you want me to visit please contact me on my [Soundcloud](https://soundcloud.com/y4ngz).

## Generative AI usage

The entire code base of this mod was created with generative AI. Assets are  
free, licensed, paid for, or generated with AI tools. If you do not wish to play  
with AI-generated content, do not install this mod.

## ![Features](https://raw.githubusercontent.com/y4ngz313/Y4NGZMedia/main/shared/strip-features.png)

The Y4NGZ look and sound for the whole crew: the menu, the ship TV, emotes, two suits and the casino sign.

### Menu theme

The main menu and the loading screen get the Y4NGZ look: an animated background, the Y4NGZ header, red menu colours, Y4NGZ loading lines and a Y4NGZ Company version label. The look ships as Emblem's settings, so you can change it in Emblem's config.

---

### Menu music

A Y4NGZ track replaces the main menu music and loops for as long as the menu is open.

---

### Ship TV

Ten Y4NGZ clips play on the ship's television.

---

### Emotes

Y4NGZ emotes and poses join the TooManyEmotes menu, some with their own music. Unlock and play them like any other emote; the rest of the crew sees and hears the same one.

---

### Fik Suit

Type `buy fik suit` at the terminal (750 credits) and take the suit from the rack. Everyone else sees the full Fik model. In first person you keep the normal gloved arms, so held items and cameras stay in view.

---

### Bundy Suit

Type `buy bundy` at the terminal (750 credits) for Bundy, without his chainsaw. It works like the Fik Suit: the full model for everyone else, the normal arms for you. Each suit can be turned off or repriced in the `com.y4ngz.lguemotes` config; the whole lobby keeps the same settings (see Compatibility).

---

### Casino sign

At the Company casino, a Y4NGZ sign replaces the CASINO letters.

## ![Compatibility](https://raw.githubusercontent.com/y4ngz313/Y4NGZMedia/main/shared/strip-compatibility.png)

Everyone in the lobby runs the same version of this package, the same suit settings (each suit on or off, the same price) and the same mod list. Emotes and suits are matched by their place in a list, so a player who differs can get the wrong emote or the wrong suit, and a client with a lower suit price pays its own price.

When a client's emote list differs from the host's, or the host does not answer within 15 seconds, that client's Y4NGZ emotes turn off for the session instead of playing the wrong one.

Lethal Casino's main menu notification throws an error on the current game version; this package removes that notification so the menu loads cleanly.

## ![Bugs](https://raw.githubusercontent.com/y4ngz313/Y4NGZMedia/main/shared/strip-bugs.png)

Report bugs at [https://github.com/y4ngz313/Y4NGZCompany-public/issues](https://github.com/y4ngz313/Y4NGZCompany-public/issues).

### Troubleshooting

- No menu art, menu music or TV clips: one of the loader mods is turned off, or the package was copied in by hand and its folders were flattened. Reinstall it with a mod manager.
- Y4NGZ emotes missing or not playing for one player: search that player's `BepInEx/LogOutput.log` for `LGUEmotes custom emotes are DISABLED on this machine` (the line names the reason: a different TooManyEmotes version, a missing emote bundle or a registration error) or for `LGUEmotes EMOTE MAP MISMATCH` (their emote list differs from the host's: another version of this package or of TooManyEmotes, another mod that adds emotes, or a host without this package).
- When you report a problem, attach `BepInEx/LogOutput.log` and say whether the other players see the same thing.

## ![More music by Y4NGZ](https://raw.githubusercontent.com/y4ngz313/Y4NGZMedia/main/shared/strip-more-music.png)

- **[HELL NO (not interested)](https://soundcloud.com/ethan-aa/hell-no-not-interested)**: the title is how i answer most phone calls.
- **[da kid](https://soundcloud.com/lilanimedoll/da-kid)**: 2021. i was the kid. i'm still kind of the kid.
- **[Sippin N Takin](https://soundcloud.com/y4ngz/sippin-n-takin)**: under two minutes. said it and left.
