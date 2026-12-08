using Fortal.Arena;
using Fortal.Displays;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BountyHunter.Thieves
{
    // The staff menu on the 1920x1080 startup screen (Display 3 in the Editor), worked with the mouse.
    // Every button does what one of the game's keys already does (P, Enter, H, N, M, R), plus the
    // language and quitting. The panel itself is authored in the scene (Bounty Hunter > Create Admin
    // Menu builds it); this only wires the buttons, routes the canvas to the admin display and writes
    // the live status. Console lines start with [AdminMenu].
    public sealed class AdminMenu : MonoBehaviour
    {
        private const float StatusSeconds = 0.25f;

        [SerializeField] private DisplayManager displayManager;
        [SerializeField] private IntroSequence intro;
        [SerializeField] private MapSwitcher maps;
        [SerializeField] private ResultSequence result;
        [SerializeField] private StageTimer timer;
        [SerializeField] private Canvas canvas;
        [SerializeField] private TMP_Text statusText;

        [Header("Buttons")]
        [SerializeField] private Button startButton;
        [SerializeField] private Button startNowButton;
        [SerializeField] private Button tutorialButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button miniGameButton;
        [SerializeField] private Button endGameButton;
        [SerializeField] private Button languageButton;
        [SerializeField] private Button quitButton;

        // END and QUIT ask for a second click within this time, so one stray click never ends a round.
        [SerializeField, Min(0.5f)] private float confirmSeconds = 3f;

        private float endArmedUntil = float.NegativeInfinity;
        private float quitArmedUntil = float.NegativeInfinity;
        private string lastAction = "";
        private float nextStatusAt;

        private void Awake()
        {
            if (canvas == null)
            {
                Debug.LogError("[AdminMenu] Assign the admin canvas.", this);
                enabled = false;
                return;
            }

            Listen(startButton, OnStart);
            Listen(startNowButton, OnStartNow);
            Listen(tutorialButton, OnTutorial);
            Listen(nextButton, OnNext);
            Listen(miniGameButton, OnMiniGame);
            Listen(endGameButton, OnEndGame);
            Listen(languageButton, OnLanguage);
            Listen(quitButton, OnQuit);
            RouteCanvas();
        }

        private static void Listen(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null) button.onClick.AddListener(action);
        }

        // The admin display is decided only once the build has found its monitors, so it is followed here.
        private void LateUpdate()
        {
            RouteCanvas();
            if (Time.unscaledTime < nextStatusAt) return;
            nextStatusAt = Time.unscaledTime + StatusSeconds;
            WriteStatus();
        }

        private void RouteCanvas()
        {
            int display = displayManager != null ? displayManager.AdminDisplayIndex : DisplayOutput.RetiredKioskDisplayIndex;
            if (canvas.targetDisplay != display) canvas.targetDisplay = display;
        }

        // Same as the launcher's START (and P): only while the intro waits for it. No credit is taken.
        private void OnStart()
        {
            if (!FortalArenaButtons.Press("start", "START"))
            {
                Report("START works only while the intro waits for it");
                return;
            }

            FortalArenaRemote.ReportNow();
            Report("START pressed");
        }

        // Same as Enter: leaves the intro at once; anyone without a character gets a free one.
        private void OnStartNow()
        {
            if (intro == null || !intro.IsShowing)
            {
                Report("START NOW works only during the intro");
                return;
            }

            intro.StartGame();
            Report("Game started");
        }

        // Same as H: opens HOW TO PLAY while the players pick their characters, closes it when open.
        private void OnTutorial()
        {
            if (FortalArenaRemote.IsTutorialOpen == null)
            {
                Report("The scene has no HOW TO PLAY board");
                return;
            }

            if (FortalArenaRemote.IsTutorialOpen())
            {
                FortalArenaRemote.CloseTutorial?.Invoke();
                Report("HOW TO PLAY closed");
            }
            else if (FortalArenaRemote.CanOpenTutorial != null && FortalArenaRemote.CanOpenTutorial())
            {
                FortalArenaRemote.OpenTutorial?.Invoke();
                Report("HOW TO PLAY opened");
            }
            else
            {
                Report("HOW TO PLAY opens only while the players pick their characters");
                return;
            }

            FortalArenaRemote.ReportNow();
        }

        // Same as N: the next map, or the next step of the mini game that is playing.
        private void OnNext()
        {
            if (!GameUnderWay())
            {
                Report("NEXT works only while the game is on");
                return;
            }

            maps.SkipAhead();
            Report("NEXT");
        }

        // Same as M: ends the stage now and plays the next mini game.
        private void OnMiniGame()
        {
            if (!GameUnderWay())
            {
                Report("MINI GAME NOW works only while the game is on");
                return;
            }

            maps.JumpToInterlude();
            Report("MINI GAME NOW");
        }

        // Same as R: ends the game and brings up the results. Needs a second click.
        private void OnEndGame()
        {
            if (result == null || result.Ended || !GameUnderWay())
            {
                Report("END GAME works only while the game is on");
                return;
            }
            if (!Confirmed(ref endArmedUntil, "END GAME")) return;

            if (result.TryEndGame()) Report("Game ended: results are up");
            else Report("The game could not end yet");
        }

        private void OnLanguage()
        {
            GameLanguage.Toggle();
            Report($"Language: {GameLanguage.Code.ToUpperInvariant()}");
        }

        // Closes the game. Needs a second click.
        private void OnQuit()
        {
            if (!Confirmed(ref quitArmedUntil, "QUIT GAME")) return;

            Report("Quit");
            GameExit.Quit(this);
        }

        // True on the second click within confirmSeconds; the first click only arms the button.
        private bool Confirmed(ref float armedUntil, string label)
        {
            if (Time.unscaledTime <= armedUntil)
            {
                armedUntil = float.NegativeInfinity;
                return true;
            }

            armedUntil = Time.unscaledTime + confirmSeconds;
            Report($"Click {label} again to confirm");
            return false;
        }

        // From the end of the intro until the results; the stage clock lives on the game wall.
        private bool GameUnderWay()
        {
            if (maps == null || (intro != null && intro.IsShowing)) return false;
            return result == null || !result.Ended;
        }

        private void Report(string action)
        {
            lastAction = action;
            Debug.Log($"[AdminMenu] {action}", this);
            WriteStatus();
        }

        private void WriteStatus()
        {
            if (statusText == null) return;
            statusText.text = $"{Phase()}  ·  {GameLanguage.Code.ToUpperInvariant()}\n{lastAction}";
        }

        private string Phase()
        {
            if (result != null && result.Ended) return "Results";
            if (intro != null && intro.IsWaitingForStart) return "Waiting for START";
            if (intro != null && intro.IsShowing)
            {
                bool tutorialOpen = FortalArenaRemote.IsTutorialOpen != null && FortalArenaRemote.IsTutorialOpen();
                return tutorialOpen ? "Picking characters  ·  HOW TO PLAY open" : "Picking characters";
            }
            if (maps == null) return "Playing";

            int map = maps.CurrentMap + 1;
            if (maps.MiniGamePlaying) return $"Mini game after map {map}";
            if (timer != null && timer.isActiveAndEnabled) return $"Map {map}  ·  {Mathf.CeilToInt(timer.Remaining)}s left";
            return $"Map {map}";
        }
    }
}
