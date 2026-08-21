using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================
//  ExtendSubnauticaMapBoundsPatch
//
//  Extends the scrollable bounds of the SubnauticaMap world WITHOUT
//  changing worldSize and WITHOUT changing the map texture scale.
//
//  How it works:
//    * scrollView.content (the object holding the RawImage map +
//      Icons/Notes/Background) is kept as the TEXTURE and still covers
//      exactly worldSize units (map scale unchanged).
//    * A new "ExtendCanvas" object is inserted above it and becomes the
//      scrollView.content -> the ScrollRect can now scroll into the
//      "empty" area around the texture.
//    * Pings at distance > worldSize/2 become reachable at any zoom.
//    * Zoom is replaced by an "anchored" zoom: zooms toward the point
//      under the cursor, with no jumps.
//
//  SINGLE POINT OF CHANGE: the SmbBounds.ViewExtent constant below.
//
//  Registration (in your Main/Mod init):
//    var h = new Harmony("Simeon.PlayerGpsScanner.MainCore");
//    ManualPatch(typeof(ExtendSubnauticaMapBoundsRunPatch),    h);
//    ManualPatch(typeof(ExtendSubnauticaMapBoundsZoomPatch),   h);
//    ManualPatch(typeof(ExtendSubnauticaMapBoundsAlignPatch),  h);
//    ManualPatch(typeof(ExtendSubnauticaMapBoundsUpdatePatch), h);
// =====================================================================

namespace Locator
{
    // =================================================================
    //  SHARED CONFIG + CACHED REFERENCES
    // =================================================================
    internal static class SmbBounds
    {
        // -------------------------------------------------------------
        //  SINGLE POINT OF CHANGE.
        //
        //  Width of the visible world in world units (including margins).
        //  The map texture still covers worldSize (default 4000).
        //  Pings are reachable up to |X| <= ViewExtent/2 (12000 -> +/-6000).
        //
        //  To widen: increase the number (8000 / 12000 / 20000 / ...).
        //  To narrow: decrease it (but keep >= 2 * (max ping distance)).
        // -------------------------------------------------------------
        public const int ViewExtent = 12000;

        // Zoom 2x smoother than the original (original: 500/50).
        private const float StepMouse = 250f;
        private const float StepPad   = 25f;

        // Arrow-scroll sensitivity (fraction of the viewport width per frame).
        // 0.03 * 1050 = ~31px per frame. Lower -> slower.
        public const float ArrowStepFrac = 0.01f;

        private const string CanvasName = "ExtendCanvas";

        private static ScrollRect _sv;
        private static RectTransform _canvas;  // new scroll canvas
        private static RectTransform _texture; // original content (the map)
        private static object _ctrl;
        private static int _worldSize = 4000;
        private static int _mapSize = 2000;
        private static int _mapMax = 3000;

        private static bool _initialized;

        // Temporary arrow direction, shared by the Update patch Prefix/Postfix.
        internal static Vector2 __arrowDir = Vector2.zero;

        internal static float Factor => (float)ViewExtent / (float)_worldSize;

        internal static bool Ready() => _sv != null && _canvas != null && _texture != null;

        internal static ScrollRect SvAccessor() => _sv;

        internal static float CanvasSizeX() => _canvas != null ? _canvas.sizeDelta.x : 0f;

        internal static float ViewportW()
        {
            if (_sv != null && _sv.viewport != null)
            {
                float w = _sv.viewport.rect.width;
                if (w > 0f) return w;
            }
            //Debug.LogWarning("[GPS-MAP] ViewportW: viewport rect.width <= 0, using fallback 1050");
            return 1050f;
        }

        internal static float ViewportH()
        {
            if (_sv != null && _sv.viewport != null)
            {
                float h = _sv.viewport.rect.height;
                if (h > 0f) return h;
            }
            return 750f;
        }

        internal static float CanvasMin() => ViewportW();              // max zoom-out: canvas = full screen
        internal static float CanvasMax() => (float)_mapMax * Factor * 4f;  // max zoom-in: 4x more detail

