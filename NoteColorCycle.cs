using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// =====================================================================
//  NoteColorCycle
//
//  RightClick on a note cycles its icon color:
//  white → yellow → red → green → blue → white ...
//  LeftClick on a note opens the edit form (original behavior).
//
//  Color is persisted in the mod's config.json via
//  LocatorConfig.NoteColors (Dictionary<string,int>).
//
//  IMPORTANT: No direct reference to SubnauticaMap assembly.
//  All SubnauticaMap type interactions use reflection.
//
//  Registration:
//    ManualPatch(typeof(NoteColorCycleCreatePatch), h);
//    ManualPatch(typeof(NoteColorCycleLoadPatch),  h);
// =====================================================================

namespace Locator
{
    // =================================================================
    //  MonoBehaviour attached to each Note GameObject
    // =================================================================
    public class NoteColorCycler : MonoBehaviour
    {
        public static readonly Color[] Colors = new Color[]
        {
            new Color(1f, 1f, 1f, 1f),              // 0: white
            new Color(1f, 1f, 0f, 1f),              // 1: yellow
            new Color(1f, 0.588f, 0.588f, 1f),     // 2: red
            new Color(1f, 0.667f, 1f, 1f),         // 3: green
            new Color(0.392f, 1f, 1f, 1f)          // 4: blue
        };

        public int colorIndex = 0;
        public string savedKey = "";
        public object ctrl; // reference to SubnauticaMap.Controller (for notesList access)

        public void ApplyColor()
        {
            Image img = GetComponent<Image>();
            if (img != null) img.color = Colors[colorIndex];
        }

        public void ToggleColor()
        {
            colorIndex = (colorIndex + 1) % Colors.Length;
            ApplyColor();
            Persist();
        }

        private void Persist()
        {
            try
            {
                if (string.IsNullOrEmpty(savedKey)) return;
                var cfg = Initializer.Config;
                if (cfg == null) return;
                if (cfg.NoteColors == null)
                    cfg.NoteColors = new System.Collections.Generic.Dictionary<string, int>();

                // Clean up stale entries: keep only keys matching currently existing notes
                if (ctrl != null)
                {
                    try
                    {
                        object listObj = NoteColorHelper.GetFieldVal(ctrl, "notesList");
                        if (listObj is IList list)
                        {
                            var validKeys = new System.Collections.Generic.HashSet<string>();
                            foreach (object n in list)
                            {
                                if (n == null) continue;
                                string mapName = NoteColorHelper.GetProp(n, "map") as string ?? "";
                                object pos = NoteColorHelper.GetProp(n, "position");
                                if (pos is Vector2 v2)
                                    validKeys.Add(string.Format("{0}|{1},{2}", mapName, v2.x, v2.y));
                                else if (pos is Vector3 v3)
                                    validKeys.Add(string.Format("{0}|{1},{2}", mapName, v3.x, v3.z));
                            }

                            // Remove stale entries
                            var toRemove = new System.Collections.Generic.List<string>();
                            foreach (var kvp in cfg.NoteColors)
                            {
                                if (!validKeys.Contains(kvp.Key))
                                    toRemove.Add(kvp.Key);
                            }
                            foreach (string key in toRemove)
                                cfg.NoteColors.Remove(key);
                        }
                    }
                    catch { /* non-critical: skip cleanup if anything fails */ }
                }

                cfg.NoteColors[savedKey] = colorIndex;
                cfg.Save();
            }
            catch (Exception ex)
            {
                Debug.LogError("[GPS-MAP-NOTE] Persist: " + ex);
            }
        }

        public void ApplySaved()
        {
            try
            {
                if (string.IsNullOrEmpty(savedKey)) return;
                var cfg = Initializer.Config;
                if (cfg == null) return;
                if (cfg.NoteColors != null && cfg.NoteColors.TryGetValue(savedKey, out int idx))
                {
                    colorIndex = idx;
                    ApplyColor();
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[GPS-MAP-NOTE] ApplySaved: " + ex);
            }
        }
    }

