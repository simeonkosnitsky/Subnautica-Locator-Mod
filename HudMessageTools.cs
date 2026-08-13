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
                // 1. Вытаскиваем приватный статический инстанс менеджера сообщений игры
                FieldInfo mainField = AccessTools.Field(typeof(ErrorMessage), "main");
                if (mainField == null) return;

                ErrorMessage mainInstance = mainField.GetValue(null) as ErrorMessage;
                if (mainInstance == null) return; // Если мы еще в главном меню и инстанса нет — выходим

                // 2. Вытаскиваем приватный список активных сообщений на экране
                FieldInfo messagesField = AccessTools.Field(typeof(ErrorMessage), "messages");
                // Вытаскиваем приватный метод возврата текстового блока в пул, чтобы очистить память Unity
                MethodInfo releaseEntryMethod = AccessTools.Method(typeof(ErrorMessage), "ReleaseEntry", new Type[] { typeof(Text) });

                if (messagesField != null && releaseEntryMethod != null)
                {
                    // Получаем сам список (так как тип внутренней структуры _Message приватный, работаем через интерфейс IList)
                    System.Collections.IList messagesList = messagesField.GetValue(mainInstance) as System.Collections.IList;

                    if (messagesList != null && messagesList.Count > 0)
                    {
                        // Обходим список с конца в начало, чтобы безопасно удалять элементы
                        for (int i = messagesList.Count - 1; i >= 0; i--)
                        {
                            object messageObj = messagesList[i];
                            if (messageObj == null) continue;

                            // Рефлексией вытаскиваем приватное поле "entry" (компонент UnityEngine.UI.Text) из структуры _Message
                            FieldInfo entryField = messageObj.GetType().GetField("entry", BindingFlags.Public | BindingFlags.Instance);
                            Text entryText = entryField?.GetValue(messageObj) as Text;

                            if (entryText != null)
                            {
                                // Возвращаем UI-текст обратно в пул игры (это выключит его на экране и освободит RAM)
                                releaseEntryMethod.Invoke(mainInstance, new object[] { entryText });
                            }
                        }

                        // Полностью очищаем сам список
                        messagesList.Clear();

                        // Обнуляем вертикальное смещение экрана, чтобы новые крупные сообщения пошли ровно снизу вверх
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