        // --------------------------------------------------------------
        //  Init references from the Controller instance + build the canvas.
        //  Subsequent calls are a no-op.
        // --------------------------------------------------------------
        internal static void Init(object ctrl)
        {
            if (_initialized) return;
            if (ctrl == null) return;
            Type t = ctrl.GetType();

            _sv = (ScrollRect)GetValue(t, ctrl, "scrollView");
            if (_sv == null || _sv.content == null)
            {
                //Debug.LogWarning("[GPS-MAP] scrollView/content not ready, deferring init.");
                return;
            }

            _ctrl = ctrl;
            _worldSize = SafeInt(t, ctrl, "worldSize", 4000);
            _mapSize   = SafeInt(t, ctrl, "mapSize", 2000);
            _mapMax    = SafeInt(t, ctrl, "mapMaxSize", 3000);

            // IMPORTANT: capture the original texture BEFORE any changes.
            _texture = (RectTransform)_sv.content;

            BuildCanvas();
            _initialized = true;
        }

        private static void BuildCanvas()
        {
            Transform view = _texture.transform.parent;

            // 1) Create the canvas as the parent of the texture.
            GameObject canvasGO = new GameObject(CanvasName);
            canvasGO.transform.SetParent(view, false);
            canvasGO.transform.SetAsFirstSibling();
            _canvas = canvasGO.AddComponent<RectTransform>();

            Center(_canvas);

            // 2) Re-parent the texture (with its Icons/Notes/Background and
            //    RawImage) under the canvas, centered.
            _texture.SetParent(_canvas, false);
            Center(_texture);

            // 3) Sizes: texture = worldSize, canvas = worldSize * factor.
            _texture.sizeDelta = Vector2.one * _mapSize;
            _canvas.sizeDelta  = Vector2.one * (_mapSize * Factor);

            // 4) The ScrollRect now scrolls the canvas.
            _sv.content = _canvas;
            _sv.normalizedPosition = new Vector2(0.5f, 0.5f);
        }

        // =============================================================
        //  ANCHORED ZOOM (replaces the original Zoom()).
        //
        //  * C        = canvas size (the zoom accumulator).
        //  * texture  = C / factor -> map & ping scales are preserved.
        //  * mapScale = worldSize / (C / factor).
        //  * C bounds: [viewportW, mapMaxSize * factor].
        //      max zoom-out: canvas = full screen -> map = worldSize/viewExtent of screen.
        //  * Zoom "around the point under the cursor": that point stays put.
        // =============================================================
        internal static void ZoomAround(float scroll, bool controller)
        {
            if (!Ready()) return;

            float factor = Factor;
            float step = (controller ? StepPad : StepMouse) * factor;
            float sign = (scroll > 0f) ? 1f : -1f;

            float W = ViewportW();
            float C = _canvas.sizeDelta.x;
            if (C <= 0f) return;

            float Cn = Mathf.Clamp(C + sign * step, CanvasMin(), CanvasMax());
            if (Mathf.Approximately(Cn, C)) return;

            // Anchor point: under the cursor, else the center of the view.
            Vector2 screen = AnchorScreen();
            Camera cam = UiCamera();

            Vector2 L, L2;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, screen, cam, out L);
            L2 = L * (Cn / C); // after zoom (scale about center)

            // Compute the new normalizedPosition so that the point under the cursor
            // (canvas-local L before zoom, L2 after) stays under the cursor.
            //
            // Derivation (no viewport→local conversion needed):
            //   vc = pc - (n - 0.5)*(C - W)
            //   Before: M = L  - (nOld - 0.5)*(C  - W)
            //   After:  M = L2 - (nNew - 0.5)*(Cn - W)
            //   L2 = L*(Cn/C)
            //   → nNew = 0.5 + (L*(Cn-C)/C + (nOld-0.5)*(C-W)) / (Cn - W)
            Vector2 n;
            if (Cn > W)
            {
                Vector2 nOld = _sv.normalizedPosition;
                float H = ViewportH();
                float nxRaw = 0.5f + (L.x * (Cn - C) / C + (nOld.x - 0.5f) * (C - W)) / (Cn - W);
                float nyRaw = 0.5f + (L.y * (Cn - C) / C + (nOld.y - 0.5f) * (C - H)) / (Cn - H);
                n = new Vector2(Mathf.Clamp01(nxRaw), Mathf.Clamp01(nyRaw));
            }
            else
            {
                n = new Vector2(0.5f, 0.5f); // canvas <= viewport -> centered
            }

