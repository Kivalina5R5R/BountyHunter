using Fortal.Arena;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BountyHunter.Thieves
{
    // The launcher's START button (kit 3.2): shown while the intro waits for it. Until it is pressed
    // the dogs keep idling by the car and the floor shows no character cards; pressing it (once the
    // launcher has taken the players' credit) brings the cards out, and the floor counts down once
    // everyone has picked. So a round cannot be played without paying. P on the
    // keyboard presses it as the launcher would (no credit is taken), and so does
    // Tools > Fortal > Arena Remote Tester in the Editor. Enter / Space stay as the staff's own start. It adds
    // itself next to the intro as the scene loads. Console lines start with [ArenaStartButton].
    public sealed class ArenaStartButton : MonoBehaviour
    {
        private IntroSequence intro;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var introSequence = FindFirstObjectByType<IntroSequence>(FindObjectsInactive.Include);
            if (introSequence == null)
            {
                Debug.LogWarning("[ArenaStartButton] No intro: the launcher has no START");
                return;
            }

            if (!introSequence.TryGetComponent(out ArenaStartButton button)) button = introSequence.gameObject.AddComponent<ArenaStartButton>();
            button.Connect(introSequence);
        }

        private void Connect(IntroSequence introSequence)
        {
            intro = introSequence;
            FortalArenaButtons.AddStart(Press, () => intro != null && intro.IsWaitingForStart);
            intro.WaitForStartPress();
            Debug.Log("[ArenaStartButton] The character cards wait for the launcher's START (Enter / Space start the game at once)", this);
        }

        // P goes the same way as the launcher's press, so it too is refused when START is not showing.
        private void Update()
        {
            if (Keyboard.current == null || !Keyboard.current.pKey.wasPressedThisFrame) return;

            if (FortalArenaButtons.Press("start", "START")) FortalArenaRemote.ReportNow();
            else Debug.Log("[ArenaStartButton] P: START works only while the intro waits for it", this);
        }

        private void Press()
        {
            Debug.Log("[ArenaStartButton] START pressed: the character cards come out", this);
            intro.PressStart();
        }

        private void OnDestroy()
        {
            if (intro != null) FortalArenaButtons.Remove("start");
        }
    }
}
