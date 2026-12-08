using System.Collections;
using Fortal.Players;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // When the commander says what (Voice_Guide_BH_Commander.md and BH_Voice_Tuning_Note.md): it
    // listens to the game's moments and hands each line to CommanderVoice. The lines that must be
    // heard (A, B, C-01, C-02, L-01, V, X-03, X-04, R) and those tied to a mechanic the players must
    // see coming (C-03, D-01, W) are queued (Say); those said while playing (G, P, M, X-01, X-02,
    // X-05) go through CommanderHints, which spaces them out. Any source left empty just never
    // speaks. CommanderVoiceAutoWire adds it and fills it in when the editor loads.
    [RequireComponent(typeof(CommanderVoice))]
    public sealed class CommanderVoiceCues : MonoBehaviour
    {
        [Header("Intro")]
        [SerializeField] private IntroSequence intro;
        [SerializeField] private IntroShow introShow;
        [SerializeField] private CharacterSelect characterSelect;
        [SerializeField] private FloorCountdown countdown;

        [Header("Stages")]
        [SerializeField] private WallTutorial tutorial;
        [SerializeField] private BountyRounds rounds;
        [SerializeField] private ThiefSpawner spawner;
        [SerializeField] private BombSquad bombs;
        [SerializeField] private NpcCrowd npcs;
        [SerializeField] private StunGunPickups pickups;
        [SerializeField] private PoliceCuffs policeCuffs;
        [SerializeField] private LuckyWheel wheel;

        [Header("Mini games and the boss")]
        [SerializeField] private MapSwitcher switcher;
        [SerializeField] private CctvPuzzle cctv;
        [SerializeField] private CctvWall cctvWall;
        [SerializeField] private BossVault vault;
        [SerializeField] private BossChase chase;

        [Header("Result")]
        [SerializeField] private ResultScreen result;

        private CommanderVoice voice;
        private CommanderHints hints;
        private int stage;
        private bool startCallSaid;
        private bool positionsSaid;
        private bool cuffsWarning;
        private float nextIntroCallAt;

        private void Awake()
        {
            voice = GetComponent<CommanderVoice>();
        }

        private void Start()
        {
            hints = new CommanderHints(voice, voice.Settings);
        }

        private void OnEnable()
        {
            if (intro != null) intro.Leaving += OnGameStarting;
            if (characterSelect != null) characterSelect.Revealed += OnCardsRevealed;
            if (countdown != null) countdown.NumberShown += OnCountdownNumber;
            if (tutorial != null) tutorial.BriefStarted += OnBriefStarted;
            if (rounds != null) rounds.StageStarted += OnStageStarted;
            if (spawner != null) spawner.ThiefCaught += OnThiefCaught;
            if (bombs != null) bombs.BombDropped += OnBombDropped;
            if (npcs != null) npcs.NpcBumped += OnNpcBumped;
            if (pickups != null) pickups.Dropped += OnStunGunDropped;
            if (policeCuffs != null) policeCuffs.ThiefCuffed += OnThiefCuffed;
            if (wheel != null) wheel.Landed += OnWheelLanded;
            if (switcher != null) switcher.InterludeBegun += OnInterludeBegun;
            if (cctv != null) cctv.AnswersOpened += OnCctvAnswersOpened;
            if (cctvWall != null) cctvWall.BinsSwapping += OnBinsSwapping;
            if (vault != null)
            {
                vault.LightsWarned += OnLightsWarned;
                vault.Ended += OnVaultEnded;
            }

            if (chase != null)
            {
                chase.BossVanished += OnBossVanished;
                chase.BossCuffed += OnBossCuffed;
                chase.BossBrokeFree += OnBossBrokeFree;
                chase.BossCaught += OnBossCaught;
                chase.BossRunningOff += OnBossRunningOff;
            }

            if (result != null) result.Showing += OnResultShowing;
            voice.Finished += OnLineFinished;
        }

        private void OnDisable()
        {
            if (intro != null) intro.Leaving -= OnGameStarting;
            if (characterSelect != null) characterSelect.Revealed -= OnCardsRevealed;
            if (countdown != null) countdown.NumberShown -= OnCountdownNumber;
            if (tutorial != null) tutorial.BriefStarted -= OnBriefStarted;
            if (rounds != null) rounds.StageStarted -= OnStageStarted;
            if (spawner != null) spawner.ThiefCaught -= OnThiefCaught;
            if (bombs != null) bombs.BombDropped -= OnBombDropped;
            if (npcs != null) npcs.NpcBumped -= OnNpcBumped;
            if (pickups != null) pickups.Dropped -= OnStunGunDropped;
            if (policeCuffs != null) policeCuffs.ThiefCuffed -= OnThiefCuffed;
            if (wheel != null) wheel.Landed -= OnWheelLanded;
            if (switcher != null) switcher.InterludeBegun -= OnInterludeBegun;
            if (cctv != null) cctv.AnswersOpened -= OnCctvAnswersOpened;
            if (cctvWall != null) cctvWall.BinsSwapping -= OnBinsSwapping;
            if (vault != null)
            {
                vault.LightsWarned -= OnLightsWarned;
                vault.Ended -= OnVaultEnded;
            }

            if (chase != null)
            {
                chase.BossVanished -= OnBossVanished;
                chase.BossCuffed -= OnBossCuffed;
                chase.BossBrokeFree -= OnBossBrokeFree;
                chase.BossCaught -= OnBossCaught;
                chase.BossRunningOff -= OnBossRunningOff;
            }

            if (result != null) result.Showing -= OnResultShowing;
            voice.Finished -= OnLineFinished;
        }

        private void OnDestroy()
        {
            hints?.Dispose();
        }

        private void Update()
        {
            hints?.Update();
            CallWhileWaitingForStart();
            WarnOfSlippingCuffs();
        }

        // A-01 every introCallSeconds while the dogs idle and the intro waits for the launcher's START.
        private void CallWhileWaitingForStart()
        {
            bool waiting = intro != null && intro.IsWaitingForStart && (introShow == null || introShow.IsIdling);
            if (!waiting)
            {
                startCallSaid = false;
                return;
            }

            if (startCallSaid && Time.unscaledTime < nextIntroCallAt) return;
            if (!voice.TrySayNow(CommanderLine.A01)) return;

            startCallSaid = true;
            nextIntroCallAt = Time.unscaledTime + voice.Settings.IntroCallSeconds;
        }

        // M-02 as a thief's handcuffs start flashing red.
        private void WarnOfSlippingCuffs()
        {
            bool warning = policeCuffs != null && policeCuffs.TryGetWarning(out _);
            if (warning && !cuffsWarning) hints?.TrySay(CommanderLine.M02);
            cuffsWarning = warning;
        }

        private void OnGameStarting()
        {
            hints?.Reset();
        }

        private void OnCardsRevealed() => voice.Say(CommanderLine.A02);

        // A-03 once everyone has picked, as the 3, 2, 1 begins (once per game, even if the count restarts).
        private void OnCountdownNumber(int number)
        {
            if (positionsSaid) return;

            positionsSaid = true;
            voice.Say(CommanderLine.A03);
        }

        private void OnBriefStarted(TutorialPart part)
        {
            hints?.DropPending();
            switch (part)
            {
                case TutorialPart.Stage1: voice.Say(CommanderLine.B01); break;
                case TutorialPart.Stage2: voice.Say(CommanderLine.B02); break;
                case TutorialPart.Stage3: voice.Say(CommanderLine.B03); break;
                case TutorialPart.BossVault: voice.Say(CommanderLine.B04); break;
                case TutorialPart.BossChase: voice.Say(CommanderLine.B05); break;
            }
        }

        private void OnStageStarted(int number)
        {
            stage = number;
            hints?.ResetStage();
        }

        private void OnThiefCaught(ThiefController thief, UWBPlayerController player) => hints?.TrySay(CommanderLine.G01);

        private void OnBombDropped(Vector3 spot, float fuseSeconds) => hints?.TrySay(CommanderLine.G02);

        private void OnNpcBumped(NpcWalker npc, UWBPlayerController player) => hints?.TrySay(CommanderLine.G03);

        private void OnStunGunDropped(Vector3 spot)
        {
            if (stage == 2) hints?.TrySay(CommanderLine.P01);
        }

        private void OnThiefCuffed(ThiefController thief, UWBPlayerController player) => hints?.TrySay(CommanderLine.M01);

        private void OnWheelLanded(UWBPlayerController player, LuckyWheelResult outcome)
        {
            switch (outcome)
            {
                case LuckyWheelResult.MoreHiding: voice.Say(CommanderLine.W01); break;
                case LuckyWheelResult.StunGunsForAll: voice.Say(CommanderLine.W02); break;
                case LuckyWheelResult.MoveCars: voice.Say(CommanderLine.W03); break;
            }
        }

        private void OnInterludeBegun(StageInterlude interlude)
        {
            hints?.DropPending();
            if (interlude is CctvPuzzle) voice.Say(CommanderLine.C01);
            else if (interlude is LineupPuzzle) voice.Say(CommanderLine.L01);
        }

        private void OnCctvAnswersOpened() => voice.Say(CommanderLine.C02);

        private void OnBinsSwapping() => voice.Say(CommanderLine.C03);

        private void OnLightsWarned() => voice.Say(CommanderLine.D01);

        private void OnVaultEnded(bool diamondStolen) => voice.Say(diamondStolen ? CommanderLine.V02 : CommanderLine.V01);

        private void OnBossVanished() => hints?.TrySay(CommanderLine.X01);

        private void OnBossCuffed() => hints?.TrySay(CommanderLine.X02);

        private void OnBossBrokeFree() => hints?.TrySay(CommanderLine.X05);

        private void OnBossCaught() => voice.Say(CommanderLine.X03);

        private void OnBossRunningOff() => voice.Say(CommanderLine.X04);

        // R-01 as the board comes up, R-02 straight after it (the winner is on the board by then).
        private void OnResultShowing()
        {
            hints?.DropPending();
            voice.Say(CommanderLine.R01);
            voice.Say(CommanderLine.R02);
        }

        // R-03 thanksAfterWinnerSeconds after R-02 has named the winner.
        private void OnLineFinished(CommanderLine line)
        {
            if (line == CommanderLine.R02) StartCoroutine(ThankAfterWinner());
        }

        private IEnumerator ThankAfterWinner()
        {
            yield return new WaitForSecondsRealtime(voice.Settings.ThanksAfterWinnerSeconds);
            voice.Say(CommanderLine.R03);
        }
    }
}
