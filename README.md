# Street Gauge 1.1

*[Español](README.es.md)*

**[Download](../../releases/latest)** · [All my GTA V mods](https://linxklawyt.github.io/klaw-gta-mods/)

Rev counter with the gear and the speed for the story mode of GTA V. Everything is drawn by the mod.

- Four styles (needle, digital, classic and race) and nine colours.
- Gear, speed in km/h or mph, and a light when it is time to change up.
- Bars for the turbo and the state of the engine.
- Size, position and opacity from the menu.

![Preview](preview.png)

## Requirements

- GTA V **Legacy**, story mode. Not for GTA Online or GTA V Enhanced.
- [ScriptHookV](https://www.dev-c.com/gtav/scripthookv/)
- [ScriptHookVDotNet 3](https://github.com/scripthookvdotnet/scripthookvdotnet-nightly/releases), 3.7 or newer
- [NativeUICompat](https://github.com/LINXKLAWYT/NativeUICompat) (included)

## Installation

1. Close the game.
2. Copy the `scripts` folder of the ZIP into the folder of GTA V, where `GTA5.exe` is.
3. Get in a vehicle. The menu opens with the key on the left of 1 (`\` or `º`, it depends on the keyboard). It can be changed in *Keys*.

## More styles

The language is in *Settings*: English and Spanish.

Each folder inside `scripts/StreetGauge/Skins` is a style: PNG images of the same size, with the centre of the dial in the middle, and a file `skin.txt`:

```
[skin]
name = My style
background = back.png, dial.png
needle = needle.png
angle_from = -120
angle_to = 120
needle_full = 0.9
gear = 0 -0.16 0.08 FFFFFF
speed = 0 0 0.14 FFFFFF
```

The needle points up in its image. `gear` and `speed` are x, y, height and colour: 0 0 is the centre and 1 the width of the image. Optional: `night`, `background_mph`, `unit`, `health`, `shift_image` and `shift`.

## Status

Works in the game with build **1.0.3889.0**.

## Build

With the [.NET SDK](https://dotnet.microsoft.com/download) and Git:

```
git clone https://github.com/LINXKLAWYT/NativeUICompat
git clone https://github.com/LINXKLAWYT/StreetGauge
dotnet build -c Release StreetGauge/src
```

`tests` has the checks.

## Made with AI

The code was written with an AI (Claude). The idea, the decisions and the tests in the game are by Klaw.

## Credits and licence

You can use it for free, and read and edit the code for yourself. To upload it to another place, edited or not, or include it in a mod pack, [ask for permission](https://github.com/LINXKLAWYT/StreetGauge/issues) first. Please share the link instead. See `LICENSE`.
