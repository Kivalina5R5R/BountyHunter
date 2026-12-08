using System;
using System.Collections;
using System.Collections.Generic;
using Fortal.Players;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;
using Random = UnityEngine.Random;


namespace BountyHunter.Thieves
{
    // The Most Wanted boss chase, played after the last map and before the result (MapSwitcher's
    // finale; boss phase 2, Balance Note v4: escape to the helicopter). First its entrance,
    // entranceSeconds with the wall reading BOSS CHASE!: pigeon feathers blow across the floor and wall
    // (BossFeatherShower). As they go, on the floor a cloud of smoke puffs up and the boss shows in it
    // and steps out (the smoke bomb's arrival), then up to chaseSeconds of chasing. The helicopter
    // hovering on the wall casts its shadow on the floor (HelicopterShadow); the boss makes for it
    // round the players (as for the diamond in the vault) and standing in it (within climbRadius of its
    // middle) fills the climb ring over climbSeconds (off it, the ring drains over climbDrainSeconds);
    // a full ring and it climbs aboard: the Bad End. Every shadowMovesEvery the helicopter flies over to
    // a spot at least shadowClearOfPlayers from every player (else as far from them as it can), its
    // shadow gliding across the floor at shadowGlideSpeed, and the climb starts over once it is there.
    // The boss walks at approachSpeed, sneaking at sneakSpeed after a touch or its smoke bomb (seen
    // then only within sneakSeenWithin of a player, always within alwaysSeenNear of the shadow, never
    // inside its smoke), throws a smoke bomb when a player comes within smokeWhenPlayerWithin (the
    // first after smokeFirstAt, then every smokeEvery), and shoots its water gun at players huddled together (shotFine each). A touch pays the player
    // catchReward and the boss vanishes in smoke and comes back at a spot along the edge away from the
    // players; the last of touchesToCatch touches cuffs it instead (BossEscort): the player leads it to
    // the one police car that drives in, the farther one. Delivered, the leader earns catchReward too and
    // the boss is caught in a scuffle: every player earns goodEndReward, and the game waits outroSeconds
    // (BossFinale then plays the Good End). Should it break free, it vanishes to a spot away from the
    // players and a single touch cuffs it again. When the time runs out first (even mid-escort), the
    // boss runs off the floor: the Bad End, which costs nobody anything. The wall shows the touches so
    // far on its board (BossChaseBoard), or as the clock's heading without one (headingFormat). There
    // are no passers-by. The rooftop's own hiding spots (rooftopSpots) are laid out as the chase begins,
    // only as scenery. It plays on the boss's own rooftop: its floor picture and its wall (the Boss Wall
    // prefab, with a police helicopter hovering behind the buildings), the stage's own wall pieces put
    // away meanwhile. In Simulation mode, for trying it out, 1 makes the boss shoot.
    // Console lines start with [BossChase].
    public sealed class BossChase : StageInterlude
    {
        // The smoke bomb's cloud over the characters (the boss 10, players 20), as in the vault.
        private const int SmokeOrder = 21;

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
        // How many touches it takes: the last cuffs the boss.
        [SerializeField, Min(1)] private int touchesToCatch = 3;
        // {0} catches so far, {1} touchesToCatch.
        [SerializeField] private string headingFormat = "BOSS CHASE! {0}/{1}";
        // Most it waits for the boss to run off the floor before the result comes anyway.
        [SerializeField, Min(0.5f)] private float mostRunOffSeconds = 5f;

