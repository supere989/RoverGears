# Rover Gears

Shift between four forward speed limits in **The Planet Crafter**. Use Low to park inside a base and Overdrive to cross open terrain. Speed upgrades still count.

[Install on Thunderstore](https://thunderstore.io/c/the-planet-crafter/p/supere989/RoverGears/) · [Driving guide](https://thunderstore.io/c/the-planet-crafter/p/supere989/RoverGears/wiki/) · [Full source](https://github.com/supere989/RoverGears/blob/main/src/RoverGears.cs) · [Changelog](https://github.com/supere989/RoverGears/blob/main/CHANGELOG.md)

## Installation

Install with r2modman and start the game modded. For a manual installation, install BepInEx 5 and copy `plugins/RoverGears.dll` from the Thunderstore ZIP into `BepInEx/plugins`. Keep only one copy of the plugin. To uninstall, close the game and disable the mod or remove the DLL.

## Controls

While driving with menus closed, press **[** to downshift or **]** to upshift. A brief HUD message shows the selected gear. Each drive starts in Full.

| Low | Trail | Full | Overdrive |
| ---: | ---: | ---: | ---: |
| 25% | 50% | 100% | 125% |

These percentages change the forward speed limit. Downshifting leaves braking to the driver. Reverse is unchanged.

After the first launch, close the game and edit `Downshift` and `Upshift` under `[Controls]` in `BepInEx/config/local.planetcrafter.rovergears.cfg`. The defaults are `LeftBracket` and `RightBracket`.

Built against The Planet Crafter 2.210. Shifting requires local control of the rover. Multiplayer driving remains unverified. Check `BepInEx/LogOutput.log` for Rover Gears messages. Package 1.0.1 uses the original 1.0.0 DLL.

## Build from source

Clone the [repository](https://github.com/supere989/RoverGears) and run the following from its root in Bash with the .NET 8 SDK installed. Supply the paths to your own game and BepInEx installations.

```bash
bash build.sh "/path/to/The Planet Crafter/Planet Crafter_Data/Managed" "/path/to/BepInEx/core"
```

The script compiles `src/RoverGears.cs` to `build/RoverGears.dll`. It reads the game and loader assemblies locally. No game files are included or modified.

Developed with AI assistance by supere989.
