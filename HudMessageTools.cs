using HarmonyLib;
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace Locator
{
    public static class HudMessageTools
    {
        public static void ClearHudMessages()
        {
            try
            {
                // 1. Extract the private static instance of the game's message manager
                FieldInfo mainField = AccessTools.Field(typeof(ErrorMessage), "main");
                if (mainField == null) return;

                ErrorMessage mainInstance = mainField.GetValue(null) as ErrorMessage;
                if (mainInstance == null) return; // If we are still in the main menu and the instance doesn't exist — exit

                // 2. Extract the private list of active messages on screen
                FieldInfo messagesField = AccessTools.Field(typeof(ErrorMessage), "messages");
                // Extract the private method that returns a text block to the pool, to free Unity's memory
                MethodInfo releaseEntryMethod = AccessTools.Method(typeof(ErrorMessage), "ReleaseEntry", new Type[] { typeof(Text) });

                if (messagesField != null && releaseEntryMethod != null)
                {
                    // Get the list itself (since the type of the internal _Message structure is private, we work through the IList interface)
                    System.Collections.IList messagesList = messagesField.GetValue(mainInstance) as System.Collections.IList;

                    if (messagesList != null && messagesList.Count > 0)
                    {
                        // Iterate the list from end to start to safely remove elements
                        for (int i = messagesList.Count - 1; i >= 0; i--)
                        {
                            object messageObj = messagesList[i];
                            if (messageObj == null) continue;

                            // Use reflection to extract the private field "entry" (UnityEngine.UI.Text component) from the _Message structure
                            FieldInfo entryField = messageObj.GetType().GetField("entry", BindingFlags.Public | BindingFlags.Instance);
                            Text entryText = entryField?.GetValue(messageObj) as Text;

                            if (entryText != null)
                            {
                                // Return the UI text back to the game's pool (this will disable it on screen and free RAM)
                                releaseEntryMethod.Invoke(mainInstance, new object[] { entryText });
                            }
                        }

                        // Completely clear the list itself
                        messagesList.Clear();

                        // Reset the vertical screen offset so new large messages go exactly from bottom to top
                        FieldInfo offsetYField = AccessTools.Field(typeof(ErrorMessage), "offsetY");
                        if (offsetYField != null) offsetYField.SetValue(mainInstance, 0f);

                        Debug.LogWarning("[GPS-SHIELD] HUD Text Canvas successfully forced to clear.");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[GPS-SHIELD] Error during forced HUD clear: " + ex.Message);
            }
        }
    }
}
