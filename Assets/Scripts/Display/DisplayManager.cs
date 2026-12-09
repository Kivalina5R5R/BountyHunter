using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Fortal.Displays
{
    // Routes the installation outputs: the LED floor and the wall. In the Editor, and in a build with
    // no startup monitor, Display 1 (the main window) is the floor and Display 2 the wall. In a build
    // with a 1920x1080 startup monitor that is the Windows main display, the main window goes there
    // instead: it is the window that flashes white while the game loads, so the flash lands on that
    // screen, which then stays black under the admin menu, and the floor and the wall open as their
    // own outputs. The touch kiosk is retired: its camera and canvases stay wired for their settings
    // but are switched off and never drawn, and no window opens on its monitor.
    [DefaultExecutionOrder(-200)]
    public sealed class DisplayManager : MonoBehaviour
    {
        [Header("Retired - Kiosk (kept for its settings, never shown)")]
        [SerializeField] private Camera kioskCamera;
        [SerializeField] private Canvas[] kioskCanvases;
        [SerializeField] private Vector2Int kioskDisplayResolution = new Vector2Int(1080, 1920);
        [SerializeField] private string kioskMonitorName = "";

        [Header("Display 2 - Wall")]
        [SerializeField] private Camera sideCamera;
        [SerializeField] private Canvas[] sideCanvases;

        [Header("Display 1 - LED Floor (main window)")]
        [SerializeField] private Camera floorCamera;
        [SerializeField] private Canvas[] floorCanvases;

        [Header("Options")]
        // Activates the wall output on startup.
        [SerializeField] private bool activateSecondDisplayOnAwake = true;
        [SerializeField] private bool applyPaperArenaResolutionsInStandalone = true;
        // In a build, move the main window to the floor monitor and send the wall to the monitor
        // whose shape matches its resolution.
        [SerializeField] private bool placeOutputsOnMatchingMonitors = true;
        // Optional part of the floor monitor name as printed in Player.log. Leave empty to pick the
        // monitor whose shape matches floorDisplayResolution.
        [SerializeField] private string floorMonitorName = "";
        [SerializeField] private Vector2Int sideDisplayResolution = new Vector2Int(8192, 2160);
        [SerializeField] private Vector2Int floorDisplayResolution = new Vector2Int(2944, 1408);
        [SerializeField, Min(30)] private int refreshRate = 60;
        [SerializeField] private Color sideDisplayBackground = new Color(0.025f, 0.035f, 0.055f, 1f);

        [Header("Startup Monitor (white flash + admin menu)")]
        // The monitor that takes the main window (and its white loading flash) in a build. Matched by
        // shape; with no such monitor connected, the floor stays the main window as before.
        [SerializeField] private bool useStartupMonitor = true;
        [SerializeField] private Vector2Int startupDisplayResolution = new Vector2Int(1920, 1080);
        [SerializeField] private Color startupDisplayBackground = Color.black;

        public Vector2Int SideDisplayResolution => sideDisplayResolution;
        public Vector2Int FloorDisplayResolution => floorDisplayResolution;

        private int floorOutputWidth;
        private int floorOutputHeight;
        private int wallDisplayIndex = DisplayOutput.WallDisplayIndex;
        private int floorDisplayIndex = DisplayOutput.FloorDisplayIndex;
        // Clears the startup screen to its background; nothing in the scene is drawn there.
        private Camera startupCamera;
        // Where the admin menu draws: Display 3 in the Editor, the startup monitor (the main window) in a
        // build that has one, and otherwise a display that is never opened, so it stays hidden.
        private int adminDisplayIndex = DisplayOutput.RetiredKioskDisplayIndex;

        // A monitor counts as the startup monitor only this close to its aspect ratio.
        private const float StartupAspectTolerance = 0.05f;

        public int AdminDisplayIndex => adminDisplayIndex;

        private void Awake()
        {
            RetireKiosk();
            ConfigureOutputs();
            // The Editor previews the startup screen and its admin menu on Display 3.
            if (Application.isEditor) CreateStartupCamera(DisplayOutput.RetiredKioskDisplayIndex);

            if (placeOutputsOnMatchingMonitors && !Application.isEditor)
            {
                StartCoroutine(PlaceOutputsOnMatchingMonitors());
                return;
            }

            ApplyFloorResolution();

            if (activateSecondDisplayOnAwake)
            {
                ActivateDisplays();
            }
        }

        // The kiosk's camera and canvases stay in the scene with their settings but draw nothing.
        private void RetireKiosk()
        {
            if (kioskCamera != null) kioskCamera.enabled = false;
            if (kioskCanvases == null) return;

            foreach (Canvas canvas in kioskCanvases)
            {
                if (canvas != null) canvas.enabled = false;
            }
        }

        private IEnumerator PlaceOutputsOnMatchingMonitors()
        {
            // The window is not ready to move during the first Awake.
            yield return null;

            var layout = new List<DisplayInfo>();
            Screen.GetDisplayLayout(layout);
            for (int i = 0; i < layout.Count; i++)
            {
                Debug.Log($"[DisplayManager] Monitor {i}: \"{layout[i].name}\" {layout[i].width}x{layout[i].height}, " +
                    $"workArea={layout[i].workArea}", this);
            }

            // Unity numbers its displays once, when the game opens: display 0 is the monitor it opened on,
            // and moving the main window later does not renumber them. So the startup screen can only be
            // the monitor the game opened on (the Windows main display), and that monitor is never the
            // floor, even when the floor monitor has the same shape.
            int openedOn = FindMonitor(layout, Screen.mainWindowDisplayInfo);
            int startupMonitor = useStartupMonitor && openedOn >= 0 && IsStartupShaped(layout[openedOn]) ? openedOn : -1;
            int floorMonitor = FindFloorMonitor(layout, startupMonitor);
            int floorOutput = floorMonitor >= 0 ? FindOutputBySize(layout[floorMonitor]) : -1;
            if (useStartupMonitor && startupMonitor < 0)
            {
                Debug.LogWarning("[DisplayManager] The game did not open on a 1920x1080 monitor, so the floor is " +
                    "the main window. Set the 1920x1080 monitor as the Windows main display to open on it.", this);
            }
            if (startupMonitor >= 0 && floorOutput < 1)
            {
                Debug.LogWarning("[DisplayManager] No other output matches the floor monitor, so the floor stays " +
                    "the main window.", this);
                startupMonitor = -1;
                floorMonitor = FindFloorMonitor(layout, -1);
            }
            bool floorIsMain = startupMonitor < 0;
            int mainMonitor = floorIsMain ? floorMonitor : startupMonitor;
            if (mainMonitor >= 0 && !layout[mainMonitor].Equals(Screen.mainWindowDisplayInfo))
            {
                DisplayInfo target = layout[mainMonitor];
                string role = floorIsMain ? "floor" : "startup";
                Debug.Log($"[DisplayManager] Moving main window to {role} monitor {mainMonitor} \"{target.name}\"", this);

                // Moving a fullscreen window is unreliable, so move it as a window and go fullscreen afterwards.
                if (Screen.fullScreenMode != FullScreenMode.Windowed)
                {
                    Screen.fullScreenMode = FullScreenMode.Windowed;
                    yield return null;
                }
                yield return Screen.MoveMainWindowTo(target, Vector2Int.zero);
                yield return null;
            }

            if (floorIsMain) ApplyFloorResolution();
            else ApplyStartupResolution();
            yield return null;
            Debug.Log($"[DisplayManager] Main window ({(floorIsMain ? "floor" : "startup")}) is on " +
                $"\"{Screen.mainWindowDisplayInfo.name}\"", this);

            FindOutputs(floorIsMain, floorOutput);
            if (!floorIsMain)
            {
                CreateStartupCamera(DisplayOutput.FloorDisplayIndex);
                adminDisplayIndex = DisplayOutput.FloorDisplayIndex;
            }
            ConfigureOutputs();

            if (activateSecondDisplayOnAwake)
            {
                ActivateDisplays();
            }

            StartCoroutine(KeepGameWindowsOnTop());
        }

        private void ApplyFloorResolution()
        {
            if (!applyPaperArenaResolutionsInStandalone || Application.isEditor) return;
            Screen.SetResolution(floorDisplayResolution.x, floorDisplayResolution.y,
                FullScreenMode.FullScreenWindow, TargetRefreshRate);
        }

        private void ApplyStartupResolution()
        {
            if (!applyPaperArenaResolutionsInStandalone || Application.isEditor) return;
            Screen.SetResolution(startupDisplayResolution.x, startupDisplayResolution.y,
                FullScreenMode.FullScreenWindow, TargetRefreshRate);
        }

        // True when the monitor is shaped like the startup resolution.
        private bool IsStartupShaped(DisplayInfo monitor)
        {
            if (startupDisplayResolution.x <= 0 || startupDisplayResolution.y <= 0) return false;
            if (monitor.width <= 0 || monitor.height <= 0) return false;
            float wanted = (float)startupDisplayResolution.x / startupDisplayResolution.y;
            return Mathf.Abs((float)monitor.width / monitor.height - wanted) <= StartupAspectTolerance;
        }

        // The layout entry for this monitor, or -1.
        private static int FindMonitor(List<DisplayInfo> layout, DisplayInfo monitor)
        {
            for (int i = 0; i < layout.Count; i++)
            {
                if (layout[i].Equals(monitor)) return i;
            }
            return -1;
        }

        // The startup screen shows only its background and the admin menu; nothing in the scene is
        // drawn there. In a build it is the main window, Unity display 0.
        private void CreateStartupCamera(int displayIndex)
        {
            if (startupCamera != null) return;
            var cameraObject = new GameObject("Startup Display Camera");
            cameraObject.transform.SetParent(transform, false);
            startupCamera = cameraObject.AddComponent<Camera>();
            startupCamera.cullingMask = 0;
            startupCamera.clearFlags = CameraClearFlags.SolidColor;
            startupCamera.backgroundColor = startupDisplayBackground;
            startupCamera.depth = -100f;
            startupCamera.targetDisplay = displayIndex;
        }

        private RefreshRate TargetRefreshRate => new RefreshRate
        {
            numerator = (uint)refreshRate,
            denominator = 1u
        };

        // New display windows appear a few frames after activation, and the launcher may still hold focus.
        private IEnumerator KeepGameWindowsOnTop()
        {
            for (int i = 0; i < 5; i++)
            {
                yield return new WaitForSecondsRealtime(1f);
                GameWindowsOnTop.Apply();
            }
        }

        // By name when floorMonitorName is set, otherwise the monitor shaped most like the floor.
        // The excluded monitor (the startup screen, or -1 for none) is never picked.
        private int FindFloorMonitor(List<DisplayInfo> layout, int excluded)
        {
            if (!string.IsNullOrWhiteSpace(floorMonitorName))
            {
                for (int i = 0; i < layout.Count; i++)
                {
                    if (i == excluded) continue;
                    if (layout[i].name != null &&
                        layout[i].name.IndexOf(floorMonitorName.Trim(), System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return i;
                    }
                }
                Debug.LogWarning($"[DisplayManager] No monitor name contains \"{floorMonitorName}\"; matching by shape", this);
            }

            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < layout.Count; i++)
            {
                if (i == excluded) continue;
                float score = MatchScore(layout[i].width, layout[i].height, floorDisplayResolution);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }
            return best;
        }

        // Display.displays[0] is the main window. When it is the floor, the wall takes the other output
        // closest to its shape, so a still-connected kiosk monitor is passed over; when it is the startup
        // monitor, the floor takes the output the same size as its monitor and the wall the closest of the rest.
        private void FindOutputs(bool floorIsMain, int floorOutput)
        {
            var displays = UnityEngine.Display.displays;
            for (int i = 0; i < displays.Length; i++)
            {
                Debug.Log($"[DisplayManager] Unity display {i}: {displays[i].systemWidth}x{displays[i].systemHeight}", this);
            }

            floorDisplayIndex = floorIsMain ? DisplayOutput.FloorDisplayIndex : floorOutput;
            wallDisplayIndex = FindOutput(sideDisplayResolution, floorDisplayIndex);
        }

        // The Unity display, other than the main window, whose monitor has exactly this monitor's size,
        // or -1 when there is none.
        private static int FindOutputBySize(DisplayInfo monitor)
        {
            var displays = UnityEngine.Display.displays;
            for (int i = 1; i < displays.Length; i++)
            {
                if (displays[i].systemWidth == monitor.width && displays[i].systemHeight == monitor.height) return i;
            }
            return -1;
        }

        // The output shaped most like resolution, skipping the main window and the one already taken.
        private static int FindOutput(Vector2Int resolution, int taken)
        {
            var displays = UnityEngine.Display.displays;
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 1; i < displays.Length; i++)
            {
                if (i == taken) continue;
                float score = MatchScore(displays[i].systemWidth, displays[i].systemHeight, resolution);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }
            return best;
        }

        // Lower is better. Aspect ratio decides the role; exact size only breaks ties.
        private static float MatchScore(int width, int height, Vector2Int resolution)
        {
            if (width <= 0 || height <= 0 || resolution.x <= 0 || resolution.y <= 0) return float.MaxValue;
            float aspectDifference = Mathf.Abs((float)width / height - (float)resolution.x / resolution.y);
            float sizeDifference = Mathf.Abs(width - resolution.x) + Mathf.Abs(height - resolution.y);
            return aspectDifference * 100000f + sizeDifference;
        }

        // Resolution changes complete after the current frame. Fit again when the floor output changes.
        private void LateUpdate()
        {
            if (Application.isEditor || !applyPaperArenaResolutionsInStandalone || floorCamera == null) return;
            if (floorDisplayIndex >= UnityEngine.Display.displays.Length) return;
            UnityEngine.Display floor = UnityEngine.Display.displays[floorDisplayIndex];
            int width = floor.renderingWidth;
            int height = floor.renderingHeight;
            if (width <= 0 || height <= 0 || floorDisplayResolution.x <= 0 || floorDisplayResolution.y <= 0) return;
            if (width == floorOutputWidth && height == floorOutputHeight) return;
            floorOutputWidth = width;
            floorOutputHeight = height;

            float referenceAspect = (float)floorDisplayResolution.x / floorDisplayResolution.y;
            float outputAspect = (float)width / height;
            Rect viewport = new Rect(0f, 0f, 1f, 1f);
            if (outputAspect > referenceAspect)
            {
                viewport.width = referenceAspect / outputAspect;
                viewport.x = (1f - viewport.width) * 0.5f;
            }
            else
            {
                viewport.height = outputAspect / referenceAspect;
                viewport.y = (1f - viewport.height) * 0.5f;
            }
            floorCamera.rect = viewport;
            floorCamera.aspect = referenceAspect;
            Debug.Log($"[DisplayManager] Floor requested={floorDisplayResolution.x}x{floorDisplayResolution.y}, " +
                $"rendering={width}x{height}, monitor={floor.systemWidth}x{floor.systemHeight}, " +
                $"display={floorDisplayIndex}, displays={UnityEngine.Display.displays.Length}, viewport={viewport}", this);
        }

        [ContextMenu("Configure Camera And Canvas Outputs")]
        public void ConfigureOutputs()
        {
            // A build may move the floor and the wall to whichever Unity displays match their monitors.
            if (floorCamera != null)
            {
                floorCamera.targetDisplay = floorDisplayIndex;
            }

            if (sideCamera != null)
            {
                sideCamera.targetDisplay = WallIndex;
                sideCamera.clearFlags = CameraClearFlags.SolidColor;
                sideCamera.backgroundColor = sideDisplayBackground;
            }

            // The retired kiosk is pointed at a display that is never activated, in case it is ever
            // switched back on by hand.
            if (kioskCamera != null)
            {
                kioskCamera.targetDisplay = DisplayOutput.RetiredKioskDisplayIndex;
            }

            SetCanvasDisplay(kioskCanvases, DisplayOutput.RetiredKioskDisplayIndex);
            // The kiosk's screen (its rain, its drops) never shows past the edge of the wall or the floor.
            HideFrom(sideCamera, kioskCanvases, sideCanvases);
            HideFrom(floorCamera, kioskCanvases, floorCanvases);
            SetCanvasDisplay(floorCanvases, floorDisplayIndex);
            SetCanvasDisplay(sideCanvases, WallIndex);
        }

        private int WallIndex => wallDisplayIndex >= 1 ? wallDisplayIndex : DisplayOutput.WallDisplayIndex;

        [ContextMenu("Activate Displays")]
        public void ActivateDisplays()
        {
            if (UnityEngine.Display.displays.Length < 2)
            {
                Debug.LogWarning("[DisplayManager] ระบบปฏิบัติการรายงานจอเพียง 1 จอ", this);
                return;
            }

            if (floorDisplayIndex != DisplayOutput.FloorDisplayIndex)
            {
                ActivateOutput(floorDisplayIndex, floorDisplayResolution, "Floor");
            }
            ActivateOutput(wallDisplayIndex, sideDisplayResolution, "Wall");
        }

        private void ActivateOutput(int displayIndex, Vector2Int resolution, string role)
        {
            var displays = UnityEngine.Display.displays;
            if (displayIndex < 1 || displayIndex >= displays.Length)
            {
                Debug.LogWarning($"[DisplayManager] {role} output has no monitor (displays={displays.Length})", this);
                return;
            }

            if (applyPaperArenaResolutionsInStandalone && !Application.isEditor)
            {
                displays[displayIndex].Activate(resolution.x, resolution.y, TargetRefreshRate);
            }
            else
            {
                displays[displayIndex].Activate();
            }
            Debug.Log($"[DisplayManager] {role} output on Unity display {displayIndex} " +
                $"({displays[displayIndex].systemWidth}x{displays[displayIndex].systemHeight})", this);
        }

        // Takes the layers of hidden off what camera sees, keeping any layer one of its own canvases is on.
        private static void HideFrom(Camera camera, Canvas[] hidden, Canvas[] own)
        {
            if (camera == null || hidden == null)
            {
                return;
            }

            int keep = 0;
            if (own != null)
            {
                foreach (Canvas canvas in own)
                {
                    if (canvas != null) keep |= 1 << canvas.gameObject.layer;
                }
            }

            foreach (Canvas canvas in hidden)
            {
                if (canvas == null) continue;
                int layer = 1 << canvas.gameObject.layer;
                if ((keep & layer) == 0) camera.cullingMask &= ~layer;
            }
        }

        private static void SetCanvasDisplay(Canvas[] canvases, int displayIndex)
        {
            if (canvases == null)
            {
                return;
            }

            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null)
                {
                    canvases[i].targetDisplay = displayIndex;
                }
            }
        }
    }
}