        [Header("Helicopter shadow")]
        // The shadow's picture (Assets/ART/BG/MapBoss/P2/HelicopterShadow.png; a soft stand-in is drawn
        // while empty), its width and shade, and the vault's steal ring for its climb ring, drawn with
        // the radial fill.
        [SerializeField] private Sprite shadowPicture;
        [SerializeField, Min(0.2f)] private float shadowWidth = 6.8f;
        [SerializeField] private Color shadowColour = new Color(0f, 0f, 0f, 0.55f);
        [SerializeField, Min(0.1f)] private float shadowGlideSpeed = 2.5f;
        [SerializeField] private Sprite climbRing;
        [SerializeField] private Material radialFill;
        [SerializeField] private Color climbColour = new Color(1f, 0.25f, 0.2f, 1f);
        [SerializeField, Min(0.1f)] private float climbRadius = 0.45f;
        [SerializeField, Min(0.5f)] private float climbSeconds = 4f;
        [SerializeField, Min(1f)] private float climbDrainSeconds = 24f;
        [SerializeField, Min(1f)] private float shadowMovesEvery = 12f;
        [SerializeField, Min(0f)] private float shadowClearOfPlayers = 2.5f;
        // Spots for the shadow and the boss's coming back are this far in from the floor's edge.
        [SerializeField, Min(0f)] private float edgeInset = 0.5f;

        [Header("Boss on the rooftop")]
        // The vault's numbers (BossVault): its speeds, when it can be seen, and its smoke bomb.
        [SerializeField, Min(0.1f)] private float approachSpeed = 0.95f;
        [SerializeField, Min(0.1f)] private float sneakSpeed = 0.7f;
        [SerializeField, Min(0f)] private float sneakSeenWithin = 1.8f;
        [SerializeField, Min(0f)] private float alwaysSeenNear = 1.2f;
        [SerializeField, Min(0f)] private float smokeFirstAt = 7f;
        [SerializeField] private Vector2 smokeEvery = new Vector2(9f, 13f);
        [SerializeField, Min(0f)] private float smokeWhenPlayerWithin = 2.5f;
        [SerializeField, Min(0.2f)] private float smokeRadius = 1.15f;
        [SerializeField, Min(0.5f)] private float smokeSeconds = 6f;

        [Header("Handcuffs")]
        // The market's handcuffs and police car (PoliceCuffs), for the last touch.
        [SerializeField] private BossEscort.Settings escortSettings = new BossEscort.Settings();

        [Header("Money")]
        [SerializeField, Min(0)] private int catchReward = 30;
        // Paid to every player when the boss is caught (the Good End); the Bad End pays nothing.
        [SerializeField, Min(0)] private int goodEndReward = 20;
        // For being hit by its water.
        [SerializeField, Min(0)] private int shotFine = 5;
        [SerializeField] private Color gainColor = new Color(1f, 0.82f, 0.25f, 1f);
        [SerializeField] private Color damageColor = new Color(1f, 0.22f, 0.16f, 1f);
        [SerializeField] private TMP_FontAsset damageFont;
        [SerializeField] private Material damageMaterial;

        private BossMove walkMove;
        private BossMove shootMove;
        private BossMove smokeMove;
        private BossController chased;
        private HelicopterShadow shadow;
        private BossEscort escort;
        private readonly List<VaultSmoke> smokes = new List<VaultSmoke>();
        private SpawnerPlayerLocator players;
        private bool skipping;
        private bool ready;
        private BossFeatherShower wallFeathers;
        private PictureSwap floorSwap;
        private BossStaging staging;
        private BossHelicopter hovering;
        private int touches;
        private bool delivered;
        private float climbed;
        private float shadowMovesAt;
        private float nextSmokeAt;
        // For the playtest numbers: when the chase started, and how often the cuffs broke.
        private float chaseStartedAt;
        private int breakFrees;
        private ScenePreload.Ticket preparation;

        // Moments for its sounds (BossSfx): the boss put on the floor (its own moves are heard through
        // it), the helicopter starting to fly past, the feathers blowing in, the boss caught, and the
        // boss running off when nobody caught it.
        public event Action<BossController> BossOnFloor;
        public event Action<BossHelicopter> HelicopterFlying;
        public event Action EntranceStarted;
        public event Action BossCaught;
        // A player's touch of the boss, for the tie-breaks at the result.
        public event Action<UWBPlayerController> BossCatch;
        public event Action BossRunningOff;
        // A touch before the last sent the boss away in smoke; the last touch cuffed it; it broke out
        // of the cuffs.
        public event Action BossVanished;
        public event Action BossCuffed;
        public event Action BossBrokeFree;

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
            delivered = false;
            climbed = 0f;
            breakFrees = 0;
            MakeMoves();
            ready = !walkMove.IsEmpty;
            if (!ready)
            {
                Debug.LogError("[BossChase] The boss has no walk sheet, so the chase is skipped: set Walk's texture (Assets/ART/Boss/Sheets/BossWalk.png)", this);
                return;
            }

