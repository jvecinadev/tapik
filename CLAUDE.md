# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

Tapik: Balik ng Kadiliman, a roguelike deckbuilder built in Unity from the team's GDD V6. Game terms are Filipino (Lakas, Hina, Kalasag, Barya, Manindot...); keep them as they are. The README lists the design decisions made where the GDD was silent. Check it before changing those behaviors.

- Unity **6000.6.10f1**, URP 2D Renderer, uGUI, new Input System.
- The only scene is `Assets/Scenes/SampleScene.unity`, but the game needs nothing from it (see below).
- Art is placeholder: colored boxes and text. Each card has an empty `ArtSlot` box.

## Commands

There are no tests and no lint setup. The regression check is the headless simulator, which compiles the Core scripts outside Unity:

```
mcs -out:sim.exe Tools/Simulator/Simulator.cs Assets/Tapik/Scripts/Core/*.cs
mono sim.exe [runs]     # default 600 runs; exit code 1 if any run crashed
```

It cycles through all characters (every 6th run uses darkness 5), prints wins and average Act reached per character plus the top killers, and shows the stack trace of the first 5 crashes with their seed. Runs are deterministic (`Run.Start(ch, darkness, seed)`), so you can replay a crash from its seed. `mcs`, `mono` and `dotnet` are not on PATH on this machine. Instead, compile the same files with the Editor's bundled Roslyn (below) as `-target:exe` against `DotNetSdk/packs/Microsoft.NETCore.App.Ref/<ver>/ref/net8.0/*.dll`, add a `sim.runtimeconfig.json` (net8.0, Microsoft.NETCore.App 8.0.0), and run it with `Editor/Data/NetCoreRuntime/dotnet.exe sim.dll`.

Play: open `SampleScene` in the editor and press Play.

Compile check without opening Unity: the installed Editor ships Roslyn. Compile `Assets/Tapik/Scripts/**/*.cs` as a library with `Editor/Data/NetCoreRuntime/dotnet.exe Editor/Data/DotNetSdk/sdk/<ver>/Roslyn/bincore/csc.dll`, referencing `Editor/Data/NetStandard/ref/2.1.0/netstandard.dll`, every `Editor/Data/Managed/UnityEngine/UnityEngine*.dll`, `Editor/Data/Managed/UnityEditor.dll`, and `Library/ScriptAssemblies/UnityEngine.UI.dll` + `Unity.InputSystem.dll` (needs `-nostdlib -define:ENABLE_INPUT_SYSTEM;UNITY_EDITOR`). The Editor is at `C:\Program Files\Unity\Hub\Editor\6000.6.11f1`.

