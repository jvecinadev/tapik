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

It cycles through all characters (every 6th run uses darkness 5), prints wins and average Act reached per character plus the top killers, and shows the stack trace of the first 5 crashes with their seed. Runs are deterministic (`Run.Start(ch, darkness, seed)`), so you can replay a crash from its seed. `mcs`, `mono` and `dotnet` are not on PATH on this machine, so install Mono or compile the same files with another C# compiler.

Play: open `SampleScene` in the editor and press Play.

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
- Card and character art is loaded from `Assets/Resources/CardArt`: sprites named by card code (A01…) or character id (kapre…). Cards with no sprite fall back to the placeholder face.
- `UIKit` holds static helpers (`Box`, `Label`, `Stretch`, `MakeRect`, colors) that build uGUI elements in code.

`Tools/Simulator/Simulator.cs` is outside `Assets/` on purpose, so Unity doesn't compile it. Its `Step()` method is a bot that handles every `Screen`. Keep it in sync when you add screens, reward kinds or choice flows, or it will report "Run stuck".
