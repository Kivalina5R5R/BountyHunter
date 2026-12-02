using System;
using System.Collections;
using System.Collections.Generic;
using Fortal.Players;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace BountyHunter.Thieves
{
    // The Most Wanted boss chase, played after the last map and before the result (MapSwitcher's
    // finale). First its entrance, entranceSeconds with the wall reading BOSS CHASE!: pigeon feathers
    // blow across the floor and wall (BossFeatherShower). As they go, on the floor a cloud of smoke
    // puffs up and the boss shows in it and steps out (the smoke bomb's arrival), then up to
    // chaseSeconds of chasing in touchesToCatch rounds. Each round the boss throws a smoke bomb and
    // splits into several bodies that look and run the same (BossSplit), as many as there are players
    // plus the round's number (at least leastCountedPlayers count, between fewestBodies and
    // mostBodies). A player who touches a copy has it burst into water over them and pays shotFine (or
    // what they have). Touching the real one, the only one that shoots its water gun (warning circles
    // all over the floor, shotFine too), is a catch: it pays catchReward, the copies go in smoke and the
    // next round starts. The last catch stops the clock: the boss is
    // caught in a scuffle, every player earns goodEndReward, and the game waits outroSeconds (BossFinale
    // then plays the Good End). When the time runs out
    // first, the copies go, the boss runs off the floor and the result comes once it is gone. The wall
    // shows the catches so far on its board (BossChaseBoard), or as the clock's heading without one
    // (headingFormat). There are no passers-by, so nobody is mistaken for the boss. The rooftop's own
    // hiding spots (rooftopSpots) are laid out as the chase begins, only as scenery: the boss never hides.
    // It plays on the boss's own rooftop: its floor picture and its wall (the Boss Wall prefab, with a police
    // helicopter flying past behind the buildings), the stage's own wall pieces put away meanwhile.
    // In Simulation mode, for trying it out, 1 makes the real boss shoot.
    // Console lines start with [BossChase].
    public sealed class BossChase : StageInterlude
    {
        [SerializeField] private UWBPlayerSpawner playerSpawner;
        [SerializeField] private PlayerScoreTag[] scoreTags;
        // Its footfalls while it runs and the dust it kicks up, as for the thieves; either may be left empty.
        [SerializeField] private GameSfx sounds;
        [SerializeField] private Sprite[] dustSprites;
        // The feathers blowing across the floor and wall in the entrance; leave empty for none.
        [FormerlySerializedAs("rosePetal")]
        [SerializeField] private Sprite feather;

        [Header("Rooftop")]
        // The boss's own map for the chase: its floor picture (put back afterwards), its wall (the Boss
        // Wall prefab in the wall's background, off until the chase; its Sky is where the helicopter
        // flies, under the buildings in front) and the stage's wall pieces put away meanwhile (the
        // board, the posters, the dogs' pictures; the clock and the score tags stay). Any may be empty.
        [SerializeField] private RawImage floorImage;
        [SerializeField] private Texture bossFloor;
        [SerializeField] private GameObject wallPanel;
        // The board on the Boss Wall reading BOSS CHASE! with the catches so far and a pair of
        // handcuffs per catch; with it, the clock shows no heading of its own. May be empty.
        [SerializeField] private BossChaseBoard board;
        [SerializeField] private RectTransform wallSky;
        // The rooftop's own hiding spots (Assets/ART/BG/MapBoss/BossHide*), laid out by the hiding
        // spots' scatter in place of the last map's, turned at most rooftopSpotTilt degrees either way
        // and sized against the player like a map's (MapSwitcher). Empty keeps the last map's.
        [SerializeField] private Fortal.Displays.BushScatter spotScatter;
        [SerializeField] private Sprite[] rooftopSpots;
        [SerializeField, Range(0f, 180f)] private float rooftopSpotTilt = 20f;
        [SerializeField] private Vector2 rooftopSpotSize = new Vector2(1.1f, 1.35f);
        [SerializeField] private GameObject[] hideDuringChase;
        // Parts switched off rather than hidden, where the object itself must stay (a dog's own
        // picture, whose score tag is a child of it).
        [SerializeField] private Behaviour[] switchOffDuringChase;
        [SerializeField] private Sprite helicopter;
        [SerializeField] private Sprite helicopterRotor;
        // The feathers blow in over this much past the boss's floor (the edges of the floor seen).
        [FormerlySerializedAs("petalFloorMargin")]
        [SerializeField, Min(0f)] private float featherFloorMargin = 0.35f;
        // Shows the heading and the time left on the wall.
        [SerializeField] private StageTimer timer;
        // The rest before the chase, its rules on the wall; may be empty, for no rest.
        [SerializeField] private WallTutorial tutorial;
        // The scuffle played where the boss is caught at the end.
        [SerializeField] private CatchBrawl.Art catchBrawl;

        [Header("Boss")]
        [SerializeField] private BossSheet walk = new BossSheet(10, 60, new Vector2(0.523f, 0.012f));
        [SerializeField] private BossSheet shoot = new BossSheet(7, 90, new Vector2(0.689f, 0.024f));
        [SerializeField] private BossSheet smokeBomb = new BossSheet(10, 90, new Vector2(0.532f, 0.110f));
        [SerializeField] private BossSettings boss = new BossSettings();
        // The floor the boss runs on (x and world z), like the thieves'.
        [SerializeField] private Vector2 areaMin = new Vector2(-5.15f, -2.3f);
        [SerializeField] private Vector2 areaMax = new Vector2(5.15f, 2.3f);

        [Header("Timing (seconds)")]
        [SerializeField, Min(0.5f)] private float entranceSeconds = 4.5f;
        [SerializeField, Min(1f)] private float chaseSeconds = 70f;
        [SerializeField, Min(0f)] private float outroSeconds = 5f;
        // How many times the real boss must be caught: one a round.
        [SerializeField, Min(1)] private int touchesToCatch = 3;
        // {0} catches so far, {1} touchesToCatch.
        [SerializeField] private string headingFormat = "BOSS CHASE! {0}/{1}";
        // Most it waits for the boss to run off the floor before the result comes anyway.
        [SerializeField, Min(0.5f)] private float mostRunOffSeconds = 5f;

        [Header("Splitting")]
        // Bodies in a round, the real one included: the players in play (at least leastCountedPlayers)
        // plus the round's number, kept in this range.
        [SerializeField, Min(0)] private int leastCountedPlayers = 2;
        [SerializeField, Min(1)] private int fewestBodies = 3;
        [SerializeField, Min(1)] private int mostBodies = 8;
        // With up to this many players the copies run at slowCopyShare of the real one's speed.
        [SerializeField, Min(0)] private int slowCopiesUpToPlayers = 2;
        [SerializeField, Range(0.3f, 1f)] private float slowCopyShare = 0.85f;

        [Header("Money")]
        [SerializeField, Min(0)] private int catchReward = 30;
        // Paid to every player when the boss is caught (the Good End); the Bad End pays nothing.
        [SerializeField, Min(0)] private int goodEndReward = 20;
        // For being hit by its water and for touching a copy.
        [SerializeField, Min(0)] private int shotFine = 5;
        [SerializeField] private Color gainColor = new Color(1f, 0.82f, 0.25f, 1f);
        [SerializeField] private Color damageColor = new Color(1f, 0.22f, 0.16f, 1f);
        [SerializeField] private TMP_FontAsset damageFont;
        [SerializeField] private Material damageMaterial;

        private BossMove walkMove;
        private BossMove shootMove;
        private BossMove smokeMove;
        private BossController chased;
        private BossSplit split;
        private SpawnerPlayerLocator players;
        private bool skipping;
        private bool ready;
        private BossFeatherShower wallFeathers;
        private PictureSwap floorSwap;
        private BossStaging staging;
        private BossHelicopter hovering;
        private int touches;
        // For the playtest numbers: when this round's bodies came out, and the copies touched since.
        private float roundStartedAt;
        private int copiesTouched;
        private ScenePreload.Ticket preparation;

        // Moments for its sounds (BossSfx): the boss put on the floor (its own moves are heard through
        // it), the helicopter starting to fly past, the feathers blowing in, the boss caught, and the
        // boss running off when nobody caught it.
        public event Action<BossController> BossOnFloor;
        public event Action<BossHelicopter> HelicopterFlying;
        public event Action EntranceStarted;
        public event Action BossCaught;
        // A player's touch of the real boss, for the tie-breaks at the result.
        public event Action<UWBPlayerController> BossCatch;
        public event Action BossRunningOff;
        // A copy burst into water over the player who touched it.
        public event Action CopyBurst;

        private void Awake()
        {
            if (wallPanel != null) wallPanel.SetActive(false);
            players = new SpawnerPlayerLocator(playerSpawner);
            preparation = ScenePreload.Enqueue(this, 100, PrepareMoves());
        }

        private IEnumerator PrepareMoves()
        {
            foreach (BossSheet sheet in new[] { walk, smokeBomb, shoot })
            {
                IEnumerator steps = sheet.Preload(boss.PixelsPerUnit);
                while (steps.MoveNext()) yield return null;
            }
        }

        public override IEnumerator Prepare()
        {
            if (preparation == null) preparation = ScenePreload.Enqueue(this, 100, PrepareMoves());
            preparation.Prioritize();
            while (!preparation.Completed) yield return null;
        }

        private void OnDestroy()
        {
            foreach (BossSheet sheet in new[] { walk, smokeBomb, shoot }) sheet?.Release();
        }

        // What the boss phases put away on the wall and how the score tags line up (the vault before
        // the chase clears the wall the same way).
        public BossStaging NewStaging()
        {
            BossScoreTagSpots tagSpots = wallPanel != null ? wallPanel.GetComponentInChildren<BossScoreTagSpots>(true) : null;
            return new BossStaging(hideDuringChase, switchOffDuringChase, scoreTags, tagSpots);
        }

        // The boss's settings, for the vault before the chase (BossVault), which plays the same boss.
        public BossSettings Settings => boss;

        // The boss's walk, for the vault too (made once the sheets are ready: after Prepare).
        public BossMove Walk
        {
            get
            {
                MakeMoves();
                return walkMove;
            }
        }

        private void MakeMoves()
        {
            walkMove ??= new BossMove(walk, boss.PixelsPerUnit);
            shootMove ??= new BossMove(shoot, boss.PixelsPerUnit);
            smokeMove ??= new BossMove(smokeBomb, boss.PixelsPerUnit);
        }

        public override void Begin()
        {
            skipping = false;
            touches = 0;
            copiesTouched = 0;
            MakeMoves();
            ready = !walkMove.IsEmpty;
            if (!ready)
            {
                Debug.LogError("[BossChase] The boss has no walk sheet, so the chase is skipped: set Walk's texture (Assets/ART/Boss/Sheets/BossWalk.png)", this);
                return;
            }

            LayOutRooftopSpots();
            split = new BossSplit(players, boss, transform, areaMin, areaMax, (spot, share) => MakeBody("Boss Copy", spot, null, share));
            split.CopyTouched += OnCopyTouched;
            chased = MakeBody("Boss", Middle(), shootMove, 1f);
            split.Follow(chased);
            chased.Touched += OnTouched;
            chased.Shot += OnShot;
            BossOnFloor?.Invoke(chased);
            if (timer != null) timer.SetHeading(Heading());
            ShowRooftop();
            Debug.Log("[BossChase] The boss is on the floor", this);
        }

        // The boss or a copy of it, the same but for the gun (shooting null for a copy) and the speed.
        private BossController MakeBody(string bodyName, Vector3 at, BossMove shooting, float runShare)
        {
            BossController body = BossController.Create(bodyName, at, transform, boss, walkMove, shooting, smokeMove, players, split, areaMin, areaMax, runShare);
            if (dustSprites != null && dustSprites.Length > 0) body.gameObject.AddComponent<DustTrail>().Initialize(dustSprites, body.Picture);
            if (sounds != null) body.gameObject.AddComponent<Footsteps>().Initialize(sounds, body.Picture);
            return body;
        }

        public override IEnumerator Run()
        {
            if (!ready) yield break;

            // The rest first: the chase's rules on the wall, the clock waiting, the boss not yet in.
            if (tutorial != null) yield return tutorial.Brief(TutorialPart.BossChase, () => skipping);
            if (timer != null) timer.StartCountdown(Heading(), entranceSeconds + chaseSeconds);
            float start = Time.time;
            Vector3 middle = Middle();
            Canvas.ForceUpdateCanvases();
            RectTransform wall = wallPanel != null ? wallPanel.transform as RectTransform : null;
            if (feather != null && floorImage != null && floorImage.canvas != null)
                BossFeatherShower.Begin(feather, FeatherFloor(), entranceSeconds, transform, floorImage.canvas.worldCamera);
            if (feather != null && wall != null) wallFeathers = BossFeatherShower.BeginOnWall(feather, wall, entranceSeconds);
            EntranceStarted?.Invoke();
            yield return Until(start + entranceSeconds);
            chased.ArriveAt(middle);
            Debug.Log("[BossChase] The feathers settle; the boss appears in a cloud of smoke", this);
            float timeUp = start + entranceSeconds + chaseSeconds;
            bool hasSplit = false;
            while (Time.time < timeUp && !skipping && !Caught)
            {
                // Out of its entrance's smoke, it throws a bomb and splits for the first round.
                if (!hasSplit && chased.IsRunning)
                {
                    hasSplit = true;
                    StartRound(true);
                }

                yield return null;
            }

            split.PuffAway();
            ClearWater();
            if (Caught)
            {
                yield return PlayCaught();
                yield break;
            }

            // Skipped: it just stops, without the run off and its sound under what plays next.
            if (skipping)
            {
                if (timer != null) timer.Stop();
                chased.Finish();
                yield break;
            }

            chased.RunOff();
            BossRunningOff?.Invoke();
            float giveUp = Time.time + mostRunOffSeconds;
            while (!chased.HasLeft && Time.time < giveUp && !skipping) yield return null;
            Debug.Log($"[BossChase] The boss got away at {Time.realtimeSinceStartup:0.0}s: Bad End, {touches}/{touchesToCatch} catches, {copiesTouched} copies touched in the last round", this);
        }

        // The boss vanishes in smoke (throwing the bomb first, or at once after a touch), and all the
        // round's bodies come out of theirs together.
        private void StartRound(bool thrown)
        {
            chased.VanishThenArrive(thrown, () =>
            {
                int inPlay = PlayersInPlay();
                int bodies = Mathf.Clamp(Mathf.Max(inPlay, leastCountedPlayers) + touches + 1, fewestBodies, mostBodies);
                roundStartedAt = Time.time;
                copiesTouched = 0;
                Debug.Log($"[BossChase] Round {touches + 1}: {bodies} bodies for {inPlay} players", this);
                return split.Scatter(bodies, inPlay <= slowCopiesUpToPlayers ? slowCopyShare : 1f);
            });
        }

        private int PlayersInPlay()
        {
            int count = 0;
            if (scoreTags == null) return count;

            foreach (PlayerScoreTag tag in scoreTags)
            {
                if (tag != null && tag.InPlay) count++;
            }

            return count;
        }

        // Whether the boss was caught (the Good End); false while the chase runs or once it got away.
        public bool Caught => touches >= touchesToCatch;

        // The clock stops, the boss is caught in a scuffle and everyone earns the Good End's reward,
        // then a pause before the Good End (BossFinale).
        private IEnumerator PlayCaught()
        {
            if (timer != null) timer.Stop();
            chased.Finish();
            CatchBrawl.Play(chased.transform.position, catchBrawl, transform);
            BossCaught?.Invoke();
            PayEveryone(goodEndReward);
            Debug.Log($"[BossChase] The boss is caught at {Time.realtimeSinceStartup:0.0}s: Good End, everyone +{goodEndReward}$", this);
            float caughtAt = Time.time;
            yield return Until(caughtAt + CatchBrawl.StampSeconds);
            chased.gameObject.SetActive(false);
            yield return Until(caughtAt + outroSeconds);
        }

        private void PayEveryone(int amount)
        {
            if (scoreTags == null || amount <= 0) return;

            foreach (PlayerScoreTag tag in scoreTags)
            {
                if (tag != null && tag.InPlay) tag.SetScore(tag.Score + amount);
            }
        }

        private string Heading()
        {
            if (board != null) return string.Empty;
            return string.Format(headingFormat, Mathf.Min(touches, touchesToCatch), touchesToCatch);
        }

        public override void End()
        {
            StopAllCoroutines();
            if (tutorial != null) tutorial.Clear();
            ClearWater();
            if (wallFeathers != null) Destroy(wallFeathers.gameObject);
            wallFeathers = null;
            foreach (BossFeatherShower shower in GetComponentsInChildren<BossFeatherShower>()) Destroy(shower.gameObject);
            if (split != null)
            {
                split.CopyTouched -= OnCopyTouched;
                split.PuffAway();
                split = null;
            }

            foreach (SpriteFadeOut cloud in GetComponentsInChildren<SpriteFadeOut>()) Destroy(cloud.gameObject);
            if (chased != null)
            {
                chased.Touched -= OnTouched;
                chased.Shot -= OnShot;
                Destroy(chased.gameObject);
                chased = null;
            }

            if (timer != null) timer.Stop();
            LeaveRooftop();
        }

        private void Update()
        {
            if (chased == null || Keyboard.current == null || playerSpawner == null || !playerSpawner.IsStandaloneSimulationMode) return;

            if (Keyboard.current.digit1Key.wasPressedThisFrame && !chased.TryShoot()) Debug.Log("[BossChase] Key 1: the boss is busy", this);
        }

        public override void Skip()
        {
            skipping = true;
        }

        // Water still coming down from the boss's last shot goes, so it hits nobody after the chase.
        private void ClearWater()
        {
            foreach (BossWaterVolley volley in GetComponentsInChildren<BossWaterVolley>())
            {
                Destroy(volley.gameObject);
            }
        }

        // A skip ends every wait at once.
        private IEnumerator Until(float time)
        {
            while (Time.time < time && !skipping) yield return null;
        }

        // The boss's floor and wall instead of the last map's (the stage's wall pieces put away), with
        // the helicopter flying past.
        private void ShowRooftop()
        {
            floorSwap = new PictureSwap(floorImage, bossFloor);
            floorSwap.Show();
            staging = NewStaging();
            staging.Show();
            if (wallPanel != null) wallPanel.SetActive(true);
            if (board != null) board.Show(Mathf.Min(touches, touchesToCatch), touchesToCatch);
            if (helicopter != null && wallSky != null) hovering = BossHelicopter.Fly(wallSky, helicopter, helicopterRotor);
            if (hovering != null) HelicopterFlying?.Invoke(hovering);
        }

        // The rooftop's own hiding spots in place of the last map's (nothing else stands on the
        // rooftop, so nothing is kept clear).
        private void LayOutRooftopSpots()
        {
            if (spotScatter == null || rooftopSpots == null || rooftopSpots.Length == 0) return;

            spotScatter.UseSprites(rooftopSpots, rooftopSpotTilt, rooftopSpotSize);
            spotScatter.UseKeepClear(null);
            spotScatter.Scatter();
        }

        private void LeaveRooftop()
        {
            floorSwap?.PutBack();
            if (hovering != null) Destroy(hovering.gameObject);
            hovering = null;
            if (wallPanel != null) wallPanel.SetActive(false);
            staging?.PutBack();
            staging = null;
        }

        private Rect FeatherFloor()
        {
            return Rect.MinMaxRect(areaMin.x - featherFloorMargin, areaMin.y - featherFloorMargin, areaMax.x + featherFloorMargin, areaMax.y + featherFloorMargin);
        }

        private Vector3 Middle()
        {
            return new Vector3((areaMin.x + areaMax.x) * 0.5f, 0f, (areaMin.y + areaMax.y) * 0.5f);
        }

        // A copy burst into water over the player.
        private void OnCopyTouched(UWBPlayerController player)
        {
            copiesTouched++;
            CopyBurst?.Invoke();
            Debug.Log($"[BossChase] Player {player.PlayerId} touches a copy ({copiesTouched} this round)", this);
            OnShot(player);
        }

        private void OnTouched(BossController touched, UWBPlayerController player)
        {
            if (Caught) return;

            BossCatch?.Invoke(player);
            touches++;
            split.PuffAway();
            if (!Caught) StartRound(false);
            if (timer != null) timer.SetHeading(Heading());
            if (board != null) board.SetCaught(Mathf.Min(touches, touchesToCatch));
            Debug.Log($"[BossChase] Catch {touches}/{touchesToCatch} after {Time.time - roundStartedAt:0.0}s, {copiesTouched} copies touched", this);

            PlayerScoreTag tag = TagOf(player);
            if (tag == null || catchReward <= 0) return;

            tag.SetScore(tag.Score + catchReward);
            FloorDamage.Play(player.transform.position, $"+{catchReward}$", gainColor, damageFont, damageMaterial, transform);
            Debug.Log($"[BossChase] Player {player.PlayerId} touches the boss: +{catchReward}$ (total {tag.Score}$)", this);
        }

        private void OnShot(UWBPlayerController player)
        {
            PlayerScoreTag tag = TagOf(player);
            if (tag == null) return;

            int lost = Mathf.Min(shotFine, tag.Score);
            if (lost <= 0) return;

            tag.SetScore(tag.Score - lost);
            FloorDamage.Play(player.transform.position, $"-{lost}$", damageColor, damageFont, damageMaterial, transform);
            Debug.Log($"[BossChase] Player {player.PlayerId} is soaked: -{lost}$ (total {tag.Score}$)", this);
        }

        private PlayerScoreTag TagOf(UWBPlayerController player)
        {
            if (player == null || scoreTags == null) return null;

            foreach (PlayerScoreTag tag in scoreTags)
            {
                if (tag != null && tag.InPlay && tag.PlayerNumber == player.PlayerId) return tag;
            }

            return null;
        }
    }
}
