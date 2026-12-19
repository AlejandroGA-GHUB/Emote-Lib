# Adding emotes to your mod

EmoteLib puts every emote a player's mods bring on the co-op reaction wheel, as pages of their own. This guide is for mod
authors who want their mod's emotes there.

The short version: **put an `emotewheel.json` in your pck.** No code, no dependency on EmoteLib. Without EmoteLib
the file does nothing. With it, your emotes are on the wheel.

The names you'll write in code and files are the mod's id, `EmoteWheel`: the file `emotewheel.json`, the class
`EmoteWheel.EmoteWheelApi`, and `[EmoteWheel]` in the game's log.

- [Quick start](#quick-start)
- [What your emotes get](#what-your-emotes-get)
- [Making the pictures](#making-the-pictures)
- [The file, in full](#the-file-in-full)
- [Multiplayer](#multiplayer)
- [Characters](#characters)
- [Your own page layout](#your-own-page-layout)
- [From code](#from-code)
- [If your mod already has its own wheel](#if-your-mod-already-has-its-own-wheel)
- [Checking it works](#checking-it-works)

## Quick start

1. Put your pictures in your mod's folder, e.g. `res://MyMod/emotes/wave.png`.
2. Add `res://MyMod/emotewheel.json` (at the top of your mod's folder, named exactly so):

   ```json
   {
     "packs": [
       {
         "id": "mymod",
         "name": "My Mod",
         "emotes": [
           { "id": "wave", "name": "Wave", "image": "emotes/wave.png", "fallback": "heart" },
           { "id": "grin", "name": "Grin", "image": "emotes/grin.png" }
         ]
       }
     ]
   }
   ```

3. Export your pck as usual. Start the game with EmoteLib and your mod on. Your pack is in Settings → Emote Wheel, under
   Packs in "From Your Enabled Mods", and on the wheel.

`MyMod` is your mod's id (the `id` in your mod's manifest). Paths that don't start with `res://` are read from
`res://<your mod id>/`.

## What your emotes get

Everything EmoteLib does applies to your emotes, with nothing more to write:

- **Pages of their own** on the wheel, eight to a page or laid out by you ([Your own page layout](#your-own-page-layout)).
- **Custom wheels and emote binds.** Players can put any of your emotes on wheels they build, or on a key that sends it
  with no wheel (Settings → Emote Wheel → Make Your Wheels).
- **On / Off / Muted** for your pack, set by each player.
- **Emote Size and Most Emotes on Screen**, the player's own settings for everything shown on their screen.
- **Singleplayer and every screen.** The wheel opens in singleplayer runs too, in every room and on the map.
- **Sending to friends**, with a [fallback](#multiplayer) for friends who don't have your mod.
- **Opening on your pack** while someone plays your character ([Characters](#characters)).

## Making the pictures

- **Square, transparent background.** The wheel shows each emote at about 126 px in a 1080p game, so 256×256 keeps it
  sharp at any resolution. Let the art fill the square; it's scaled to fit, never cropped.
- **png, webp or jpg.** Imported textures and plain files packed as they are both work.
- **Animated:** frames side by side in one row of a sprite sheet (a sheet can hold many emotes, one per row). Each frame
  is a square cell. On the wheel an emote rests on one frame (`rest`) and plays while it's pointed at.
- **Spine:** a `SkeletonDataResource` `.tres` works too, played with one of its animations.

A sheet for two emotes of 10 frames, 256 px cells, is 2560×512: emote 0 on the top row, emote 1 under it.

## The file, in full

```json
{
  "packs": [
    {
      "id": "mymod",
      "name": "My Mod",
      "order": 20,
      "characters": ["MyMod.Characters.MyHero"],
      "covers": ["emotes/old_sheet.png"],
      "sheet": { "path": "emotes/sheet.png", "cell": 256, "frames": 10, "fps": 10, "rest": 5 },
      "emotes": [
        { "id": "wave", "name": "Wave", "row": 0, "fallback": "heart" },
        { "id": "cheer", "name": "Cheer", "row": 1, "durations": [80, 80, 80, 400, 80, 80, 80, 80, 80, 600] },
        { "id": "grin", "name": "Grin", "image": "emotes/grin.png", "group": "Faces" },
        { "id": "dance", "name": "Dance", "spine": "emotes/dance_data.tres", "animation": "loop", "fallback": "thumb_up" }
      ],
      "pages": [
        { "name": "Hello", "slots": [null, "wave", null, "cheer", null, "grin", "dance", null] }
      ]
    }
  ]
}
```

### A pack

| Key | Meaning |
| --- | --- |
| `id` | **Required.** Stable: it's sent over the network and saved in players' settings. Lower case, no `/`. |
| `name` | What players see. Defaults to the id. |
| `emotes` | The emotes, in order. |
| `sheet` | A sprite sheet the pack's emotes share (see below). An emote can have its own instead. |
| `characters` | The wheel opens on this pack while the player plays one of these characters ([Characters](#characters)). |
| `pages` | Your own page layout ([Your own page layout](#your-own-page-layout)). Without it, the emotes fill pages eight at a time. |
| `covers` | Pictures this pack already shows in another form, so EmoteLib's search of your files doesn't list them again. A path ending in `/` covers a whole folder. |
| `order` | Sort position among packs, lower first. Mods' packs default to 20. |

Two packs with the same `id`, from different mods, are merged into one.

### An emote

Each emote is **one** of `image`, a sheet row, or `spine`.

| Key | Meaning |
| --- | --- |
| `id` | **Required.** Stable, unique in the pack, no `/`. |
| `name` | What players see. Defaults to the id. |
| `image` | A still picture. |
| `row` | Its row in the pack's `sheet`. |
| `sheet` | Its own sheet (same keys as the pack's), in place of the pack's. |
| `cell`, `frames`, `fps`, `rest`, `column` | Override the sheet's: cell size in px (square), frame count, frames per second, the frame it rests on, the first frame's column. |
| `durations` | Each frame's time in milliseconds, in place of `fps` (a held frame, a slow ending). |
| `spine` | A Spine `SkeletonDataResource` `.tres`. |
| `animation` | The Spine animation to play. Defaults to `touch`, then the first one. |
| `fallback` | The game reaction a friend without your pack sees: `exclamation` (default), `skull`, `thumb_down`, `sad_slime`, `question`, `heart`, `thumb_up`, `happy_cultist`. |
| `characters` | The wheel opens on this emote's page while the player plays one of these characters. |
| `group` | A heading it's listed under in Settings ("Faces", "Relics"). Useful for big packs. |

Comments (`//`) and trailing commas are allowed.

## Multiplayer

- A friend with EmoteLib **and your mod** sees your emote, animated.
- A friend with EmoteLib but **not your mod** sees its `fallback` reaction. Pick one that fits.
- A friend **without EmoteLib** sees nothing for a custom emote. The game's own reactions always reach everyone.

Packs and emotes are matched by `id`, so keep ids the same between versions of your mod, and don't reuse one for a
different emote.

## Characters

If your mod adds a character, list it in `characters` and the wheel opens on your pack whenever someone plays them,
while the player's own wheels and the other packs are a scroll away. Any of these names it:

- the class's full name: `"MyMod.Characters.MyHero"`
- its class name: `"MyHero"`
- its model id: `"MY_HERO"`

Put it on the pack, or on single emotes in a pack shared by several characters.

## Your own page layout

The wheel has eight slots. By default your emotes fill pages eight at a time, in the order they're listed. To place
them yourself, give the pack `pages`:

```json
"pages": [
  { "name": "Hello", "slots": [null, "wave", null, "cheer", null, "grin", "dance", null] },
  { "name": "Angry", "slots": ["fume", "stomp", "glare", null, null, null, "huff", "rage"] }
]
```

- `slots` lists emote ids **clockwise from the right-hand slot**: right, down-right, down, down-left, left, up-left,
  up, up-right. `null` or `""` leaves a slot empty.
- `name` is shown under the wheel after the pack's name ("My Mod · Hello"). Leave it out to number the pages.
- Every emote is still in Settings and in the wheel builder, whether or not a page shows it.

## From code

If your emotes only exist at runtime, register them from your mod's initializer. Call EmoteLib through reflection so
your mod doesn't depend on it:

```csharp
// does nothing when EmoteLib isn't installed
Type? api = Type.GetType("EmoteWheel.EmoteWheelApi, EmoteWheel");

// the same format as emotewheel.json; relative paths are read from res://MyMod/
api?.GetMethod("RegisterJson")?.Invoke(null, new object?[] { json, "My Mod", "MyMod" });

// or one emote drawn from a texture your code provides (asked for every frame until it isn't null)
api?.GetMethod("RegisterTexture")?.Invoke(null, new object?[]
{
    "mymod", "My Mod", "My Mod", "wave", "Wave", (Func<Texture2D?>)(() => MyTextures.Wave), "heart",
});
```

You can call it at any point during loading: anything registered before EmoteLib gathers its emotes waits until
then. `EmoteWheelApi.Version` is the API's version (1 today).

## If your mod already has its own wheel

Some mods swap the game's wheel for their own pages. With EmoteLib installed the two would draw over each other, so
for the mods it knows, EmoteLib takes the wheel over and reads their emotes itself (sending them the mod's own way
when the mod has its own network messages).

If you're writing such a mod, the friendliest setup is:

- ship an `emotewheel.json` (with `pages` if your layout matters), and
- skip your own wheel patch when EmoteLib is there:

  ```csharp
  bool emoteWheel = Type.GetType("EmoteWheel.EmoteWheelApi, EmoteWheel") != null;
  ```

If you draw emotes yourself, show them in the game's reaction layer (`NGame.Instance.ReactionContainer`), as the
game's own reactions are. Players' **Emote Size** and **Most Emotes on Screen** settings apply to whatever shows there,
so your emotes get them with no extra work.

If your emotes need your own network messages (so friends with only your mod see them), open an issue on this repo.
EmoteLib can send them your way, as it does for Emote+ and the Arknights: Stronghold Protocol emoji.

## Checking it works

- **Settings → Emote Wheel** lists your pack under Packs, in "From Your Enabled Mods", with its emote count. "Show
  Emotes" plays each one on hover.
- **The game's log** (`%APPDATA%\SlayTheSpire2\logs\godot.log` on Windows) has a line starting `[EmoteWheel]` for each
  emote it skipped and why: no picture, a path that isn't there, a bad id.
- **No `emotewheel.json`?** EmoteLib still searches your mod's files for pictures named like emotes (emote, emoticon,
  emoji, reaction, sticker, ping, or anything in a folder named so). It lists them as a "found" pack, Off until the
  player turns it on, with file names as names. The file is how you give them real names, animation, fallbacks and a
  layout.
