# AI Agent Mission & Project Rules: Subnautica Locator Mod

This document defines the architecture, environment constraints, and strict invariant rules for the Locator Mod project. 
AI Agents must read and strictly adhere to these rules before writing any code or modifying files.

---

## 1. Project Overview & Environment Context
* **Project Name:** Locator Mod (for Subnautica v65786 / Legacy Version)
* **Target Game:** Subnautica (Unity Engine, Mono/Legacy Unity build)
* **Modding Framework:** QModManager v4.4.4 (Legacy branch)
* **Project Type:** Class Library (.NET Framework 4.8)
* **Build System:** Generated via CMake, compiled using MSBuild / Visual Studio 2022 (v17)

---

## 2. System Invariants & Constraints (NEVER BREAK)
*Breaking these rules will break the build or crash the game at runtime.*

* **C# Version Constraint:** 
  * Target is .NET Framework 4.8. NEVER use modern C# features (e.g., records, top-level statements, init-only setters, pattern matching from C# 9+, file-scoped namespaces).
  * Use syntax compatible with C# 7.3 / 8.0 depending on the MSBuild version.
* **CMake & Project Generation Invariant:**
  * NEVER modify `Locator.csproj` directly. The project is generated dynamically.
  * Any changes to project references, source files, or build configurations MUST be done inside `${CMAKE_CURRENT_SOURCE_DIR}/Locator.csproj.in` or `CMakeLists.txt`.
* **Unity-Specific Main Thread Invariant:**
  * Subnautica is built on Unity. NEVER access GameObject properties, Transform components, or call Unity API functions from secondary background threads. 
  * All scanning logic interacting with game objects MUST run on the Unity Main Thread.
* **Game/Mod State Safety:**
  * Always use null-conditional operators (`?.`) when referencing third-party mod components to prevent cascading NullReferenceExceptions if a specific mod is missing.

---

## 3. Verification & Build Workflow (DoD)
*Before finishing a task, the Agent should follow these exact steps:*

1. **Generation:** Run code generation tool if files were added:
   `cmake -B build -G "Visual Studio 17 2022" -DSUBNAUTICA_DIR="C:/Games/Installed/Subnautica"`
2. **Compilation:** Build the project by `dotnet build build\Locator.csproj --configuration Release -p:Platform=AnyCPU` and check output on errors
3. **Validation:** Ensure the `build\bin\Release\Locator.dll` is present

---

## 4. Communication & Coding Style
* **Language:** Write code comments and log strings in English. Communicate with the user in Russian.
