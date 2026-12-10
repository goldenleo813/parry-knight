# Parry Knight

A one-on-one 2D boss duel built around frame-exact parries. Made with Unity 6 (URP 2D).

![Parry timing ring](docs/images/08_ring.png)

**▶ [Play in your browser on itch.io](https://goldenleo813.itch.io/parry-knight)**

## The fight

- When the Warden's blade glows **gold**, a ring shrinks onto the strike and closes on the impact frame. Press **Parry** as it turns white.
- Parries fill his **guard** meter. Break it and he staggers, taking **3× damage**.
- A **red** aura is an unblockable slam: **jump** the shockwaves.
- Below 50% HP he enters phase two: shorter telegraphs and chained slashes.
- A missed parry is labelled **EARLY** or **LATE**.

| Guard broken | Victory |
|---|---|
| ![Guard broken](docs/images/05_guard_broken.png) | ![Victory](docs/images/04_victory.png) |

## Controls

| | Keyboard | Mouse | Gamepad |
|---|---|---|---|
| Move | A / D, ← → | | Left stick |
| Jump (hold for height) | Space | | A |
| Attack (2-hit combo) | J | Left click | X |
| Parry | K | Right click | LB / RB |
| Pause | Esc / P | | Start |

On-screen touch controls appear on mobile.

## How it's built

**Deterministic combat.** `CombatDirector` advances the fight on a fixed 60 Hz tick with an accumulator, independent of render frame rate. Every attack is frame data in a `ScriptableObject` (`Assets/Data`): startup / active / recovery, cancel frame, hitbox, damage, posture damage, hit-stop. The parry window (12 f) and perfect window (5 f) are therefore the same on every machine.

**Hit-stop without time scale.** Hit-stop pauses simulation ticks rather than touching `Time.timeScale`, so it never fights with pause or the end-of-fight slow motion.

**Responsive input.** 8-frame input buffer, 6-frame coyote time, variable jump height, attack recovery cancelled by parry, and an attack assist that turns the knight toward an enemy he is standing inside. Input goes through the Input System's project-wide actions; the game never reads devices directly.

**Readable boss.** The Warden's moves are telegraphed by colour (gold = parryable, red = jump). The timing ring is driven by `WardenBoss.FramesUntilImpact`, which accounts for lunge travel and only cues strikes that can actually reach the knight.

**Single owner of run state.** `GameLoop` owns Ready → Running → Paused → Won / Lost and raises events; UI, audio, camera and feel systems only react to them.

**Generated content.** All sprites, materials, the arena scene and the UI are created by an editor script (`Parry Knight > Rebuild Arena`). All sound effects are synthesized at runtime (`SynthSfx`). Tuned attack data is kept when the scene is rebuilt.

**Feel.** Cinemachine impulse shake, particle sparks, flash, callouts, parallax background, hit flashes and synthesized audio with a 10-voice pool.

### Layout

```
Assets/
  Scripts/
    Combat/   Fighter, PlayerKnight, WardenBoss, AttackData, Arena
    Game/     GameLoop, CombatDirector, FeelDirector, PlayerInputBridge, CameraRig
    Visual/   KnightView, WardenView, ParallaxLayer
    UI/       HudView, ShellView, TouchControls, SafeAreaFitter
    Audio/    SynthSfx, AudioDirector
    Core/     Palette, Ease
  Editor/     ParryKnightBuilder (scene generator), WebBuild
  Data/       Attack frame data
  Scenes/     Arena.unity
```

## Running it

To just play, use the [itch.io page](https://goldenleo813.itch.io/parry-knight). To open the project:


1. Open the project with **Unity 6000.7.0f1** (Unity 6.7).
2. Open `Assets/Scenes/Arena.unity` and press Play. Click the Game view so it receives keyboard input.
3. Browser build: `Parry Knight > Build WebGL for itch.io` writes to `Builds/WebGL`.