    // =================================================================
    //  SHARED HELPER — pure reflection, no SubnauticaMap types
    // =================================================================
    internal static class NoteColorHelper
    {
        // Get a property or field value from any object
        internal static object GetProp(object obj, string name)
        {
            if (obj == null) return null;
            Type t = obj.GetType();
            PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null) return p.GetValue(obj);
            FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic);
            if (f != null) return f.GetValue(obj);
            return null;
        }

        // Set a property or field value on any object
        internal static void SetProp(object obj, string name, object value)
        {
            if (obj == null) return;
            Type t = obj.GetType();
            PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.CanWrite) { p.SetValue(obj, value); return; }
            FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic);
            if (f != null) { f.SetValue(obj, value); return; }
        }

        // Get a field value from a controller-like object
        internal static object GetFieldVal(object ctrl, string name)
        {
            if (ctrl == null) return null;
            FieldInfo f = ctrl.GetType().GetField(name,
                BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
            if (f == null)
            {
                //Debug.LogError("[GPS-MAP-NOTE] field '" + name + "' not found on " + ctrl.GetType().FullName);
                return null;
            }
            return f.GetValue(ctrl);
        }

        /// <summary>
        /// Attach the cycler + EventTrigger to the note's GameObject.
        /// </summary>
        internal static void Attach(object ctrl, object note)
        {
            if (note == null) return;

            // Get note.image (Image component)
            object imageObj = GetProp(note, "image");
            if (imageObj == null) return;
            Image img = imageObj as Image;
            if (img == null) return;
            GameObject go = img.gameObject;

            // Add cycler
            NoteColorCycler cycler = go.GetComponent<NoteColorCycler>();
            if (cycler == null)
                cycler = go.AddComponent<NoteColorCycler>();

            // Build stable key from note.map, note.position
            string mapName = GetProp(note, "map") as string ?? "";
            object pos = GetProp(note, "position");
            if (pos is Vector2 v2)
            {
                cycler.savedKey = string.Format("{0}|{1},{2}", mapName, v2.x, v2.y);
            }
            else if (pos is Vector3 v3)
            {
                cycler.savedKey = string.Format("{0}|{1},{2}", mapName, v3.x, v3.z);
            }
            else
            {
                cycler.savedKey = string.Format("{0}|{1}", mapName, pos != null ? pos.ToString() : "?");
            }

            cycler.ApplySaved();
            cycler.ctrl = ctrl;

            // Get noteForm (private field on Controller)
            GameObject noteForm = GetFieldVal(ctrl, "noteForm") as GameObject;

            // Replace the EventTrigger callback
            EventTrigger et = go.GetComponent<EventTrigger>();
            if (et == null)
                et = go.AddComponent<EventTrigger>();
            et.triggers.Clear();

            EventTrigger.Entry entry = new EventTrigger.Entry();
            entry.eventID = EventTriggerType.PointerClick;
            entry.callback.AddListener(delegate (BaseEventData eventData)
            {
                PointerEventData ped = eventData as PointerEventData;
                if (ped == null) return;

                if (ped.button == PointerEventData.InputButton.Left)
                {
                    ToggleNoteForm(ctrl, note, noteForm);
                }
                else if (ped.button == PointerEventData.InputButton.Right)
                {
                    if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
                    {
                        // Ctrl+Right → cycle color (no form)
                        cycler.ToggleColor();
                    }
                    else
                    {
                        // Plain Right → open form (like original)
                        ToggleNoteForm(ctrl, note, noteForm);
                    }
                }
            });
            et.triggers.Add(entry);
        }

        // ==============================================================
        //  Note form toggle (all via reflection)
        // ==============================================================

        private static void ToggleNoteForm(object ctrl, object note, GameObject noteForm)
        {
            if (noteForm == null) return;
            try
            {
                string curText = GetInputText(noteForm);
                string noteText = GetProp(note, "text") as string ?? "";
                DoToggleForm(ctrl, note, noteForm, curText, noteText);
            }
            catch (Exception ex)
            {
                Debug.LogError("[GPS-MAP-NOTE] ToggleNoteForm: " + ex.Message);
            }
        }

        private static string GetInputText(GameObject noteForm)
        {
            Transform body = noteForm.transform.Find("Body");
            if (body == null) return "";
            // SM_InputField extends InputField, so GetComponent<InputField>() works
            InputField field = body.GetComponent<InputField>();
            return field != null ? field.text : "";
        }

        private static void DoToggleForm(object ctrl, object note, GameObject noteForm, string curText, string noteText)
        {
            if (noteForm.activeSelf && curText == noteText)
            {
                noteForm.SetActive(false);
                return;
            }

            // Set current text in the input field
            Transform body = noteForm.transform.Find("Body");
            if (body != null)
            {
                InputField field = body.GetComponent<InputField>();
                if (field != null) field.text = noteText;
            }

            // Save button
            Transform saveT = noteForm.transform.Find("Buttons/Save");
            if (saveT != null)
            {
                Button saveBtn = saveT.GetComponent<Button>();
                if (saveBtn != null)
                {
                    saveBtn.onClick.RemoveAllListeners();
                    saveBtn.onClick.AddListener(delegate ()
                    {
                        Transform bt = noteForm.transform.Find("Body");
                        if (bt != null)
                        {
                            InputField field = bt.GetComponent<InputField>();
                            if (field != null)
                            {
                                // Set note.text via reflection
                                SetProp(note, "text", field.text);

                                // Update SimpleTooltip (by component name)
                                object imageObj = GetProp(note, "image");
                                if (imageObj is Image i)
                                {
                                    Component tt = i.gameObject.GetComponent("SimpleTooltip");
                                    if (tt != null)
                                    {
                                        PropertyInfo textProp = tt.GetType().GetProperty("text",
                                            BindingFlags.Public | BindingFlags.Instance);
                                        if (textProp != null && textProp.CanWrite)
                                            textProp.SetValue(tt, field.text);
                                    }
                                }
                            }
                        }
                        noteForm.SetActive(false);
                    });
                }
            }

            // Remove button
            Transform removeT = noteForm.transform.Find("Buttons/Remove");
            if (removeT != null)
            {
                Button removeBtn = removeT.GetComponent<Button>();
                if (removeBtn != null)
                {
                    removeBtn.onClick.RemoveAllListeners();
                    removeBtn.onClick.AddListener(delegate ()
                    {
                        // Remove from notesList
                        object listObj = GetFieldVal(ctrl, "notesList");
                        if (listObj is IList list)
                        {
                            list.Remove(note);
                        }
                        noteForm.SetActive(false);
                        // Destroy the note GameObject
                        object imageObj = GetProp(note, "image");
                        if (imageObj is Image i)
                        {
                            UnityEngine.Object.Destroy(i.gameObject);
                        }
                    });
                }
            }

            noteForm.SetActive(true);
        }
    }

    // =================================================================
    //  PATCH: Postfix Controller.CreateNote(Note note = null)
    //
    //  The original method has a single signature:
    //      public void CreateNote(Note note = null)
    //
    //  * When called from LoadNotes()  → note != null (the loaded Note)
    //  * When called from CreateNoteEvent (user Ctrl+LeftClick on map) → note == null
    //      and a brand-new Note is added to notesList
    //
    //  So we handle both cases in one Postfix:
    //    - note != null → attach to that note
    //    - note == null → take the LAST element of notesList (the new one)
    // =================================================================
    public static class NoteColorCycleCreatePatch
    {
        public static MethodBase GetTargetMethod()
        {
            Type t = AccessTools.TypeByName("SubnauticaMap.Controller");
            if (t == null) return null;
            Type noteType = AccessTools.TypeByName("SubnauticaMap.Note");
            if (noteType == null) return null;
            return AccessTools.Method(t, "CreateNote", new Type[] { noteType });
        }

        [HarmonyPostfix]
        public static void Postfix(object __instance, object note)
        {
            try
            {
                if (note == null)
                {
                    // New note (user just created it) — take the last from notesList
                    object listObj = NoteColorHelper.GetFieldVal(__instance, "notesList");
                    if (!(listObj is IList list)) return;
                    if (list.Count == 0) return;
                    note = list[list.Count - 1];
                    if (note == null) return;
                }

                NoteColorHelper.Attach(__instance, note);
            }
            catch (Exception ex)
            {
                Debug.LogError("[GPS-MAP-NOTE] CreatePatch: " + ex);
            }
        }
    }
}