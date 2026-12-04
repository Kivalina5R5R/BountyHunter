using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BountyHunter.Thieves.EditorTools
{
    // Once per machine, when the editor loads: the open scene's play times move to the ones asked for
    // after playtesting.
    // The security camera mini game lasts 40 seconds without its fades: 3 s of opening words, a clip
    // of 7 hops (about 8.4 s), 18 s to pick a bin, the reveal and cheer, and 4 s of closing words.
    // Only a value still at an old number changes; one set by hand stays. Save the scene afterwards.
    [InitializeOnLoad]
    public static class PlayTimeUpdate
    {
        private const string CctvKey = "BountyHunter.PlayTimes.Cctv40.v2";
        private const string BalanceV4Key = "BountyHunter.Balance.v4";
        private const string ShadowSizeKey = "BountyHunter.HelicopterShadow.Size.v2";


        static PlayTimeUpdate()
        {
            EditorApplication.delayCall += UpdateOnce;
        }

        private static void UpdateOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            var cctv = Object.FindFirstObjectByType<CctvPuzzle>(FindObjectsInactive.Include);
            if (cctv != null && !EditorPrefs.GetBool(CctvKey, false))
            {
                // 38 and 10 were the first numbers, 60 and 40 a try in between.
                if (Move(cctv, ("totalSeconds", new[] { 38f, 60f }, 40f), ("answerSeconds", new[] { 10f, 40f }, 18f), ("hops", new[] { 5f }, 7f)))
                {
                    EditorSceneManager.MarkSceneDirty(cctv.gameObject.scene);
                    Debug.Log("[PlayTimeUpdate] Mini game 2 lasts 40 s (7 hops, 18 s to pick a bin); save the scene to keep it.");
                }

                EditorPrefs.SetBool(CctvKey, true);
            }

            if (!EditorPrefs.GetBool(BalanceV4Key, false))
            {
                MoveToBalanceV4();
                EditorPrefs.SetBool(BalanceV4Key, true);
            }

            var chase = Object.FindFirstObjectByType<BossChase>(FindObjectsInactive.Include);
            if (chase != null && !EditorPrefs.GetBool(ShadowSizeKey, false))
            {
                // The helicopter's shadow came at 2.2, 2.4 and 3.4 m across; playtesting wanted it bigger still.
                if (Move(chase, ("shadowWidth", new[] { 2.2f, 2.4f, 3.4f }, 6.8f)))
                {
                    EditorSceneManager.MarkSceneDirty(chase.gameObject.scene);
                    Debug.Log("[PlayTimeUpdate] The helicopter's shadow is 6.8 m across; save the scene to keep it.");
                }

                EditorPrefs.SetBool(ShadowSizeKey, true);
            }

        }

        // Balance Note v4: stages of 90 s, at least two thieves with more for quick catches (up to six
        // on a full floor, so six posters), and posters and thieves replaced sooner.
        private static void MoveToBalanceV4()
        {
            bool changed = false;
            Object scene = null;
            var timer = Object.FindFirstObjectByType<StageTimer>(FindObjectsInactive.Include);
            if (timer != null && MoveEach(timer, "secondsPerStage", 120f, 90f))
            {
                changed = true;
                scene = timer;
            }

            var rounds = Object.FindFirstObjectByType<BountyRounds>(FindObjectsInactive.Include);
            if (rounds != null && Move(rounds, ("fewestThieves", new[] { 1f }, 2f), ("mostThieves", new[] { 5f }, 6f),
                    ("newPosterDelay", new[] { 1.5f }, 0.5f), ("newThiefWithin", new[] { 3f }, 1.5f)))
            {
                changed = true;
                scene = rounds;
            }

            var board = Object.FindFirstObjectByType<WantedBoard>(FindObjectsInactive.Include);
            if (board != null && Move(board, ("mostShown", new[] { 5f }, 6f)))
            {
                changed = true;
                scene = board;
            }

            if (!changed) return;

            EditorSceneManager.MarkSceneDirty(((Component)scene).gameObject.scene);
            Debug.Log("[PlayTimeUpdate] Balance v4: stages of 90 s, 2 to 6 thieves; save the scene to keep it.");
        }

        // Every entry of a list of numbers still at was becomes now; true when any did.
        private static bool MoveEach(Object target, string field, float was, float now)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty list = serialized.FindProperty(field);
            if (list == null || !list.isArray) return false;

            bool changed = false;
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(i);
                if (!Mathf.Approximately(entry.floatValue, was)) continue;

                entry.floatValue = now;
                changed = true;
            }

            if (changed) serialized.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        // Sets each field to its new value if it still has one of its old ones (whole numbers too).
        private static bool Move(Object target, params (string Field, float[] Was, float Now)[] fields)
        {
            var serialized = new SerializedObject(target);
            bool changed = false;
            foreach ((string field, float[] was, float now) in fields)
            {
                SerializedProperty property = serialized.FindProperty(field);
                if (property == null) continue;

                bool whole = property.propertyType == SerializedPropertyType.Integer;
                float value = whole ? property.intValue : property.floatValue;
                if (!System.Array.Exists(was, old => Mathf.Approximately(old, value))) continue;

                if (whole) property.intValue = Mathf.RoundToInt(now);
                else property.floatValue = now;
                changed = true;
            }

            if (changed) serialized.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }
    }
}
