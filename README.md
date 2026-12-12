# Arcane Apothecary

A cozy VR sorting game built in Unity 6 for a VR Programming course.

A storm has blown through Pip's apothecary and scattered her potions across the shop. Pick up every bottle and put it back on the shelf of its matching color to restore order. Dusk turns to night while you work, and the moon comes up once the last potion is shelved.

Inspired by *Librarian: Tidy Up the Arcane Library*, rebuilt around hand-on VR interaction.

---

## Gameplay

- **25 potions, 5 colors.** Bottles are scattered randomly around the shop every round. Each one goes on the shelf that matches its color.
- **Every color has its own shape.** Players who have trouble telling colors apart can sort by silhouette instead.
- **Clear feedback.** A correct bottle snaps into place with a flash, a sound, and a soft buzz in your controller. A shelf rejects the wrong color and tosses the bottle back to you with two quick buzzes.
- **Pip, your fairy guide.** She flies in through the window to explain the game, then hovers near the ceiling. She reacts when you finish a shelf, reach the halfway point, put a bottle on the wrong shelf, or go 45 seconds without sorting anything (she gives you a hint). Poke her with a fingertip to pet her.
- **Timed runs.** The clock starts the first time you grab a bottle, so Pip's intro doesn't count against you. Your top 5 times are written on the chalkboard on the wall and saved between sessions.
- **Bonus: Pip's lucky potion.** A golden potion is hidden in a random spot each round. You don't need it to win, but returning it to the stand on the table earns a star on the chalkboard and a thank-you from Pip.

### Little touches

- The liquid stays level and sloshes when you move a bottle (custom shader plus a damped-spring wobble)
- Bottles glow when you point at them and clink against things (louder when they hit harder)
- Throw a potion into the cauldron and it splashes, puffs smoke in the potion's color, and spits the bottle back out
- An owl sometimes lands on a windowsill, and it flies off if you get too close
- Ambient crickets, crackling candles, a bubbling brew, and a forest outside the windows
- Lost bottles respawn on their own if they fall through the floor, leave the room, or get stuck inside furniture

## Controls

| Action | Input |
|---|---|
| Grab a bottle | Squeeze the **grip** button |
| Grab from a distance | Point the ray at a bottle, then squeeze **grip** |
| Place a bottle | Release it near the shelf of the matching color |
| Move / turn | Thumbsticks (standard VR template locomotion) |
| Pet Pip | Touch her with your fingertip |

## Built With

- **Unity 6** (6000.3.23f1 LTS) with the **Universal Render Pipeline**
- **XR Interaction Toolkit 3.5.1** and **OpenXR**, using the Meta Quest feature set
- **C#** in Visual Studio
- Target headset: **Meta Quest 2**, tested over Quest Link (USB)

## Getting Started

1. Install **Unity 6000.3.23f1** through Unity Hub, including the **Android Build Support** module if you plan to build to the headset.
2. Clone the repo:
   ```bash
   git clone https://github.com/ConHoman/arcane-apothecary.git
   ```
3. In Unity Hub, choose **Add → Add project from disk** and select the cloned folder. The first import takes a few minutes.
4. Open **`Assets/Scenes/GameDev.unity`**. This is the main game scene and the only one in the build.
5. Connect a Quest over Link (or use the XR Interaction Simulator to test without a headset), then press **Play**.

## Project Structure

```
Assets/
├── Scripts/            Gameplay code
│   ├── GameManager.cs      Win check, timer, milestones, win panel
│   ├── PotionBottle.cs     Grab/release, wrong-shelf throwback, hover glow, clinks, respawn
│   ├── PotionSlot.cs       Shelf socket that only accepts its own color
│   ├── BottleSpawner.cs    Scatters one bottle per slot inside spawn areas
│   ├── FairyGuide.cs       Pip: intro, reactions, hints, outro
│   ├── BestTimes.cs        Top 5 times, saved with PlayerPrefs
│   ├── Chalkboard.cs       Shows the best times on the wall
│   ├── GoldenPotion.cs     Hides the bonus potion in a random spot each round
│   ├── BonusPedestal.cs    The golden potion's stand
│   ├── Cauldron.cs         Rippling brew, fire flicker, spits potions back out
│   ├── DayNightCycle.cs    Dusk to night as you sort; moon rises when you win
│   ├── LiquidWobble.cs     Sloshing liquid inside each bottle
│   ├── WindowOwl.cs        The windowsill owl
│   ├── AmbientSounds.cs    Crickets, candles, owl hoots
│   └── Dev/PerformanceMonitor.cs   Frame-time logging for headset testing
├── Editor/             Scene-building tools (Tools > Arcane menu)
├── Prefabs/            Bottle prefabs (Blue, Green, Purple, Red, Yellow, Gold)
├── Models/Generated/   Low-poly potion models made by the Potion Builder
├── Shaders/            Potion liquid shader
├── Audio/              Sound effects and ambience
└── Scenes/GameDev.unity   Main scene
```

### Editor tools

Most of the shop's details are built by editor scripts. Every one of them is safe to re-run, since each replaces whatever it built the last time. They live under **Tools > Arcane** in the Unity menu bar:

| Menu item | What it builds |
|---|---|
| Build Potion Models | Faceted low-poly bottles, a different shape for each color |
| Build Fairy Guide | Pip and her flight path |
| Build Pip Hat | Pip's wobbly witch hat |
| Build Cauldron | Cauldron legs, campfire, rippling brew, bubbles, steam |
| Build Chalkboard | The best-times board |
| Build Bonus Pedestal | The golden potion's stand |
| Build Owl | The owl and its windowsill landing spots |
| Build Alcove | A storage nook off the main room |
| Build Exterior | The forest outside the windows |
| Snap Selected Down (`Ctrl+Shift+D`) | Drops the selected objects onto the surface below them |
| Snap Selected To Wall (`Ctrl+Shift+W`) | Pushes the selected objects flush against the wall behind them |

## Credits

- **3D props:** [KayKit](https://github.com/KayKit-Game-Assets) Dungeon Remastered, Halloween Bits, and Furniture Bits by Kay Lousberg (CC0 1.0)
- **Additional assets:** PolyKebap Potions, ShelfObjects shelf set, DS Furniture Pack 01 by danthaigames
- **Sound:** Sound effects generated with [ElevenLabs](https://elevenlabs.io) Sound Effects (AI-generated); wine cork pop by Universfield
- **Inspiration:** *Librarian: Tidy Up the Arcane Library*

## Author

**Conner** — Computer Information Systems & Technology, University of Pittsburgh at Bradford

