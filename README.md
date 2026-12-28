# SmoothZoom (AuroraPatch mod)

**Targets Aurora C# 3.3.1.** (Requires **NoModCheck** because it patches game methods via Harmony.)

Makes zooming **glide smoothly** instead of jumping straight to the next step on the **tactical map** (mouse wheel and toolbar buttons), **galactic map**, and **3D galactic view**. Aurora still decides how far each wheel notch or button press zooms and enforces its own limits—this mod only draws the steps in between.

| Map | Hooked Method | Notes |
|---|---|---|
| **Tactical map** | `a3.a6(co, lc)` | Mouse wheel and toolbar buttons; rebuilds and redraws the view smoothly via `a3.bm(lc)` |
| **Galactic map** | `aj.ck(bool)` | Animates scale alongside `aj.hu` and `aj.h7` |
| **3D galactic view** | `bh.a(object, MouseEventArgs)` | Animates the 3D map zoom field (`bh.f`) |

> [!CAUTION]
> **Do not report bugs on a modded save file.** Never submit bug reports to the Aurora developer using a save file created or played with this (or any other) mod installed.

## What problem it solves

In vanilla Aurora, every mouse-wheel notch or zoom button press snaps the map straight to its new scale. **SmoothZoom** interpolates the zoom on a logarithmic curve based on elapsed time so zooming in and out feels equally responsive across all three maps, while ending exactly on Aurora's own zoom value.

## Install (pre-built `.zip`)

1. Ensure **AuroraPatch** is already installed in your Aurora folder (providing `AuroraPatch.exe` and `0Harmony.dll`), along with **NoModCheck**.
2. Download the release `.zip` and extract it into `<Aurora>\Patches\` so that `SmoothZoom.dll` sits inside `<Aurora>\Patches\SmoothZoom\`.
3. Launch Aurora via `AuroraPatch.exe`, tick **SmoothZoom**, and check `AuroraPatch.log` for:
   ```text
   [SmoothZoom] tactical map ready.
   [SmoothZoom] galactic map ready.
   [SmoothZoom] 3D map ready.
   ```

## Building from source

If you prefer to compile the mod yourself (or adjust the animation feel in `SmoothZoom.cs`):

1. Close Aurora, and ensure the **.NET Framework 4.8 targeting pack** and **.NET SDK** are installed.
2. *(Optional)* Edit `Smoothness` near the top of `SmoothZoom.cs` (milliseconds; default `55.0` — `30` is snappier, `100` is floatier).
3. Open a terminal in the project folder and run:
   ```powershell
   dotnet build -c Release -p:AuroraRoot="C:\Path\To\Aurora"
   ```
   *(Replace `"C:\Path\To\Aurora"` with the path to your Aurora 3.3.1 installation folder.)*
4. The build automatically copies `SmoothZoom.dll` into `<Aurora>\Patches\SmoothZoom\`.

*(Note: Debug symbols are disabled with `<DebugType>none</DebugType>` and `<DebugSymbols>false</DebugSymbols>` in `SmoothZoom.csproj` so no local paths are embedded in the compiled `.dll`.)*