            // Apply.
            float tex = Cn / factor;
            _texture.sizeDelta = Vector2.one * tex;
            _canvas.sizeDelta  = Vector2.one * Cn;
            _sv.normalizedPosition = n;

            SetMapScale(tex);
            CallUpdateIcons();

            // ---------------------------------------------------------
            //  DETAILED DIAGNOSTIC LOGGING
            // ---------------------------------------------------------
            //Debug.Log(string.Format(
            //    "[GPS-MAP-ZOOM] scroll={0} controller={1} step={2} | C={3} -> Cn={4} | W={5} min={6} max={7} | " +
            //    "screen={8} cam={9} | L={10} L2={11} | n={12} | tex={13} mapScale={14}",
            //    scroll, controller, step, C, Cn, W, CanvasMin(), CanvasMax(),
            //    screen, cam != null ? cam.name : "null", L, L2, n, tex, _worldSize / tex));

            if (Cn <= W)
            {
                //Debug.LogWarning(string.Format(
                //    "[GPS-MAP-ZOOM] OVER-ZOOM-OUT: canvas={0} <= viewport={1}. Map ({2}px) is smaller than the viewport.",
                //    Cn, W, tex));
            }
            if (tex < 100f)
            {
                //Debug.LogError(string.Format(
                //    "[GPS-MAP-ZOOM] texture size {0}px is suspiciously small (map may be invisible).", tex));
            }
        }

