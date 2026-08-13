using HarmonyLib;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    // STABILITY PATCH FOR WINDOWS 11 (Removes the Win32Exception with the missing SubnauticaMonitor.exe)
    // Fix issue with:
    // Win32Exception: ApplicationName='SubnauticaMonitor.exe', CommandLine='33996 10 C:/Users/Simeon/AppData/Local/Temp/Unknown Worlds/Subnautica\monitor.in C:/Users/Simeon/AppData/Local/Temp/Unknown Worlds/Subnautica\monitor.out', CurrentDirectory='', Native error = The system cannot find the file specified.
    // at System.Diagnostics.Process.StartWithCreateProcess(System.Diagnostics.ProcessStartInfo startInfo) [0x002dc] in <ae22a4e8f83c41d69684ae7f557133d9>:0
    // at System.Diagnostics.Process.Start() [0x0003a] in <ae22a4e8f83c41d69684ae7f557133d9>:0
    // at(wrapper remoting-invoke-with-check) System.Diagnostics.Process.Start()
    // at MonitorLauncher.Start()[0x00133] in <44640028752f4a3fa44ae650c0744fda>:0
    public static class PreventMonitorLauncherCrashPatch
    {
        public static MethodBase GetTargetMethod()
        {
            System.Type monitorType = AccessTools.TypeByName("MonitorLauncher");
            if (monitorType != null)
            {
                return AccessTools.Method(monitorType, "Start");
            }
            return null;
        }

        public static bool Prefix()
        {
            if (!Initializer.Config.PreventMonitorLauncherCrashPatch) return true;
            Debug.LogWarning("[GPS-SHIELD] MonitorLauncher.Start intercepted. Safely prevented invalid SubnauticaMonitor.exe Win32 crash!");
            // Completely suppress the launch of the broken game monitor, clearing the log of Windows system errors
            return false;
        }
    }
}