            LayOutRooftopSpots();
            chased = MakeBody("Boss", Middle(), shootMove);
            shadow = HelicopterShadow.Create(transform, shadowPicture, shadowWidth, shadowColour, shadowGlideSpeed, climbRadius, climbRing, radialFill, climbColour);
            shadow.gameObject.SetActive(false);
            chased.HeadFor(() => shadow.Position, approachSpeed, sneakSpeed);
            chased.ShootsAtHuddlesOnly = true;
            chased.Touched += OnTouched;
            chased.Shot += OnShot;
            BossOnFloor?.Invoke(chased);
            if (timer != null) timer.SetHeading(Heading());
            ShowRooftop();
            Debug.Log("[BossChase] The boss is on the floor", this);
        }

        private BossController MakeBody(string bodyName, Vector3 at, BossMove shooting)
        {
            BossController body = BossController.Create(bodyName, at, transform, boss, walkMove, shooting, smokeMove, players, null, areaMin, areaMax);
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
            shadow.gameObject.SetActive(true);
            shadow.PlaceAt(SpotAwayFromPlayers(shadowClearOfPlayers, middle));
            shadowMovesAt = Time.time + shadowMovesEvery;
            chaseStartedAt = Time.time;
            nextSmokeAt = Time.time + smokeFirstAt;
            Debug.Log($"[BossChase] The feathers settle; the boss appears in a cloud of smoke ({PlayersInPlay()} players)", this);
            float timeUp = start + entranceSeconds + chaseSeconds;
            while (Time.time < timeUp && !skipping && !Caught && climbed < 1f)
            {
                PlayFrame();
                yield return null;
            }

            ClearWater();
            if (Caught)
            {
                yield return PlayCaught();
                yield break;
            }

            StopEscort();
            // Skipped: it just stops, without the run off and its sound under what plays next.
            if (skipping)
            {
                if (timer != null) timer.Stop();
                chased.Finish();
                yield break;
            }

            if (timer != null) timer.Stop();
            if (climbed >= 1f)
            {
                yield return PlayClimbedAway();
                yield break;
            }

            chased.RunOff();
            BossRunningOff?.Invoke();
            Debug.Log($"[BossChase] Time is up at {Time.time - chaseStartedAt:0.0}s: the boss gets away (Bad End), {touches}/{touchesToCatch} touches, cuffs broke {breakFrees} times", this);
            float giveUp = Time.time + mostRunOffSeconds;
            while (!chased.HasLeft && Time.time < giveUp && !skipping) yield return null;
        }

        // One frame of the chase.
        private void PlayFrame()
        {
            smokes.RemoveAll(smoke => smoke == null);
            bool inShadow = Climb();
            // Never while the boss stands in it: it only flies on once the boss is off it (caught, or
            // gone off by itself).
            if (Time.time >= shadowMovesAt && !inShadow) MoveShadow();

            UseSmokeBomb();
            chased.Seen = CanSee();
        }

        // In the shadow (free, and the helicopter not moving) the boss climbs; off it the climb slips
        // back slowly. True while it stands in the shadow.

        private bool Climb()
        {

            bool inShadow = chased.IsRunning && !shadow.Gliding && SpawnerPlayerLocator.FlatDistance(chased.Position, shadow.Position) <= climbRadius;
            climbed = inShadow ? climbed + Time.deltaTime / climbSeconds : Mathf.Max(0f, climbed - Time.deltaTime / climbDrainSeconds);
            shadow.ShowClimb(climbed);
            return inShadow;
        }


        // The helicopter flies over somewhere new, clear of the players, and the climb starts over.
        private void MoveShadow()
        {
            Vector3 spot = SpotAwayFromPlayers(shadowClearOfPlayers, shadow.Position);
            shadow.GlideTo(spot);
            climbed = 0f;
            shadowMovesAt = Time.time + shadowMovesEvery;
            Debug.Log($"[BossChase] The helicopter flies over to ({spot.x:0.0}, {spot.z:0.0}) at {Time.time - chaseStartedAt:0.0}s", this);
        }

