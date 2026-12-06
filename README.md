<p align="center">
  <img src="SolarExpanse.ShoppingList.png" alt="Shopping List — retro-futurist poster" width="512">
</p>

# Shopping List

A BepInEx 5 / Harmony mod for **Solar Expanse** that lets you keep a running
shopping list of the resources needed to build things. Ctrl+click a facility or
spacecraft row and its resource costs are added to a compact panel between the
notifications and the speed menu.

## Controls

- **Ctrl + Left click** a build item — add its resource costs.
- **Ctrl + Right click** the same item — remove one of its contributions.
- **CLEAR** — empty the list.

The list aggregates by resource, so adding several items shows the combined
metal, rare metals, etc. Removing an item subtracts only that item’s
contribution, not the whole list.

## Supported item rows

- facility rows in the **Choose Facility** build window
- spacecraft / launch-vehicle rows in the **Spacecraft Construction** window

Market offers, research and factory production recipes are not included yet.

## Display

The panel sits in the top bar between the notification panel and the speed menu.
Each entry shows the resource icon and the aggregated amount. The background is
a low-opacity theme colour so the game’s existing top-bar gradient shows through;
adjust `PanelOpacity` if you want it more or less visible.

## Requirements

- Solar Expanse (Steam), built and tested against 0.26.12.2.15.
- **BepInEx 5** (Windows x64 build; tested with 5.4.23.6).

The mod references the game’s `Assembly-CSharp.dll` at build time. If a patch
target is missing in a future game version, it logs a warning and leaves vanilla
behaviour in place.

## Install

1. Close the game.
2. Copy `SolarExpanse.ShoppingList.dll` into
   `<Solar Expanse>/BepInEx/plugins/ShoppingList/`.
3. Start the game and check `BepInEx/LogOutput.log` for:

   ```
   [Info   :Shopping List] Shopping List 1.0.0 loaded; 2 click patch(es) applied.
   ```

## Config

`BepInEx/config/jason.solarexpanse.shoppinglist.cfg`:

```ini
[General]
Enabled = true

[Display]
PanelOpacity = 0.28       ; 0 = fully transparent, 1 = solid

[Debug]
Verbose = false
```

Set `Verbose = true` to log each add/remove, useful if a click does not register.

## Build

```bash
./build.sh
```

Requires the .NET SDK and a Solar Expanse install containing BepInEx 5 and
`Assembly-CSharp.dll`. Set `DOTNET=/path/to/dotnet` if the SDK is not on
`PATH`. The build copies the DLL into
`<game>/BepInEx/plugins/ShoppingList/`.

## Steam Workshop

Workshop page: <https://steamcommunity.com/sharedfiles/filedetails/?id=3852044236>

Upload from the in-game console on the title/main-menu screen:

```
SendToWorkshop jason.solarexpanse.shoppinglist "BepInEx"
```

For later updates, pass the Workshop ID as the third argument:

```
SendToWorkshop jason.solarexpanse.shoppinglist "BepInEx" 3852044236
```

> **The open console swallows every mouse click.** Close it with the **X in
> its upper-left corner** before clicking the uploader’s OK button.

The in-game uploader only writes the version number, so the Workshop
description is maintained by hand from [`workshop_description.txt`](workshop_description.txt).

## License and credits

The plugin’s own code is MIT licensed (see `LICENSE`). BepInEx and Harmony are
compile-time references and are not redistributed here; see
`THIRD_PARTY_NOTICES.md`.

Solar Expanse and all related content are © SpaceOps. This is an unofficial,
fan-made mod with no affiliation with or endorsement from SpaceOps. All rights
to the game and its assets remain with them.

Repository: <https://github.com/Grokent/solar_expanse_shopping_list>