        // UI camera (like the mod itself: CursorManager.lastRaycast.module.eventCamera).
        // Needed for correct ScreenPointToLocalPointInRectangle when the canvas is in
        // Screen Space - Camera mode. For Screen Space - Overlay this is null.
        private static Camera UiCamera()
        {
            try
            {
                if (CursorManager.lastRaycast.isValid && CursorManager.lastRaycast.module != null)
                    return CursorManager.lastRaycast.module.eventCamera;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GPS-MAP] CursorManager unavailable, using null camera. " + e.Message);
            }
            return null;
        }

        private static Vector2 AnchorScreen()
        {
            // If a mouse is present zoom to the cursor, else to the center of the view.
            if (Input.mousePresent)
                return Input.mousePosition;
            if (_sv != null && _sv.viewport != null)
            {
                Camera cam = UiCamera();
                Vector3 centerWorld = (_sv.viewport as RectTransform).TransformPoint(Vector3.zero);
                return RectTransformUtility.WorldToScreenPoint(cam, centerWorld);
            }
            return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }

        // Sets mapScale = worldSize / tex on the Controller (reflection).
        private static void SetMapScale(float tex)
        {
            if (_ctrl == null || tex <= 0f)
            {
                //Debug.LogError("[GPS-MAP] SetMapScale: no Controller or tex<=0");
                return;
            }
            SetValue(_ctrl.GetType(), _ctrl, "mapScale", (float)_worldSize / tex);
        }

        // Calls the public UpdateIcons() on the Controller (reflection).
        private static void CallUpdateIcons()
        {
            if (_ctrl == null)
            {
                //Debug.LogError("[GPS-MAP] CallUpdateIcons: no Controller");
                return;
            }
            MethodInfo m = _ctrl.GetType().GetMethod("UpdateIcons",
                BindingFlags.Public | BindingFlags.Instance);
            if (m == null)
            {
                //Debug.LogError("[GPS-MAP] CallUpdateIcons: UpdateIcons() not found");
                return;
            }
            m.Invoke(_ctrl, null);
        }

        private static void Center(RectTransform rt)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localPosition = Vector3.zero;
            rt.localRotation = Quaternion.identity;
        }

        private static object GetValue(Type t, object o, string name)
        {
            FieldInfo f = t.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance
                                      | BindingFlags.Public);
            if (f == null)
            {
                //Debug.LogWarning($"[GPS-MAP] field '{name}' not found on {t.FullName}.");
                return null;
            }
            return f.GetValue(o);
        }

        private static void SetValue(Type t, object o, string name, object value)
        {
            FieldInfo f = t.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance
                                      | BindingFlags.Public);
            if (f == null)
            {
                //Debug.LogError($"[GPS-MAP] SetValue: field '{name}' not found on {t.FullName}");
                return;
            }
            f.SetValue(o, value);
        }

        private static int SafeInt(Type t, object o, string name, int fallback)
        {
            object v = GetValue(t, o, name);
            if (v is int i) return i;
            //Debug.LogWarning($"[GPS-MAP] field '{name}' is not int (got {v?.GetType().Name ?? "null"}), using fallback {fallback}");
            return fallback;
        }

        // =============================================================
        //  ARROW SCROLLING (replaces the broken math in Controller.Update()).
        //  Returns the direction (y already inverted, like the original),
        //  or Vector2.zero if the arrows are not active.
        // =============================================================
        internal static Vector2 ArrowDir(object ctrl)
        {
            try
            {
                if (!Ready()) return Vector2.zero;
                if (ArrowDisabled(ctrl)) return Vector2.zero;
                if (!MapIsOpen(ctrl)) return Vector2.zero;

                bool buttonDown;
                Vector2 d = GameInput.GetUIDirection(out buttonDown);
                if (d == Vector2.zero) return Vector2.zero;
                return new Vector2(d.x, -d.y); // like the original: val4.y = -val4.y
            }
            catch (Exception e)
            {
                Debug.LogError("[GPS-MAP] ArrowDir: failed to read arrow direction: " + e.Message);
                return Vector2.zero;
            }
        }

        private static bool ArrowDisabled(object ctrl)
        {
            try
            {
                object s = GetValue(ctrl.GetType(), ctrl, "settings");
                if (s == null)
                {
                    //Debug.LogError("[GPS-MAP] ArrowDisabled: 'settings' field not found");
                    return false;
                }
                PropertyInfo p = s.GetType().GetProperty("disableArrows");
                if (p == null)
                {
                    //Debug.LogError("[GPS-MAP] ArrowDisabled: 'disableArrows' property not found");
                    return false;
                }
                return (bool)p.GetValue(s);
            }
            catch (Exception e)
            {
                Debug.LogError("[GPS-MAP] ArrowDisabled: failed reading disableArrows: " + e.Message);
                return false;
            }
        }

        private static bool MapIsOpen(object ctrl)
        {
            try
            {
                MethodInfo m = ctrl.GetType().GetMethod("MapIsOpened",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (m == null)
                {
                    //Debug.LogError("[GPS-MAP] MapIsOpen: MapIsOpened() not found on Controller");
                    return false;
                }
                return (bool)m.Invoke(ctrl, null);
            }
            catch (Exception e)
            {
                Debug.LogError("[GPS-MAP] MapIsOpen: failed calling MapIsOpened(): " + e.Message);
                return false;
            }
        }
    }

    // =================================================================
    //  PATCH 1: Controller.Run()  -> build the structure once
    // =================================================================
    public static class ExtendSubnauticaMapBoundsRunPatch
    {
        public static MethodBase GetTargetMethod()
        {
            Type t = AccessTools.TypeByName("SubnauticaMap.Controller");
            return t != null ? AccessTools.Method(t, "Run") : null;
        }

        [HarmonyPostfix]
        public static void Postfix(object __instance)
        {
            try
            {
                SmbBounds.Init(__instance);
            }
            catch (Exception ex)
            {
                Debug.LogError("[GPS-MAP-RUN] " + ex);
            }
        }
    }

    // =================================================================
    //  PATCH 2: Controller.Zoom() -> INTERCEPT and do our own anchored zoom
    //
    //  The original Zoom() is "center-based" and clamps to
    //  mapMinSize/mapMaxSize, which broke both max-zoom-out and the zoom
    //  anchor point. So here we fully skip the original (__runOriginal = false)
    //  and perform the anchored zoom ourselves.
    // =================================================================
    public static class ExtendSubnauticaMapBoundsZoomPatch
    {
        public static MethodBase GetTargetMethod()
        {
            Type t = AccessTools.TypeByName("SubnauticaMap.Controller");
            return t != null ? AccessTools.Method(t, "Zoom") : null;
        }

        [HarmonyPrefix]
        public static void Prefix(object __instance, float scroll, bool controller,
                                  ref bool __runOriginal)
        {
            try
            {
                SmbBounds.Init(__instance);
                SmbBounds.ZoomAround(scroll, controller);
                __runOriginal = false; // our zoom has already been applied
            }
            catch (Exception ex)
            {
                // If something fails, let the original run so the map
                // at least doesn't get "stuck".
                Debug.LogError("[GPS-MAP-ZOOM] " + ex);
            }
        }
    }

    // =================================================================
    //  PATCH 3: Controller.AlignToPlayer() -> normalize by ViewExtent
    //
    //  The original computes normalizedPosition from worldSize. But the
    //  scrollable area is now ViewExtent, so we center the player on that.
    // =================================================================
    public static class ExtendSubnauticaMapBoundsAlignPatch
    {
        public static MethodBase GetTargetMethod()
        {
            Type t = AccessTools.TypeByName("SubnauticaMap.Controller");
            return t != null ? AccessTools.Method(t, "AlignToPlayer") : null;
        }

        [HarmonyPostfix]
        public static void Postfix(object __instance)
        {
            try
            {
                if (!SmbBounds.Ready()) return;
                Vector3 p = Player.main.transform.position;
                float ext = SmbBounds.ViewExtent;
                // Normalize by the canvas (ViewExtent) - player centered on the world.
                float nx = (p.x + ext * 0.5f) / ext;
                float ny = (p.z + ext * 0.5f) / ext;
                ScrollRect sv = SmbBounds.SvAccessor();
                if (sv != null)
                {
                    sv.normalizedPosition = new Vector2(nx, ny);
                    //Debug.Log(string.Format("[GPS-MAP-ALIGN] player=({0},{1}) npos=({2},{3})",
                    //    p.x, p.z, nx, ny));
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[GPS-MAP-ALIGN] " + ex);
            }
        }
    }

    // =================================================================
    //  PATCH 4: Controller.Update() -> stable arrow-scroll sensitivity
    //
    //  The original arrow-scroll math breaks because content is now the big
    //  canvas: its Mathf.Lerp argument goes outside [0,1], extrapolates into
    //  negatives, and the speed becomes unpredictably large.
    //  We capture the position in Prefix (before the original's broken step)
    //  and overwrite it in Postfix with our own stable step.
    // =================================================================
    public static class ExtendSubnauticaMapBoundsUpdatePatch
    {
        public static MethodBase GetTargetMethod()
        {
            Type t = AccessTools.TypeByName("SubnauticaMap.Controller");
            return t != null ? AccessTools.Method(t, "Update") : null;
        }

        [HarmonyPrefix]
        public static void Prefix(object __instance, ref object __state)
        {
            // Remember the position BEFORE the original applies its (broken) step.
            // If the arrows are not active, set state to null.
            Vector2 dir = SmbBounds.ArrowDir(__instance);
            if (dir != Vector2.zero && SmbBounds.SvAccessor() != null)
                __state = SmbBounds.SvAccessor().normalizedPosition;
            else
                __state = null;
            SmbBounds.__arrowDir = dir;
        }

        [HarmonyPostfix]
        public static void Postfix(object __instance, object __state)
        {
            try
            {
                Vector2 dir = SmbBounds.__arrowDir;
                if (dir == Vector2.zero || __state == null) return;
                Vector2 start = (Vector2)__state;

                ScrollRect sv = SmbBounds.SvAccessor();
                if (sv == null) return;

                //Debug.Log($"[GPS-MAP-ARROW] started ...");

                // Step in normalizedPosition, computed so that the visual shift
                // is always ArrowStepFrac * viewportWidth pixels (independent of zoom).
                float C = SmbBounds.CanvasSizeX();
                float W = SmbBounds.ViewportW();
                //Debug.Log($"[GPS-MAP-ARROW] C:{C} W:{W}");
                if (C <= W) return; // canvas fits in viewport - no scroll possible
                float step = Mathf.Min(0.1f, SmbBounds.ArrowStepFrac * W / (C - W));
                //Debug.Log($"[GPS-MAP-ARROW] step:{step}");
                if (step <= 0f) return;

                // Position before the frame + our own stable step.
                // This overrides the original (broken) block's result.
                Vector2 np = start + dir * step;
                Vector2 result = new Vector2(Mathf.Clamp01(np.x), Mathf.Clamp01(np.y));
                sv.normalizedPosition = result;

                // DIAGNOSTIC LOG
                //Debug.Log(string.Format(
                //    "[GPS-MAP-ARROW] dir={0} start={1} C={2} W={3} step={4} np={5} result={6} actual={7}",
                //    dir, start, C, W, step, np, result, sv.normalizedPosition));
            }
            catch (Exception ex)
            {
                Debug.LogError("[GPS-MAP-UPDATE] " + ex);
            }
        }
    }
}