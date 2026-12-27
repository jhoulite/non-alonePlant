# non-alonePlant

**A cozy game about cooking and playing cards around a campfire with strangers who don't share your language. No small talk needed.**

This repository holds a playable vertical slice for macOS, built in Unity 6 and C#, together with the design notes, simulations, and tests behind it. It is a personal project: I designed and directed it, and built it with a team of AI assistants.

![Dusk at the campfire: the player and a stranger cook together](docs/images/dusk.jpg)

| Card game, no text | Saying goodbye |
|---|---|
| ![Drawing a card from the stranger](docs/images/cards.jpg) | ![The stranger says goodbye](docs/images/farewell.jpg) |

## What to look at first

| If you have | Read |
|---|---|
| 2 minutes | The two-page [portfolio PDF](docs/portfolio_en.pdf) ([中文版](docs/portfolio_zh-Hant.pdf)) |
| 5 minutes | [Hiding the odd card by design](#hiding-the-odd-card-by-design) and [Checking AI-written code](#checking-ai-written-code) below |
| 15 minutes | [`CardGame.cs`](Assets/_Slice/Scripts/Rules/CardGame.cs), [`CardGameTests.cs`](Assets/_Slice/Tests/CardGameTests.cs), and [`reference_check.py`](_規格/平衡規格/reference_check.py) |

## The slice

Six short scenes: arrive, add firewood, ask for an ingredient, cook together, play a three-player game of Old Maid, and say goodbye. The other two characters are scripted bots. The player can sit out, skip a scene, or leave at any time, and the evening still ends warmly.

Nothing is explained in text. The stranger demonstrates, and the player copies.

## Hiding the odd card by design

In Old Maid, the fun depends on nobody knowing who holds the odd card. If a bot pauses half a second longer after drawing it, the game is spoiled. So the code that animates the scene is never told.

```mermaid
flowchart LR
    Rules["Slice.Rules<br/>card identities"] -->|"ShowEvent: who, from whom, matched or not"| Game["Slice.Game<br/>runs the scenes"]
    Game --> Show["Slice.Show<br/>animation, sound, UI"]
    Core["Slice.Core<br/>shared types, timing"] --> Rules
    Core --> Show
```

- **`Slice.Show` has no reference to `Slice.Rules`.** Presentation code cannot look up a card's identity, because that code would not compile.
- **Drawing the odd card produces the same event as any other unmatched card**: `Matched = false`, `PairKind = -1`.
- **The bot chooses blind.** `BlindPick` receives only the number of cards and which one the player raised, never what the cards are.
- **Tests enforce this.** One inspects the compiled assembly's references. Another plays 10,000 games and checks that the timing scripts for the odd card and for ordinary unmatched cards are identical.

It is the same idea as least privilege: a component that never receives a secret cannot leak it.

## Checking AI-written code

AI assistants wrote most of the code, so the project is set up to check their work rather than trust it.

| Check | How it works |
|---|---|
| **Second implementation** | The rules are also written in Python. That version generates [fixed test cases](_規格/平衡規格/test_cases.json), and the C# code must produce the same results. |
| **Unit tests** | 147 NUnit tests, all passing in a fresh clone (December 27, 2026). |
| **Simulation** | Seeded games check that all three players lose between 31% and 36% of the time. |
| **In-editor checks** | Scripts in [`_slice_tools`](_slice_tools) play the slice and check scene flow, leaving midway, and shadows. |
| **Playtesting** | Play logs are saved locally and compared with what players say. |

Two examples of what this changed:

- **Simulation.** In about 39% of two-player games, the odd card was never drawn, so nothing was at stake. Moving to three players and 19 cards brought that down to about 20% in the same simulation. ([Notes](docs/notes/03_card-game-simulation.md))
- **Playtesting.** The first outside player felt the warmth but could not follow the cooking rhythm. The cue changed color at the exact moment to tap, with no warning. The next build shows it one beat early.

## How the work was divided

**Me:** the concept, direction, trade-offs, playtesting, and final decisions.

**AI (Claude Code):** most of the code, the Blender scripts, synthesized sounds, simulations, and research. Commits carry a `Co-Authored-By: Claude` line.

The work was split across separate conversations for concept, tech, art, balance, legal, tools, music, and interface, with one more to coordinate. Each had its own area, and all were asked to judge the game as experienced players. Two rules kept this manageable:

1. **My decisions and AI suggestions are recorded separately.** Decisions are stored with my exact words and a source.
2. **Relayed approval is not enough.** A decision needs my direct confirmation or a quote that can be traced.

The [development history](docs/notes/01_development-history.md) also lists what went wrong, including an AI-added detail that was mistaken for a decision and had to be removed.

## Run it

**In Unity**

1. Install Unity **6000.7.1f1** and open this folder as a project. The first import takes several minutes.
2. Open `Assets/_Slice/Scenes/Slice.unity` and press Play.
3. Use the left mouse button for everything.

**Unit tests:** in Unity, open *Window > General > Test Runner > EditMode* and choose *Run All*. From a terminal, with this project closed in the editor:

```bash
/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode -testResults Logs/results.xml -logFile Logs/unity.log
```

**Python reference** (standard library only, takes a few seconds). It rewrites `test_cases.json`, so an empty diff means nothing changed:

```bash
python3 _規格/平衡規格/reference_check.py && git diff --stat -- _規格
```

## Repository map

`_規格` (specs) keeps its Chinese name because the tests refer to it by path. Internal review screenshots were removed from the commit history; the code history is otherwise as it happened.

| Path | Contents |
|---|---|
| `Assets/_Slice/Scripts/Core` | Shared types, rhythm timing, scene order. No Unity engine dependency |
| `Assets/_Slice/Scripts/Rules` | Card rules. No Unity engine dependency |
| `Assets/_Slice/Scripts/Show` | Characters, cards, audio, lighting, UI |
| `Assets/_Slice/Scripts/Game` | Connects rules, input, and presentation |
| `Assets/_Slice/Tests` | Unit tests |
| `Assets/_Slice/Config` | Balance, timing, and sound settings in JSON |
| `_規格/` (specs) | Balance spec, Python reference, lighting spec |
| `_slice_tools/` | Build scripts and in-editor checks |
| `docs/notes/` | Selected design notes, in Traditional Chinese |

### Design notes

| Note | About |
|---|---|
| [Development history](docs/notes/01_development-history.md) | How the idea, the decisions, and the AI workflow evolved |
| [Design core](docs/notes/02_design-core.md) | The design argument and its five pillars |
| [Card game simulation](docs/notes/03_card-game-simulation.md) | Why the game has three players |
| [Build 5 balance](docs/notes/04_build5-balance.md) | Numbers for the raised card and cooking rhythm |
| [Economy simulation](docs/notes/05_economy-simulation.md) | A 30-day model, with its [Python source](docs/notes/economy_simulation_30days.py) |
| [Cross-system test list](docs/notes/06_cross-system-test-list.md) | What to test where scenes meet |
| [Technical status](docs/notes/07_technical-status.md) | What was built, how it was checked, and what was not |
| [Lighting comparison](docs/notes/08_lighting-comparison.md) | Measured cost of the long shadows |
| [Symbol messaging](docs/notes/09_glyph-messaging-design.md) | Design only: messages without free text |

## Current limits

- **Little outside testing.** One person outside the project has played it, on the fourth build. The fixes in the fifth build have not been confirmed by an outside player.
- **No online play.** Networking, the economy, and messaging exist only as designs and simulations.
- **macOS on Apple silicon only.** Mobile is a goal but has not been measured.
- **Placeholder characters.** Models, sounds, and card art were generated by scripts for this slice and are not final.
- **No continuous integration yet.** Tests are run by hand.
- **Known bug.** Restarting while a card is in the air raises an error. Players cannot trigger it in the current build.

## Rights

No open-source license has been chosen. Please ask before reusing the code, art, or notes.
