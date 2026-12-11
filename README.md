# Tapik: Balik ng Kadiliman — Unity Project (GDD V6)

A playable build of the full GDD V6 roguelike deckbuilder: 6 characters, all 36 Manindot cards plus the basic and starter cards, relics, potions, branching maps for 3 Acts, events, the merchant, rest sites, sanctuaries, elites, bosses, the final gate, and Antas ng Dilim (darkness levels 0–5).

The art is still placeholder: colored boxes and text. Every card has an empty "ArtSlot" box ready for illustrations.

## Setup (about 5 minutes)

This is a **complete Unity project** made for **Unity 6000.6.10f1 (Unity 6.6)**. It uses the **Universal Render Pipeline (2D Renderer)**, Unity UI and the new Input System, so you won't see the "Built-In Render Pipeline is deprecated" or "Input Manager" warnings.

1. Install **Unity 6000.6.10f1** through Unity Hub → Installs.
2. Unzip this file. You get a `Tapik` folder that contains `Assets`, `Packages` and `ProjectSettings`.
3. **Unity Hub → Add → Add project from disk**, then select that `Tapik` folder.
4. Open the project. The first open takes a few minutes while Unity downloads packages and imports assets.
5. Open `Assets/Scenes/SampleScene` and press **Play**.

`TapikGame` creates itself, along with the Canvas and EventSystem, in any scene.

**Packages (already in `Packages/manifest.json`):** URP 17.6.0, Unity UI 2.6.0, Input System 1.20.1, plus the standard 2D packages.

**To build:** File → Build Profiles, then add `SampleScene`. The game is laid out for 1920×1080 landscape and scales to other sizes.

## Project structure

```
Assets/
  Scenes/SampleScene.unity   Scene to press Play in
  Settings/                  URP asset, 2D Renderer, Input actions
  Tapik/Scripts/
      Core/            Pure C# game rules. No UnityEngine, so it can be tested anywhere.
        Basics.cs      Rng, status effects (Lakas, Hina, Mahina, Sugat…), Combatant
        Cards.cs       Every card: cost, rarity, text, upgrade, and effect code
        Content.cs     Characters, sanctuaries, relics, potions, starting boons
        Enemies.cs     Enemy roster by Act, their move loops, and boss phases
        Combat.cs      Turn flow, damage formula, Kalasag, intents, relic hooks
        Map.cs         Branching 15-floor map generation (GDD 6.2 rules)
        Run.cs         The run: rewards, merchant, rest, events, sanctuaries, Acts
      UI/
        UIKit.cs       Helpers that build uGUI elements from code
        TapikGame.cs   All screens: title, map, combat, rewards, shop, etc.
Tools/Simulator/   Bot that plays thousands of runs (outside Unity) to catch bugs
```

**Where to change things:**
- **A card's numbers:** find it by ID (A01, U05, D09…) in `Cards.cs`.
- **New card:** add one `Add(...)` line in `Cards.cs`. It joins the reward pool automatically.
- **Enemy HP or moves:** `Enemies.cs`. Moves are written like `Atk("Hampas", 9)` and `Do("Lutang").Block(6)`.
- **Map chances:** `RollType` in `Map.cs`. **Rewards and prices:** `Run.cs`.

## Places where the GDD was silent and I made a choice

All of these are easy to change. Bring them to the team.

