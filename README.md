# Locator
## About Project
This project provides Locator feature to Subnautica (v65786 or newer) as QModManager (v4.4.4 for Legacy version) based mod.
- It replace original tab Gallery in PDA with tab Locator which allow:
	- select what to search: "Unexplored", "Unexplored+", concrete resource or technology
	- set search radius
	- set scanner mode: "Show statistics", "Show advanced statistics", "Show 3D markers"
- Also this project provides multiple fixes and new features for:
	- **Sea to Sea mod: Enable 0,0,0 Garbage Fix (partial fix by: Prevent prefab clones spawn garbage at coordinates 0,0,0)**
	- **Sea to Sea mod: Force Deconstruct Alien Containment (Enable Force Deconstruct Alien Containment With Alt+Q)**
	- Sea to Sea mod: MoraleSystem Crash Fix
	- Sea to Sea mod: Mute DIAlterra Warnings
	- **Sea to Sea mod: Morale Fixed Value Patch**
	- **For Sea to Sea mod: Extend map size and and allows you to change the color of map notes with Ctrl + RMB in SubnauticaMap (v1.5.4 for Legacy)**
	- Repair Propeller Hand Fix
	- QuickSlotsPlus Crash Fix
	- SubnauticaMap Crash Fix
	- SubnauticaMonitor.exe Launcher Crash Fix
	- SMLHelper No Prefab Found Fix
	- Debug Tools (F4 / Shift+F4 for check and clean 0,0,0 Garbage Anomaly)

## Build
- cmake -B build -G "Visual Studio 17 2022" -DSUBNAUTICA_DIR="Path to Subnautica installation folder, for example: C:/Program Files (x86)/Steam/steamapps/common/Subnautica"
- open Locator.csproj (not SubnauticaMod.sln) in Visual Studio 2022
 - build Release | Any CPU
 - save generated Locator.sln
