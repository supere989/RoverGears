![Rover Gears illustration of a rover crossing an alien desert](https://raw.githubusercontent.com/supere989/RoverGears/main/docs/rover-gears.png)

# Rover Gears

Shift between four forward speed limits in **The Planet Crafter**. Use Low to park inside a base and Overdrive to cross open terrain. Speed upgrades still count.

[Install on Thunderstore](https://thunderstore.io/c/the-planet-crafter/p/supere989/RoverGears/) · [Driving guide](https://thunderstore.io/c/the-planet-crafter/p/supere989/RoverGears/wiki/) · [Full source](https://github.com/supere989/RoverGears/blob/main/src/RoverGears.cs) · [Changelog](https://github.com/supere989/RoverGears/blob/main/CHANGELOG.md)

## Installation

Install with r2modman and start the game modded. For a manual installation, install BepInEx 5 and copy `plugins/RoverGears.dll` from the Thunderstore ZIP into `BepInEx/plugins`. Keep only one copy of the plugin.

## Microchip - Rover Transmission

1. At the vehicle crafting station, craft **Microchip - Rover Transmission** with **1 Silicon, 1 Magnesium and 1 Aluminium**.
2. Open the rover's equipment panel and install the chip in a free equipment slot. Carrying it in your backpack or the rover's cargo does not activate it.
3. Take the driver's seat. The shifter above health shows the current gear. Speed upgrades still apply before the selected limit.

Each rover needs its own chip by default. Removing it restores the rover's usual driving controls. To use the earlier behavior on all rovers, turn off **F7 → Rover Gears → General → RequireTransmissionChip**.

**Shared worlds** — Use the same chip-enabled version on the host and all clients. A client without the item definition may fail to load it. Multiplayer needs live testing.

**Before uninstalling or downgrading**, unequip and recycle every transmission chip, including those in storage. Clear any pinned chip recipe, save, then exit. The game skips unknown item IDs when loading a world. Turning off the chip requirement leaves the item registered while the mod is installed.

## Controls

While driving with menus closed, scroll **up** to upshift or **down** to downshift. **[** and **]** still shift down and up. Each drive starts in Full by default.

Under **F7 → Rover Gears → Controls → MouseWheel**, choose **Normal**, **Inverted** to swap directions, or **Off** to use only the keys. A wheel movement and keypress in the same frame give at most one shift. Opposite requests cancel.

The transparent shifter above health highlights the selected numbered tab and shows the gear name and configured forward limit. Overdrive lights up orange. Toggle it with **F7 → Rover Gears → HUD → ShowGearIndicator**. The brief shift message has its own timer.

| Low | Trail | Full | Overdrive |
| ---: | ---: | ---: | ---: |
| 25% | 50% | 100% | 125% |

These percentages change the forward speed limit. Downshifting leaves braking to the driver. Reverse is unchanged.

## Trail in action (1.1.0)

![In-game view of the rover beside a lake with the Trail 50% notification at the bottom of the screen](https://raw.githubusercontent.com/supere989/RoverGears/main/docs/trail-50.jpg)

From **Full**, tap `[` once to enter **Trail**. The message below the rover shows **2/4** for second gear and **50%** for half your upgraded forward speed limit. Tap `[` again for **Low** when parking. On open terrain, tap `]` to shift back up one gear at a time.

## Settings

With optional ModConfMenu installed, press **F7 → Rover Gears**. Select **Reset** inside Rover Gears to restore just this mod's defaults.

- **General** — Switch Enabled off for stock driving. StartingGear applies on entry. RememberLastGear is off by default. Enable it to reuse your gear between drives until you turn it off, disable Rover Gears or quit the game.
- **Speed** — Set each gear independently from 1% to 200% of upgraded forward speed. Changes apply while driving. Higher speeds can make steering difficult.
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
