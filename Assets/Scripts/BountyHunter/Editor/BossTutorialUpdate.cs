using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BountyHunter.Thieves.EditorTools
{
    // Once per machine, when the editor loads: the open scene's rest cards for the boss (WallTutorial)
    // take Balance Note v4's lines from TutorialPage.Defaults. The vault's card gains its blackout line
    // (with the light switch's picture); the chase's card loses the split boss for the rope ladder and
    // the handcuffs, keeping its water line. Later the ladder became the helicopter's shadow: a card
    // still on the ladder's line takes the shadow's (with the shadow's picture). A card already changed
    // by hand is left alone. Save the scene afterwards.
    [InitializeOnLoad]
    public static class BossTutorialUpdate
    {
        private const string Key = "BountyHunter.Tutorial.BossV4";
        private const string ShadowKey = "BountyHunter.Tutorial.HelicopterShadow";
        private const string ShadowPicture = "Assets/ART/BG/MapBoss/P2/HelicopterShadow.png";
        private const string OldLadderLine = "Keep the boss off the helicopter's rope ladder";
        private const string LightSwitch = "Assets/ART/Vault/LightSwitch.png";
        private const string OldVaultLine = "Keep the boss off the diamond";
        private const string OldChaseLine = "The boss splits up: touch the real one, 3 times";

        static BossTutorialUpdate()
        {
            EditorApplication.delayCall += UpdateOnce;
        }

        private static void UpdateOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(Key, false) && EditorPrefs.GetBool(ShadowKey, false)) return;

            var tutorial = Object.FindFirstObjectByType<WallTutorial>(FindObjectsInactive.Include);
            if (tutorial == null) return;

            bool firstPass = !EditorPrefs.GetBool(Key, false);
            EditorPrefs.SetBool(Key, true);
            // The shadow's line waits for its picture, so the card gets both at once.
            var shadowPicture = AssetDatabase.LoadAssetAtPath<Sprite>(ShadowPicture);
            bool shadowPass = !EditorPrefs.GetBool(ShadowKey, false) && shadowPicture != null;
            if (shadowPass) EditorPrefs.SetBool(ShadowKey, true);
            var fields = new SerializedObject(tutorial);
            SerializedProperty pages = fields.FindProperty("pages");
            if (pages == null) return;

            bool changed = false;
            for (int i = 0; i < pages.arraySize; i++)
            {
                SerializedProperty page = pages.GetArrayElementAtIndex(i);
                var part = (TutorialPart)page.FindPropertyRelative("part").intValue;
                SerializedProperty lines = page.FindPropertyRelative("lines");
                if (firstPass && part == TutorialPart.BossVault) changed |= AddBlackoutLine(lines);
                if (firstPass && part == TutorialPart.BossChase) changed |= UseEscapeLines(lines);
                if (shadowPass && part == TutorialPart.BossChase) changed |= UseShadowLine(lines, shadowPicture);
            }

            if (!changed) return;

            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(tutorial.gameObject.scene);
            Debug.Log("[BossTutorialUpdate] The boss rest cards have Balance v4's lines (blackout, helicopter shadow, handcuffs); save the scene to keep them.", tutorial);
        }

        // The vault's one old line, then the blackout's.
        private static bool AddBlackoutLine(SerializedProperty lines)
        {
            if (lines.arraySize != 1 || English(lines, 0) != OldVaultLine) return false;

            TutorialLine blackout = DefaultLines(TutorialPart.BossVault)[1];
            lines.arraySize = 2;
            Write(lines.GetArrayElementAtIndex(1), blackout, AssetDatabase.LoadAssetAtPath<Sprite>(LightSwitch));
            return true;
        }

        // Touch and cuff (the boss's picture stays), the ladder (no picture yet), the water (as it was).
        private static bool UseEscapeLines(SerializedProperty lines)
        {
            if (lines.arraySize != 3 || English(lines, 0) != OldChaseLine) return false;

            TutorialLine[] escape = DefaultLines(TutorialPart.BossChase);
            SerializedProperty first = lines.GetArrayElementAtIndex(0);
            Write(first, escape[0], first.FindPropertyRelative("icon").objectReferenceValue);
            Write(lines.GetArrayElementAtIndex(1), escape[1], null);
            SerializedProperty water = lines.GetArrayElementAtIndex(2);
            Write(water, escape[2], water.FindPropertyRelative("icon").objectReferenceValue);
            return true;
        }

        // The ladder's line (or the shadow's, still without a picture) becomes the shadow's, with its picture.
        private static bool UseShadowLine(SerializedProperty lines, Sprite picture)
        {
            TutorialLine shadow = DefaultLines(TutorialPart.BossChase)[1];
            for (int i = 0; i < lines.arraySize; i++)
            {
                string english = English(lines, i);
                if (english != OldLadderLine && english != shadow.English) continue;

                Write(lines.GetArrayElementAtIndex(i), shadow, picture);
                return true;
            }

            return false;
        }

        private static string English(SerializedProperty lines, int index)
        {
            return lines.GetArrayElementAtIndex(index).FindPropertyRelative("english").stringValue;
        }

        private static void Write(SerializedProperty line, TutorialLine words, Object icon)
        {
            line.FindPropertyRelative("thai").stringValue = words.Thai;
            line.FindPropertyRelative("english").stringValue = words.English;
            line.FindPropertyRelative("icon").objectReferenceValue = icon;
        }

        private static TutorialLine[] DefaultLines(TutorialPart part)
        {
            foreach (TutorialPage page in TutorialPage.Defaults())
            {
                if (page.Part == part) return page.Lines;
            }

            return new TutorialLine[0];
        }
    }
}