        // Whether the boss can be seen, as in the vault: never inside its smoke, always near the
        // shadow or in handcuffs, and sneaking only with a player close.
        private bool CanSee()
        {
            Vector3 at = chased.Position;
            foreach (VaultSmoke smoke in smokes)
            {
                if (smoke.Covers(at)) return false;
            }

            if (chased.IsCuffed || !chased.Sneaking) return true;
            if (SpawnerPlayerLocator.FlatDistance(at, shadow.Position) <= alwaysSeenNear) return true;

            return players.TryGetNearest(at, out _, out float nearest) && nearest <= sneakSeenWithin;
        }

        // The smoke bomb, when a player comes close while it walks.
        private void UseSmokeBomb()
        {
            if (!chased.IsRunning || Time.time < nextSmokeAt) return;
            if (!players.TryGetNearest(chased.Position, out _, out float nearest) || nearest > smokeWhenPlayerWithin) return;

            nextSmokeAt = Time.time + Random.Range(smokeEvery.x, Mathf.Max(smokeEvery.x, smokeEvery.y));
            smokes.Add(VaultSmoke.Throw(transform, chased.Position, smokeRadius, smokeSeconds, SmokeOrder));
            chased.Sneak();
            chased.Moments.RaiseSmokeBurst();
            Debug.Log("[BossChase] The boss throws a smoke bomb", this);
        }

        // Of random spots the boss can walk right onto (not on avoid), the first at least clear of every
        // player, else the one furthest from them.

        private Vector3 SpotAwayFromPlayers(float clear, Vector3 avoid)
        {
            Vector3 best = Middle();
            float bestRoom = float.MinValue;
            for (int i = 0; i < 40; i++)
            {
                Vector3 spot = chased.RandomSpot();

                if (SpawnerPlayerLocator.FlatDistance(spot, avoid) < clear * 0.5f) continue;

                float room = players.TryGetNearest(spot, out _, out float nearest) ? nearest : float.MaxValue;
                if (room >= clear) return spot;
                if (room <= bestRoom) continue;
                bestRoom = room;
                best = spot;
            }

            return best;
        }

        // A spot along the floor's edge (edgeInset in) clear of the players, else the furthest from them.
        private Vector3 EdgeAwayFromPlayers()
        {
            Vector3 best = Middle();
            float bestRoom = float.MinValue;
            for (int i = 0; i < 40; i++)
            {
                Vector3 spot = chased.OnFloor(RandomEdgePoint());
                float room = players.TryGetNearest(spot, out _, out float nearest) ? nearest : float.MaxValue;
                if (room >= shadowClearOfPlayers) return spot;
                if (room <= bestRoom) continue;
                bestRoom = room;
                best = spot;
            }

            return best;
        }

        private Vector3 RandomEdgePoint()
        {
            float minX = areaMin.x + edgeInset;
            float maxX = areaMax.x - edgeInset;
            float minZ = areaMin.y + edgeInset;
            float maxZ = areaMax.y - edgeInset;
            switch (Random.Range(0, 4))
            {
                case 0: return new Vector3(minX, 0f, Random.Range(minZ, maxZ));
                case 1: return new Vector3(maxX, 0f, Random.Range(minZ, maxZ));
                case 2: return new Vector3(Random.Range(minX, maxX), 0f, minZ);
                default: return new Vector3(Random.Range(minX, maxX), 0f, maxZ);
            }
        }

