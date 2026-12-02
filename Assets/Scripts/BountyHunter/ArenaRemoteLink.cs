using Fortal.Arena;
using Fortal.Displays;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BountyHunter.Thieves
{
    // Connects the Fortal web launcher's UDP commands to the HOW TO PLAY board on the wall, and the
    // kiosk's TH/EN button to the game's language (GameLanguage: the rule cards, the HOW TO PLAY
    // board and its remote all follow it; T in the game swaps it too, and the launcher reads it
    // back). H in the game opens or closes the board, under the same rule as the launcher: the board
    // may open only during the intro, and it drops away when the intro gives way to the game. It adds
    // itself next to the intro as the scene loads, so no scene set-up can be left out of a build.
    // Console lines start with [ArenaRemoteLink].
    public sealed class ArenaRemoteLink : MonoBehaviour
    {
        private TutorialPopup tutorial;
        private IntroSequence intro;
        private IntroShow introShow;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            // The language works whatever is in the scene.
            FortalArenaRemote.GetLanguage = () => GameLanguage.Code;
            FortalArenaRemote.SetLanguage = GameLanguage.Set;
            Debug.Log("[ArenaRemoteLink] The kiosk's TH/EN switches the game's language");

            var intro = FindFirstObjectByType<IntroSequence>(FindObjectsInactive.Include);
            var tutorial = FindFirstObjectByType<TutorialPopup>(FindObjectsInactive.Include);
            if (intro == null || tutorial == null)
            {
                Debug.LogWarning("[ArenaRemoteLink] Needs the tutorial and the intro: the launcher cannot open the tutorial");
                return;
            }

            if (!intro.TryGetComponent(out ArenaRemoteLink link)) link = intro.gameObject.AddComponent<ArenaRemoteLink>();
            link.Connect(tutorial, intro);
        }

        private void Connect(TutorialPopup board, IntroSequence introSequence)
        {
            tutorial = board;
            intro = introSequence;
            FortalArenaRemote.IsTutorialOpen = () => tutorial.IsOpen;
            introShow = FindFirstObjectByType<IntroShow>(FindObjectsInactive.Include);
            FortalArenaRemote.CanOpenTutorial = CanOpen;
            FortalArenaRemote.OpenTutorial = tutorial.Open;
            FortalArenaRemote.CloseTutorial = tutorial.Close;
            // The launcher's BACK / NEXT turn the board's pages (kit 3.1).
            FortalArenaRemote.GetTutorialPage = () => tutorial.PageNumber;
            FortalArenaRemote.GetTutorialPageCount = () => tutorial.PageCount;
            FortalArenaRemote.ShowTutorialPage = tutorial.GoToPage;
            intro.Leaving += tutorial.Close;
            Debug.Log("[ArenaRemoteLink] The launcher can open the tutorial while the players pick their characters", this);
        }

        // H opens HOW TO PLAY when it may open, and closes it when it is open.
        private void Update()
        {
            if (tutorial == null || Keyboard.current == null || !Keyboard.current.hKey.wasPressedThisFrame) return;

            if (tutorial.IsOpen) tutorial.Close();
            else if (CanOpen()) tutorial.Open();
            else
            {
                Debug.Log("[ArenaRemoteLink] H: HOW TO PLAY opens only while the players pick their characters", this);
                return;
            }

            FortalArenaRemote.ReportNow();
        }

        // Only while the players pick their characters: once the intro film has played (the dogs are
        // idling) and until the game starts. It never opens by itself.
        private bool CanOpen()
        {
            return intro.IsShowing && (introShow == null || introShow.IsIdling);
        }

        private void OnDestroy()
        {
            if (tutorial == null || intro == null) return;

            FortalArenaRemote.IsTutorialOpen = null;
            FortalArenaRemote.CanOpenTutorial = null;
            FortalArenaRemote.OpenTutorial = null;
            FortalArenaRemote.CloseTutorial = null;
            FortalArenaRemote.GetTutorialPage = null;
            FortalArenaRemote.GetTutorialPageCount = null;
            FortalArenaRemote.ShowTutorialPage = null;
            intro.Leaving -= tutorial.Close;
        }
    }
}
