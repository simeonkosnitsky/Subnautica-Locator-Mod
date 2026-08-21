cmake_minimum_required(VERSION 3.16)

# We use NONE so that CMake does not try to mix in C++ compilers
project(SubnauticaMod NONE)

#1. Checking the path to Subnautica
set(SUBNAUTICA_DIR "" CACHE PATH "Path to Subnautica installation folder")
if(NOT SUBNAUTICA_DIR)
    message(FATAL_ERROR "Please specify SUBNAUTICA_DIR")
endif()

# Convert paths to Windows-style with backslashes for .csproj
file(TO_NATIVE_PATH "${SUBNAUTICA_DIR}/Subnautica_Data/Managed" MANAGED_DIR)
file(TO_NATIVE_PATH "${SUBNAUTICA_DIR}/BepInEx" BEPINEX_DIR)
file(TO_NATIVE_PATH "${SUBNAUTICA_DIR}" SUBNAUTICA_DIR)

# 2. List of source files
set(PROJECT_SOURCES
    "Properties/AssemblyInfo.cs"
    "Config.cs"
    "DebugTools.cs"
    "ExtendSubnauticaMapBoundsPatch.cs"
    "FixSeamothPropellerHandPatch.cs"
    "ForceDeconstructBaseModulesWithAltPatch.cs"
    "HudMessageTools.cs"
    "Locator.cs"
    "LocatorMainPatch.cs"
    "LocatorUiController.cs"
    "MoraleSystemFixPatch.cs"
    "MuteDIAlterraAssemblyWarningPatch.cs"
    "PreventEntitySpawnerCrashPatch.cs"
    "PreventMonitorLauncherCrashPatch.cs"
    "PreventPrefabSpawnGarbageCachePatch.cs"
    "PreventQuickSlotsPlusCrashPatch.cs"
    "PreventSubnauticaMapCrashPatch.cs"
    "PreventWaterBarAwakeCrashPatch.cs"
    "Protobuf_SaveShield_Patch.cs"
    "Protobuf_Serialize_Spy_Patch.cs"
    "LocalizationManager.cs"
    "NoteColorCycle.cs"
)

# 3. Translate relative file paths into <Compile Include="..." /> tags
set(CS_COMPILE_TAGS "")
foreach(source_file ${PROJECT_SOURCES})
# Get the full path to the source code file
    get_filename_component(full_path "${source_file}" ABSOLUTE)
    file(TO_NATIVE_PATH "${full_path}" native_full_path)

# Generate an XML string
    string(APPEND CS_COMPILE_TAGS "    <Compile Include=\"${native_full_path}\" />\n")
endforeach()

#4 Generate the perfect .csproj from our template
configure_file(
    "${CMAKE_CURRENT_SOURCE_DIR}/Locator.csproj.in"
    "${CMAKE_CURRENT_BINARY_DIR}/Locator.csproj"
    @ONLY
)

message(STATUS "Project successfully generated at: ${CMAKE_CURRENT_BINARY_DIR}/Locator.csproj")