| Topic | What the build does |
|---|---|
| Hari ng Manindot (Open Q5) | **Placeholder.** 300 HP and 3 phases (Laro / Sumpa / Pag-asa) that switch at 2/3 and 1/3 HP. Each phase change adds a curse (Sumpa, then Kapit) to your deck permanently. |
| Starter unique card upgrades | Not in the GDD. Each one gets a small boost, e.g. Ratsada 5×3 → 6×3. |
| Rival Sanctuary | Uses the *proposed* offering rule: take a random relic and accept the debuff for 3 combats, or leave. |
| Bakunawa's Lunok | Your hand is empty on the enemy turn, so it exhausts a random card from your draw pile instead. |
| Healing between Acts | Full heal (GDD ch. 12 says HP is restored). |
| Summons | Capped at 4 enemies on screen. Minions flee when their boss dies. |
| Status timing | Hina, Mahina and Marupok tick down at the end of their owner's turn. Sugat ticks at the start of its owner's turn. |
| Darkness levels | Selectable from the start. The GDD says they unlock after the first win. |
| Kaluluwa | Saved between runs and spent on **Pamana**, permanent starting bonuses: +20 Barya, +4 Max HP per level (3 levels each) and a starting potion. Stored in PlayerPrefs by the UI; Core only sees `Run.ApplyLegacy`. |
| Merchant frequency | GDD 6.2 gives merchants 5%. Raised to 10% (combat 45 → 40), plus one guaranteed merchant node on floors 6 and 12 of every Act, so Barya has somewhere to go. |
| Barya economy | Normal fights pay 14–24 (+6 per Act), elites 32–42 (+10 per Act) and may drop a potion. **Walang Galos**: winning a normal/elite fight without losing HP pays +15 / +30. Skipping a card reward pays 8 + 2×Act. Each merchant visit puts one card or relic at half price (**Tawad**) and offers **Hasa** (pay 60 + 15×(Act−1) to upgrade a card, once per visit). Potions cost 40; relics 140 / 180 / 230 by rarity. |
| Spending Barya (playtest fix) | Playtests ended runs with most Barya unspent (simulator: 62% spent, 187 left, 25% of runs never met a merchant). Now: **Kampo ng Ermitanyo**: the rest before each boss (floor 15) also has the merchant, then you return to the fire; **Nakakandadong Baul**: the floor-8 treasure (on every path) has a second, locked chest with a random Common relic for 90 + 20×(Act−1); Barya left when a run ends becomes Kaluluwa, 1 per 25. Simulator after: 79% spent, 107 left. |
| Events | Five events added to the GDD's three: Sugal ng Tikbalang (gamble), Ang Albularyo (heal or remove for Barya), Naligaw na Mangangalakal (buy a relic bundle or sell a relic), Batis ng Diwata, Bulong sa Dilim. Events you haven't seen this run come first. |
| Saving | The run is saved at safe points (on the map, and just before entering a node), to `run.sav` in the app's data folder. Quitting inside a fight, shop or event replays that node from its start on Continue, with the same random state, so it is the same encounter (no rerolling by quitting). The save is deleted when the run ends or is abandoned. |
| Turn flow (UI) | Plan, then fight, like Axie Infinity: clicking a card queues it (spending planned Energy) and nothing resolves until **Lumaban!** / End Turn. Queued cards then play in order, then enemies act. If the queued cards drew new playable cards, you get another planning step before the enemy turn. Rules are unchanged: each queued card still goes through `Run.PlayCard` when its turn comes, so the simulator is unaffected. |

## Balance note
The HP and damage values are the GDD's "starting numbers for playtesting." My test bot plays badly and still regularly dies to Balete (the Act I boss), so playtest the Act I boss early.

## Suggested next steps
1. Art: card illustrations, character portraits, enemy sprites, and map icons.
2. Animations and pacing for the enemy turn (right now it resolves instantly and is written to the log).
3. Save and continue a run, plus persistent Kaluluwa (PlayerPrefs or a JSON file).
4. Sound and music.
5. Tooltips for keywords (the descriptions already exist in `StatusInfo.Describe`).

## Credits

- Background music: *No Witnesses* and *The Friendly Haunted House* by **Zolvi**, *Weirdo* by **Zambolino** (`Assets/Tapik/Resources/Music/bg-*.mp3`). Check each track's licence for its attribution terms.
- Battle music (`combat.wav`, `boss.wav`), sound effects and art: original, made in code by Schrodinger's Code (`Tools/Music/BattleTheme.cs`, `TapikAudio.cs`, `Tools/Logo/`).
