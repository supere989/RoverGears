![Rover Gears illustration of a rover crossing an alien desert](https://raw.githubusercontent.com/supere989/RoverGears/main/docs/rover-gears.png)

# Rover Gears

Shift between four or five forward speed limits in **The Planet Crafter**. Use Low to park inside a base and the highest gear to cross open terrain.

**[Download the latest GitHub release](https://github.com/supere989/RoverGears/releases/latest)** · [All builds and release notes](https://github.com/supere989/RoverGears/releases)

[Install on Thunderstore](https://thunderstore.io/c/the-planet-crafter/p/supere989/RoverGears/) · [Driving guide](https://thunderstore.io/c/the-planet-crafter/p/supere989/RoverGears/wiki/) · [Full source](https://github.com/supere989/RoverGears/blob/main/src/RoverGears.cs) · [Changelog](https://github.com/supere989/RoverGears/blob/main/CHANGELOG.md)

## Installation

Close the game. Under **Assets** on the release page, download the mod ZIP with the version in its name. GitHub's source archives contain the project files only. Import the mod ZIP as a local mod in r2modman, or install BepInEx 5 and copy `plugins/RoverGears.dll` from the ZIP into `BepInEx/plugins`. Keep only one copy of the plugin and start the game modded.

**Before playing** — Back up your world and use the same build for all players. The five-speed build passed automated checks. Live crafting, save reload and multiplayer still need in-game verification.

## Microchip - Rover Transmission

1. At the vehicle crafting station, craft **Microchip - Rover Transmission** with **1 Silicon, 1 Magnesium and 1 Aluminium**.
2. Equip both the transmission chip and **T3 or T4 Speed Increase** on the same rover. Items in your backpack or the cargo hold do not count.
3. Take the driver's seat. The shifter above health shows the current gear. Speed upgrades still apply before the selected limit.

Removing either item hides the shifter and restores normal driving. Turning off **F7 → Rover Gears → General → RequireTransmissionChip** enables four speeds on any rover.

## Five-speed upgrade

Once **T4 Speed Increase** unlocks, the vehicle crafting station also offers **Microchip - Rover Transmission T2**.

1. Move the original four-speed transmission chip from the rover to your backpack.
2. Craft the T2 transmission using **one original transmission chip and one Aluminium**.
3. Install the new chip in the original slot alongside **T4 Speed Increase**. The shifter now has five positions. The speed upgrade stays on the rover.

The original chip still gives four gears with T3 or T4. Pairing the T2 transmission with T3 also gives four gears. Fifth requires both the T2 transmission and T4 Speed Increase, even with the F7 override.

**Shared worlds** — Use the same build on the host and all clients. Earlier previews may share the same version number and lack the T2 item definition. Multiplayer needs live testing.

**Before uninstalling or downgrading**, unequip and recycle every transmission chip, including those in storage. Clear any pinned chip recipe, save, then exit. The game skips unknown item IDs when loading a world. Turning off the chip requirement leaves the item registered while the mod is installed.

## Controls

While driving with menus closed, scroll **up** to upshift or **down** to downshift. **[** and **]** still shift down and up. Each drive starts in Full by default.

Under **F7 → Rover Gears → Controls → MouseWheel**, choose **Normal**, **Inverted** to swap directions, or **Off** to use only the keys. A wheel movement and keypress in the same frame give at most one shift. Opposite requests cancel.

The transparent shifter above health highlights the selected numbered tab and shows the gear name and configured forward limit. Overdrive lights up orange. Toggle it with **F7 → Rover Gears → HUD → ShowGearIndicator**. The brief shift message has its own timer.

| Transmission | 1 · Low | 2 · Trail | 3 · Full | 4 · Overdrive | 5 · Max |
| --- | ---: | ---: | ---: | ---: | ---: |
| Four-speed | 25% | 50% | 100% | 125% | — |
| Five-speed with T4 | 20% | 40% | 80% | 100% | 125% |

The five-speed transmission preserves the first four T3 road speeds. It multiplies each configured limit by `(100 + T3 bonus) / (100 + T4 bonus)`. With the game's +300% and +400% bonuses, that factor is 0.8. Fifth uses your Overdrive setting directly against T4 speed. The HUD rounds percentages for display.

These percentages change the forward speed limit. Downshifting leaves braking to the driver. Reverse is unchanged.

## Trail in action (1.1.0)

![In-game view of the rover beside a lake with the Trail 50% notification at the bottom of the screen](https://raw.githubusercontent.com/supere989/RoverGears/main/docs/trail-50.jpg)

From **Full**, tap `[` once to enter **Trail**. The message below the rover shows **2/4** for second gear and **50%** for half your upgraded forward speed limit. Tap `[` again for **Low** when parking. On open terrain, tap `]` to shift back up one gear at a time.

## Settings

With optional ModConfMenu installed, press **F7 → Rover Gears**. Select **Reset** inside Rover Gears to restore just this mod's defaults.

- **General** — Switch Enabled off for stock driving. StartingGear applies on entry. RememberLastGear is off by default. Enable it to reuse your gear between drives until you turn it off, disable Rover Gears or quit the game.
- **Speed** — Set the four base limits from 1% to 200%. Overdrive also sets the fifth gear's top speed. Changes apply while driving. Higher speeds can make steering difficult.
- **Controls** — Set Downshift and Upshift to different keys. Defaults are `LeftBracket` and `RightBracket`.
- **HUD** — Set NotificationSeconds from 0 to 10 seconds. The default is 1.6. Zero hides shift messages.

Without ModConfMenu, launch once and close the game. Edit `BepInEx/config/local.planetcrafter.rovergears.cfg` and relaunch.

Built against The Planet Crafter 2.210. Shifting requires local control of the rover. Multiplayer driving remains unverified. Check `BepInEx/LogOutput.log` for Rover Gears messages.

## Build from source

Clone the [repository](https://github.com/supere989/RoverGears) and run the following from its root in Bash with the .NET 8 SDK, rsvg-convert, ImageMagick 7 and DejaVu Sans installed. Supply the paths to your own game and BepInEx installations.

```bash
bash build.sh "/path/to/The Planet Crafter/Planet Crafter_Data/Managed" "/path/to/BepInEx/core"
```

The script compiles `src/RoverGears.cs` to `build/RoverGears.dll`. It reads the game and loader assemblies locally. No game files are included or modified.

Developed with AI assistance by supere989.
