# EmoteLib

A Slay the Spire 2 mod that puts every emote on one co-op reaction wheel: the game's own reactions, 158 built-in Epic
Seven and Chaos Zero Nightmare emotes, and the emotes your other mods bring, each mod on pages of its own. Each player
chooses what's on it.

(The mod's id is `EmoteWheel`, and the file mods ship is `emotewheel.json`. Those names stay as they are so saved settings
and mods that already support it keep working.)

## What it does

- **Rebindable wheel button.** Open the wheel with any key or mouse button, which the game itself doesn't offer. Hold it
  open, or tap to toggle (tap again or click to send, Esc closes).
- **Emote binds.** Up to 12 keys or mouse buttons, Shift, Ctrl and Alt combos too, that each send one emote at the mouse
  with no wheel.
- **Singleplayer and every screen.** Emotes work in co-op and in singleplayer runs (where only you see them), in every
  room and on the map.
- **Pages.** Scroll while the wheel is open to turn them. Your own wheels come first, then a page for every pack that's
  on, the game's eight first. The wheel opens on the page you last used with the character you're playing, and the first
  time with a character, on its own emotes if it has some.
- **Your own wheels.** Build wheels from any pack's emotes. Drag an emote onto a slot (or pick a slot, then an emote),
  drag between slots to swap them, right-click to empty one.
- **On, Off or Muted, per pack.** Off takes a pack off your wheel while friends' emotes from it still show. Muted hides
  those too.
- **On screen.** How big emotes show (50% to 200%) and the most on screen at once (past it, the oldest shrink away early).
  Both apply to everything shown in the game's reaction layer, whichever pack or mod it came from, and only on your
  screen.
- **Built-in packs.** Every Epic Seven chat emote (76), and Chaos Zero Nightmare's 20 animated chat emoticons and 62
  character stickers, for everyone, with or without those games' mods. 85 are animated with their games' own timing.
- **16 languages.** The settings follow the game's language: English, 简体中文, 繁體中文, Deutsch, Español (Latinoamérica
  and España), Français, Bahasa Indonesia, Italiano, 日本語, 한국어, Polski, Português (Brasil), Русский, ไทย and Türkçe
  (`loc/<lang>/settings_ui.json`, and a line missing from a language falls back to English).
- **Multiplayer.** The game's own reactions are sent the game's way and everyone sees them. Custom emotes need EmoteLib on
  the friend's side too, and a friend who has EmoteLib but not the pack sees the emote's fallback reaction instead. The
  mod is marked as not affecting gameplay, so it never blocks joining a lobby.

Everything is in **Settings → Emote Wheel**, in two tabs: **Settings** (opening the wheel, on screen, packs) and **Make Your
Wheels** (your wheels and emote binds). It's all client side, saved in `user://EmoteWheel/settings.cfg`.

## Where emotes come from

EmoteLib gathers emotes the first time it needs them, once every mod has loaded. Only enabled mods count.

| Source | How | Default |
| --- | --- | --- |
| The game | Its eight reactions | On |
| `emotewheel.json` | Any mod that ships one at `res://<mod id>/emotewheel.json` (format below). EmoteLib's built-in packs come in this way too | On |
| CZN ping emoticons | Read from CznCore's table of per-character ping emoticons. Left out while the built-in CZN Emoticons pack is there, which covers them | On |
| Epic Seven heroes | Every hero on E7 Core that gives its wheel a sheet (`E7EmotePage`), unless a built-in pack already shows it | On |
| Arknights: Stronghold Protocol emoji | That mod's 42 emotes, read from its own table and laid out on its seven pages. Sent its way (as its own reaction ids), so friends with only that mod see them too | On |
| Emote+ | Every emote Emote+ has, grouped as it groups them. On the wheel, the pages its own menu picks, read each time the wheel opens. Sent the Emote+ way, so friends with Emote+ see them | On |
| `EmoteWheelApi` | Mods that register from code | On |
| File search | Every loaded mod's `res://<mod id>/` folder and its dlls' embedded pictures, for files named like emotes (emote, emoticon, emoji, reaction, sticker, ping) or any picture in a folder named so, that no other pack already shows. Skipped for mods whose emotes are built in | **Off** (turn on in Settings after a look) |

Mods that draw their own emotes on the wheel would fight EmoteLib for its slices, so their wheel patches are handed over
(`src/Compat/WheelTakeover.cs`) and their emotes read as above. Anything else they do stays, such as sending their emotes
their own way.

## Adding your mod's emotes

Ship an `emotewheel.json` at `res://<your mod id>/emotewheel.json` in your pck. No code, and no dependency on EmoteLib.
The file does nothing unless a player has it.

```json
{
  "packs": [
    {
      "id": "mymod",
      "name": "My Mod",
      "emotes": [
        { "id": "wave", "name": "Wave", "image": "emotes/wave.png", "fallback": "heart" }
      ]
    }
  ]
}
```

Your emotes then get everything EmoteLib does: their own pages, a place in players' custom wheels and emote binds, On /
Off / Muted, the size and on-screen settings, singleplayer, and sending to friends.

**[docs/INTEGRATING.md](docs/INTEGRATING.md)** has the rest: sprite sheets and Spine, art sizes, fallbacks for friends
without your mod, opening on your character's pack, your own page layout, registering from code, mods with their own
wheel, and checking it works.

## Building

```
dotnet build -c Release
```

Builds `EmoteWheel.dll`, packs `loc/`, `packs/bundled.json` and the built-in pictures into `EmoteWheel.pck`, stages them
in `workshop/content/` and installs to the game's `mods/EmoteWheel` (never while the game is running, and
`-p:InstallMod=false` skips it). The game folder defaults to Steam's. Override it with `-p:Sts2Dir=...`.

The built-in packs' pictures are Epic Seven and Chaos Zero Nightmare art owned by Smilegate, so they aren't in this repo.
A build without them works, but those packs show no pictures. To include them, put them in `packs/<pack>/` (`e7`, `czn`,
`czn_emo`, `bellona`, named as `packs/bundled.json` lists them), or point the build at a folder holding those subfolders
with `-p:BundledArtDir=...`. A local `EmoteWheel.csproj.user`, which git ignores, is a good place to set it.

## License

The code is under the [MIT License](LICENSE). It doesn't cover the built-in packs' pictures, which belong to their owners
and aren't in this repo.
