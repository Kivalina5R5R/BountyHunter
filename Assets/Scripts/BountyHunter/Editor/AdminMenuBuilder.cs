using Fortal.Displays;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace BountyHunter.Thieves.EditorTools
{
    // Builds the admin menu panel into the open scene once, as ordinary authored UI, so its look can be
    // edited in the scene afterwards. Running it again with a menu already there only selects it.
    public static class AdminMenuBuilder
    {
        private const string FontPath = "Assets/Front/BebasNeue-Regular SDF.asset";
        private static readonly Color PanelColor = new Color(0.07f, 0.08f, 0.12f, 1f);
        private static readonly Color ButtonColor = new Color(0.18f, 0.22f, 0.32f, 1f);
        private static readonly Color StartColor = new Color(0.16f, 0.45f, 0.3f, 1f);
        private static readonly Color DangerColor = new Color(0.62f, 0.2f, 0.2f, 1f);
        private static readonly Color TextColor = new Color(0.94f, 0.95f, 0.98f, 1f);

        [MenuItem("Bounty Hunter/Create Admin Menu")]
        public static void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[AdminMenu] Leave Play Mode before building the admin menu.");
                return;
            }

            AdminMenu existing = Object.FindFirstObjectByType<AdminMenu>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                Debug.Log("[AdminMenu] The scene already has an admin menu; it was selected.");
                return;
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);

            var root = new GameObject("AdminMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(AdminMenu));
            Undo.RegisterCreatedObjectUndo(root, "Create Admin Menu");
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.targetDisplay = DisplayOutput.RetiredKioskDisplayIndex;
            canvas.sortingOrder = 100;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform panel = CreateBox("Panel", root.transform, PanelColor);
            Stretch(panel, new Vector2(80f, 80f), new Vector2(-80f, -80f));

            TMP_Text title = CreateText("Title", panel, font, "BOUNTY HUNTER  ·  ADMIN", 72f);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -130f), new Vector2(0f, -30f));

            TMP_Text status = CreateText("Status", panel, font, "Status", 44f);
            Place(status.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(40f, -340f), new Vector2(-40f, -150f));

            RectTransform grid = new GameObject("Buttons", typeof(RectTransform), typeof(GridLayoutGroup)).GetComponent<RectTransform>();
            grid.SetParent(panel, false);
            Place(grid, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(60f, 50f), new Vector2(-60f, 560f));
            var layout = grid.GetComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(540f, 140f);
            layout.spacing = new Vector2(40f, 30f);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 3;

            Button start = CreateButton("StartButton", grid, font, "START", StartColor);
            Button startNow = CreateButton("StartNowButton", grid, font, "START NOW (SKIP PICK)", ButtonColor);
            Button tutorial = CreateButton("TutorialButton", grid, font, "HOW TO PLAY", ButtonColor);
            Button next = CreateButton("NextButton", grid, font, "NEXT", ButtonColor);
            Button miniGame = CreateButton("MiniGameButton", grid, font, "MINI GAME NOW", ButtonColor);
            Button endGame = CreateButton("EndGameButton", grid, font, "END GAME  ·  RESULTS", DangerColor);
            Button language = CreateButton("LanguageButton", grid, font, "SWITCH LANGUAGE", ButtonColor);
            Button quit = CreateButton("QuitButton", grid, font, "QUIT GAME", DangerColor);

            var menuData = new SerializedObject(root.GetComponent<AdminMenu>());
            SetReference(menuData, "displayManager", Object.FindFirstObjectByType<DisplayManager>(FindObjectsInactive.Include));
            SetReference(menuData, "intro", Object.FindFirstObjectByType<IntroSequence>(FindObjectsInactive.Include));
            SetReference(menuData, "maps", Object.FindFirstObjectByType<MapSwitcher>(FindObjectsInactive.Include));
            SetReference(menuData, "result", Object.FindFirstObjectByType<ResultSequence>(FindObjectsInactive.Include));
            SetReference(menuData, "timer", Object.FindFirstObjectByType<StageTimer>(FindObjectsInactive.Include));
            SetReference(menuData, "canvas", canvas);
            SetReference(menuData, "statusText", status);
            SetReference(menuData, "startButton", start);
            SetReference(menuData, "startNowButton", startNow);
            SetReference(menuData, "tutorialButton", tutorial);
            SetReference(menuData, "nextButton", next);
            SetReference(menuData, "miniGameButton", miniGame);
            SetReference(menuData, "endGameButton", endGame);
            SetReference(menuData, "languageButton", language);
            SetReference(menuData, "quitButton", quit);
            menuData.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            Debug.Log("[AdminMenu] Admin menu created on Display 3. Save the scene to keep it.");
        }

        // Warns about a scene piece the menu could not find, so it can be assigned by hand.
        private static void SetReference(SerializedObject menuData, string field, Object value)
        {
            menuData.FindProperty(field).objectReferenceValue = value;
            if (value == null) Debug.LogWarning($"[AdminMenu] Nothing found for \"{field}\"; assign it on AdminMenu.");
        }

        private static RectTransform CreateBox(string name, Transform parent, Color color)
        {
            var box = new GameObject(name, typeof(RectTransform), typeof(Image));
            box.transform.SetParent(parent, false);
            box.GetComponent<Image>().color = color;
            return box.GetComponent<RectTransform>();
        }

        private static TMP_Text CreateText(string name, Transform parent, TMP_FontAsset font, string words, float size)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            var text = textObject.GetComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.text = words;
            text.fontSize = size;
            text.color = TextColor;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }

        private static Button CreateButton(string name, Transform parent, TMP_FontAsset font, string words, Color color)
        {
            RectTransform box = CreateBox(name, parent, color);
            var button = box.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            button.colors = colors;
            TMP_Text label = CreateText("Label", box, font, words, 48f);
            Stretch(label.rectTransform, Vector2.zero, Vector2.zero);
            return button;
        }

        private static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax) =>
            Place(rect, Vector2.zero, Vector2.one, offsetMin, offsetMax);

        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }
    }
}