**Domain reload is disabled** (Enter Play Mode Options), so static fields survive between Play sessions while runtime-created textures/sprites are destroyed when Play stops. Cache such objects in statics only behind a Unity `== null` check (never `??` or `?.`, which skip Unity's destroyed-object check).

## Architecture

There are two layers with a strict boundary:

**`Assets/Tapik/Scripts/Core/` (namespace `Tapik.Core`)** holds all the game rules as pure C#. It must never reference `UnityEngine`, because the simulator compiles these files with plain `mcs`. The code is written in conservative C# (no `out var`, explicit `TryGetValue`, `string.Format`) so that older compilers accept it. Keep to that style.
- `Run` is the state machine for a whole run. `Run.Screen` (enum `Screen`) says which phase is active. Public methods such as `EnterNode`, `PlayCard`, `EndTurn`, `ClaimReward`, `Buy`, `RestHeal` and `ChooseEventOption` are the only entry points. The UI and the simulator both drive the game only through them.
- `Combat` is created by `Run` for each fight. It handles turn flow, the damage formula, Kalasag, enemy intents and relic hooks (relics are checked inline with `Has("relicId")`, not through an event system).
- Player choices that need card selection are a `ChoiceRequest`, stored in `Run.Choice` (deck-level: remove, upgrade, card reward) or in `Combat.Pending` (in combat). Whoever drives the game must resolve them through `ResolveDeckChoice` or `ResolveCombatChoice` before anything else can happen.
- Content is registered in static tables that are filled from code: `CardDB` (`Cards.cs`: each card is one `Add(...)` call with a `CardEffect` lambda; cards with Common, Uncommon or Rare rarity join the `CardDB.Pool` reward pool automatically), `CharacterDB`/`RelicDB`/`PotionDB`/`BoonDB` (`Content.cs`), and `EnemyDB` (`Enemies.cs`, with a move DSL such as `Atk("Hampas", 9)` and `Do("Lutang").Block(6)`). Cards are looked up by ID (A01, U05, D09...).
- `Map.cs` generates the branching 15-floor map for each Act. `RollType` sets the chances for each node type.
- All randomness goes through `Rng`, seeded from the run seed. Don't use `System.Random` or `UnityEngine.Random` in Core, or runs stop being reproducible.

**`Assets/Tapik/Scripts/UI/` (namespace `Tapik.UI`)** contains only presentation.
- `TapikGame` bootstraps itself with `[RuntimeInitializeOnLoadMethod]` in any scene (turn this off with `TapikGame.AutoStart = false`). It creates the camera, the Canvas (reference resolution 1920x1080) and the EventSystem from code. There are no prefabs and no scene-authored UI.
- `Refresh()` destroys the whole UI and rebuilds it from the `Run` state after every action, with a `BuildX` method for each `Screen`. To add a screen, add a `Screen` enum value in Core, a case in `Refresh()`, and a case in the simulator's `Step()`.
- Before a run starts (`run == null`), the screen is chosen by a UI-only `Page` (main menu, character select, Card Book) in `TapikGame.Menu.cs`, a partial of `TapikGame`. The menu backdrop (sky, moon, trees, fireflies) is drawn from textures generated in code; there are no art assets for it.
- Card and character art is loaded from `Assets/Resources/CardArt`: sprites named by card code (A01…) or character id (kapre…). Card sprites are the **illustration only**; `TapikGame.Cards.cs` draws the whole card frame (cost gem, name, type plate, keyword-coloured text, rarity gem) around it. `Frame()` on a rounded panel draws a rounded outline (`Icons.RoundedRing`), so frames follow the corners. Starter cards crop their character's portrait; cards with no sprite get a drawn emblem. Card colour = type colour (character colour for starters) with a small per-card hue shift; trim colour = rarity.
- `TapikGame.Fx.cs` holds the feedback layer: tooltips (`Tip(component, text)`), floating HP numbers, toasts (`run.Notice` is shown as a toast and cleared), pulses/drifts, and keyboard shortcuts. Its `fx` rect is the one canvas child `Refresh()` keeps. Animations must move a child of a layout-controlled rect, never the rect itself.
- `TapikGame.Anim.cs` plays combat as animation. Core resolves each action at once and appends `CombatEvent`s (Attack, Hit, Block, Heal, Status, Death, Summon, EnemyAct) to `Combat.Events`. The UI clears the list, calls `PlayCard`/`EndTurn`/`UsePotion` from a coroutine, replays the events (card flight, lunges, slashes, shakes, death dissolve), then calls `SyncTrack()` and `Refresh()`. While `busy`, `Do()` and the keys ignore input. Each fighter is Fig (layout) → Float (idle drift) → Act (moved by animations), registered in `views`. When you add a new way to change HP or statuses in Core, emit an event for it.
- `TapikGame.Combat.cs` builds the combat screen. Turns are plan-then-fight (see the README): `plan` is a UI-only queue, and `ResolveTurnRoutine` (in Anim) plays it through `Run.PlayCard`, pausing for any `Combat.Pending` choice, then runs `EnemyPhase`. The hand is a `HandFan` of `CardMotion` cards: they ease to their targets, deal face down from the draw pile with a flip (card back = sprite `back_0` in `CardArt`), and keep their position across `Refresh()` via `cardPose`.
- `TapikGame.Map.cs` builds the Act map (framed scrollable map + right-hand "journey" panel listing the next steps) and holds `LiveHp`/`LiveTick`: HP bars read their `Combatant` every frame, so damage shows the moment it lands during an animation, not at the next `Refresh()`. `ItemArt.Paint` renders everything in one dark folk style (muted colour, hatching in shadow, cold rim light, grain); add new art through it rather than flat bright colours.
- `TapikGame.Help.cs` is the tabbed "Paano Maglaro" guide (main menu `Page.Help`, pause `pausePage == "help"`); status text comes from `StatusInfo.Describe`. `Refresh()` ends with `Transition(baseKey, overlayKey, …)`: a new screen or newly opened overlay fades in (`FadeIn`), same-screen rebuilds stay instant. Every `Btn` gets `ButtonFeel` (hover/press scale, composes with pulses; skipped when `CardHover`/`CardMotion` is present).
- `TapikAudio.cs` synthesises sound effects in code: `TapikAudio.Play(key)`; a clip in `Resources/Audio/<key>` overrides one. `SetMood(AudioMood)` picks the music: a looping track in `Assets/Tapik/Resources/Music/<menu|map|rest|combat|boss|end>` if present (crossfaded; rest falls back to map, boss to combat); calm moods with no own track play the `bg-*` songs as a playlist that carries across screens; otherwise the generative kulintang/dabakan score on the DSP clock. `combat.wav`/`boss.wav` are rendered by `Tools/Music/BattleTheme.cs` (compile like the simulator, run with the project root). `TapikGame.Audio.cs` sets the mood per screen and plays cues for screen changes and for Barya/relic/deck/HP gains (`AudioWatch`). Combat sounds are triggered while replaying `CombatEvent`s in Anim. Volumes live in PlayerPrefs and are edited in `TapikGame.Settings.cs` (main menu and pause).
- `TapikGame.Juice.cs`: rolling Barya counter (`shownBarya` survives `Refresh()`), the upgrade reveal (`WatchUpgrades` diffs the deck every frame, so any upgrade route gets the animation), and `PopIn` for choice cards. Upgraded card text highlights changed words in green via `CardTextFor` (word-level LCS against the base text). `TapikGame.Legacy.cs` holds Pamana (Kaluluwa meta progression in PlayerPrefs, applied through `Run.ApplyLegacy`). The main menu title loads from `Resources/Branding/tapik_title` (wordmark only). `Tools/Logo/MambaLogo.cs` renders it and the full logo/icon in `Assets/Tapik/Art/Logo` (gothic arch around the Mambabarang art; `[MambaLogo]::Build(root)` regenerates them all).
- `TapikGame.Intro.cs`: the skippable cinematic intro on launch (studio card, tagline, logo reveal from `Resources/Branding/tapik_intro`), drawn on the fx layer over the already-built menu; `introPlaying` blocks keys and holds the music silent. `TapikGame.PlayIntro = false` turns it off.
- `TapikGame.Rewards.cs`: the Tagumpay screen (one large card per reward, card-reward fan preview, boss relic row, "Kunin Lahat"). `BuildChoice` shows up to 5 options as a centred row of large cards with separate Skip / Confirm.
- `TapikGame.Items.cs`: potion slots, relic medallions and the "Mga Dala" panel (`pileView == "items"`, key I/Tab) with drink/discard and full relic text.
- `TapikGame.Hud.cs` holds the in-run top bar, relic and potion badges, and the pause menu (Esc). `ItemArt.cs` paints the relic and potion art in code (a sprite named after the item id in `CardArt` replaces it). `ThingArt.cs` (`Icons.Thing(id)`) paints everything else that used to be a generic icon: coins, boons, rest, merchant, shrine, treasure and end-screen art, and the curse and status cards (`card_kapit`, `card_sumpa`, `card_hilo`). Card art windows use a stencil `Mask`, not `RectMask2D`, so they clip correctly when cards tilt in the hand.
- `Creatures.cs` gives every enemy id a procedural look (an SDF silhouette, colours, and eye/mouth positions), which `CreatureFigure` draws. A sprite named after the enemy id in `CardArt` replaces it.
- `Icons.cs` draws every icon (heart, coin, sword, map nodes…) from signed-distance shapes, plus the 9-sliced rounded sprite `UIKit.Btn`/`RBox` use. Prefer icons + tooltips over on-screen text.
- `UIKit` holds static helpers (`Box`, `Label`, `Stretch`, `MakeRect`, colors) that build uGUI elements in code.

`Tools/Simulator/Simulator.cs` is outside `Assets/` on purpose, so Unity doesn't compile it. Its `Step()` method is a bot that handles every `Screen`. Keep it in sync when you add screens, reward kinds or choice flows, or it will report "Run stuck".