        // The boss climbed aboard: it goes up in a puff of smoke and the helicopter flies off.
        private IEnumerator PlayClimbedAway()
        {
            smokes.Add(VaultSmoke.Throw(transform, chased.Position, smokeRadius * 0.7f, 1.2f, SmokeOrder));
            chased.Finish();
            chased.gameObject.SetActive(false);
            shadow.FlyAway();
            BossRunningOff?.Invoke();
            Debug.Log($"[BossChase] The boss climbs aboard the helicopter at {Time.time - chaseStartedAt:0.0}s: Bad End, {touches}/{touchesToCatch} touches, cuffs broke {breakFrees} times", this);
            yield return Until(Time.time + Mathf.Min(mostRunOffSeconds, 1.5f));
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

        // Whether the boss was handed over at the police car (the Good End); false while the chase runs
        // or once it got away.
        public bool Caught => delivered;

        // The clock stops, the boss is caught in a scuffle and everyone earns the Good End's reward,
        // then a pause before the Good End (BossFinale).
        private IEnumerator PlayCaught()
        {
            if (timer != null) timer.Stop();
            chased.Finish();
            CatchBrawl.Play(chased.transform.position, catchBrawl, transform);
            BossCaught?.Invoke();
            PayEveryone(goodEndReward);
            Debug.Log($"[BossChase] The boss is caught at {Time.time - chaseStartedAt:0.0}s: Good End, everyone +{goodEndReward}$, cuffs broke {breakFrees} times", this);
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
            StopEscort();
            if (wallFeathers != null) Destroy(wallFeathers.gameObject);
            wallFeathers = null;
            foreach (BossFeatherShower shower in GetComponentsInChildren<BossFeatherShower>()) Destroy(shower.gameObject);
            foreach (SpriteFadeOut cloud in GetComponentsInChildren<SpriteFadeOut>()) Destroy(cloud.gameObject);
            foreach (VaultSmoke smoke in smokes)
            {
                if (smoke != null) Destroy(smoke.gameObject);
            }

            smokes.Clear();
            if (shadow != null) Destroy(shadow.gameObject);
            shadow = null;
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

        // A touch before the last pays and sends the boss away in smoke to the edge; the last (and any
        // after the cuffs broke) cuffs it.
        private void OnTouched(BossController touched, UWBPlayerController player)
        {
            if (Caught || escort != null) return;

            BossCatch?.Invoke(player);
            if (touches < touchesToCatch) touches++;
            if (timer != null) timer.SetHeading(Heading());
            if (board != null) board.SetCaught(Mathf.Min(touches, touchesToCatch));
            if (touches >= touchesToCatch)
            {
                StartEscort(player);
                return;
            }

            chased.Sneak();
            chased.VanishThenArrive(false, EdgeAwayFromPlayers);
            BossVanished?.Invoke();
            Debug.Log($"[BossChase] Touch {touches}/{touchesToCatch} at {Time.time - chaseStartedAt:0.0}s", this);
            Pay(player, catchReward);
        }

        private void StartEscort(UWBPlayerController player)
        {
            escort = BossEscort.Begin(transform, escortSettings, chased, player);
            escort.Delivered += OnDelivered;
            escort.BrokeFree += OnBrokeFree;
            BossCuffed?.Invoke();
            Debug.Log($"[BossChase] Player {player.PlayerId} cuffs the boss at {Time.time - chaseStartedAt:0.0}s", this);
        }

        private void StopEscort()
        {
            if (escort == null) return;

            escort.Delivered -= OnDelivered;
            escort.BrokeFree -= OnBrokeFree;
            Destroy(escort.gameObject);
            escort = null;
        }

        // Handed over: the leader is paid and the boss is caught (the Good End plays from Run).
        private void OnDelivered(UWBPlayerController leader)
        {
            delivered = true;
            Pay(leader, catchReward);
        }

        // Out of the cuffs, it vanishes to a spot away from the players; the next touch cuffs it again.
        private void OnBrokeFree()
        {
            breakFrees++;
            StopEscort();
            chased.Sneak();
            chased.VanishThenArrive(false, () => SpotAwayFromPlayers(shadowClearOfPlayers, shadow.Position));
            BossBrokeFree?.Invoke();
        }

        private void Pay(UWBPlayerController player, int amount)
        {
            PlayerScoreTag tag = TagOf(player);
            if (tag == null || amount <= 0) return;

            tag.SetScore(tag.Score + amount);
            FloorDamage.Play(player.transform.position, $"+{amount}$", gainColor, damageFont, damageMaterial, transform);
            Debug.Log($"[BossChase] Player {player.PlayerId}: +{amount}$ (total {tag.Score}$)", this);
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
