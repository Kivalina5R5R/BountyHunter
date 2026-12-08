using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BountyHunter.Thieves.EditorTools
{
    // Builds the admin menu into the BountyHunter scene by itself, once per Editor session, when the
    // scene is open in Edit Mode and has no menu yet. Save the scene afterwards to keep it.
    [InitializeOnLoad]
    public static class AdminMenuAutoBuild
    {
        private const string SceneName = "BountyHunter";
        private const string DoneKey = "BountyHunter.AdminMenuAutoBuild.Done";

        static AdminMenuAutoBuild()
        {
            EditorApplication.delayCall += TryBuild;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += TryBuild;
        }

        private static void TryBuild()
        {
            if (SessionState.GetBool(DoneKey, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorSceneManager.GetActiveScene().name != SceneName) return;

            SessionState.SetBool(DoneKey, true);
            if (Object.FindFirstObjectByType<AdminMenu>(FindObjectsInactive.Include) != null) return;
            AdminMenuBuilder.Create();
        }
    }
}
