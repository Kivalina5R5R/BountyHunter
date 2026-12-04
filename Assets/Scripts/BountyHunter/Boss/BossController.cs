using System;
using System.Collections.Generic;
using Fortal.Players;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BountyHunter.Thieves
{
    // The Most Wanted boss on the floor (boss phase 2). It keeps one action going at a time (each in
    // its own class, moving the boss through BossBody): it arrives in a cloud of smoke (BossSmokeBomb),
    // then runs about (BossRun) or, given a spot to head for (HeadFor), makes for it (BossClimb); with a
    // water gun it stands and shoots now and then (BossShooting: the first time after
    // firstShotSeconds, then every shootEverySeconds; with ShootsAtHuddlesOnly only while two players
    // stand within huddleRadius). Cuffed, it trails behind a player (BossLed) until freed.
    // Whether it can be seen is its owner's call (Seen); it fades in and out while it walks or shoots.

    // It can be touched while it runs or shoots, not in its smoke nor for exitGraceSeconds after
    // stepping out of it, so nobody gains by waiting where it comes out. Touched says who; whoever
    // made it decides what that means (BossChase).
    // Its pictures lie flat on the floor like the thieves'.
    public sealed class BossController : MonoBehaviour
    {
        private const float FadeSeconds = 0.15f;


        private readonly List<UWBPlayerController> nearPlayers = new List<UWBPlayerController>();
        private readonly BossMoments moments = new BossMoments();

        private BossBody body;
        private BossRun run;
        // Null for a copy.
        private BossShooting shooting;
        private BossSmokeBomb smokeBomb;
        private BossRunOff runOff;
        private BossLed led;
        // Made for a spot when given one (HeadFor); else it runs about.
        private BossClimb climb;
        private float shown = 1f;

        // What it is doing now; null while it stands still (before its entrance, after the chase).
        private IBossAction doing;
        private float shootAt;
        private float catchableAt;

        // A player touched it.
        public event Action<BossController, UWBPlayerController> Touched;
        // A player was hit by its water.
        public event Action<UWBPlayerController> Shot;

        // Its moves' moments, for its sounds.
        public BossMoments Moments => moments;

        // Gone off the floor after RunOff.
        public bool HasLeft { get; private set; }

        // Out of its smoke and running about (or making for its spot).
        public bool IsRunning => doing != null && (doing == climb || doing == run);

        // Led in handcuffs now.
        public bool IsCuffed => doing == led;

        // Sneaking (after a catch or its smoke bomb) while it makes for its spot.
        public bool Sneaking => climb != null && climb.Sneaking;

        // Whether the players can see it (its owner decides each frame).
        public bool Seen { get; set; } = true;

        // Shoots only while two players huddle together.
        public bool ShootsAtHuddlesOnly { get; set; }


        public Vector3 Position => body.Position;

        // A random spot it can walk right onto: edgeMargin in from the edges (its head on the floor)
        // and out of the corners.
        public Vector3 RandomSpot() => body.RandomSpot();

        // The spot nearest to this one where it can stand (its head on the floor, out of the corners).

        public Vector3 OnFloor(Vector3 spot) => body.KeepOnFloor(spot);

        // Its picture (off while it is out of sight, between clouds).
        public SpriteRenderer Picture => body.Animator.Body;

        // Makes a body standing at position, still and out of sight until ArriveAt. Without shoot (null)
        // it never shoots: a copy. others are the walkers it keeps clear of; it runs at runShare of
        // the boss's speed.
        public static BossController Create(string name, Vector3 position, Transform parent, BossSettings settings, BossMove walk, BossMove shoot, BossMove smoke,
            SpawnerPlayerLocator players, IFloorWalkers others, Vector2 areaMin, Vector2 areaMax, float runShare = 1f)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            var bodyObject = new GameObject("Body");
            bodyObject.transform.SetParent(root.transform, false);
            bodyObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var bodyPicture = bodyObject.AddComponent<SpriteRenderer>();
            bodyPicture.sortingOrder = settings.SortingOrder;
            CharacterShadow.Add(bodyPicture);

            var boss = root.AddComponent<BossController>();
            var animator = bodyObject.AddComponent<BossAnimator>();
            var body = new BossBody(root.transform, animator, BossDisguise.Create(root.transform), settings, walk, players, others, areaMin, areaMax);
            boss.body = body;
            boss.run = new BossRun(body, runShare);
            if (shoot != null && !shoot.IsEmpty) boss.shooting = new BossShooting(body, shoot, player => boss.Shot?.Invoke(player), boss.moments);
            boss.smokeBomb = new BossSmokeBomb(body, smoke, boss.moments);
            boss.runOff = new BossRunOff(body);
            boss.led = new BossLed(body);

            body.Position = position;
            boss.Stand();
            animator.Body.enabled = false;
            return boss;
        }

        // Appears at position the way it comes out of a smoke bomb (a cloud puffs up, it shows in it
        // and steps out), then runs about.
        public void ArriveAt(Vector3 position)
        {
            if (smokeBomb.IsEmpty)
            {
                body.Position = position;
                body.Animator.Body.enabled = true;
                StartRunning();
                return;
            }

            smokeBomb.ArriveAt(position);
            doing = smokeBomb;
        }

        // Vanishes in a smoke bomb, the whole throw when thrown, else at once as it bursts (a touch).
        // Once its cloud has cleared, pickSpot says where it comes out.
        public void VanishThenArrive(bool thrown, Func<Vector3> pickSpot)
        {
            doing?.Stop();
            if (smokeBomb.IsEmpty)
            {
                ArriveAt(pickSpot());
                return;
            }

            smokeBomb.Throw(thrown, pickSpot);
            doing = smokeBomb;
        }

        // From now on it makes for target (asked for every frame) at approachSpeed, or sneakSpeed
        // after Sneak, rather than running about.
        public void HeadFor(Func<Vector3> target, float approachSpeed, float sneakSpeed)
        {
            climb = new BossClimb(body, target, approachSpeed, sneakSpeed);
        }

        // From now on it sneaks to its spot.
        public void Sneak()
        {
            climb?.Sneak();
        }

        // Handcuffed: it trails leash metres behind leader until freed (VanishThenArrive) or stopped.
        public void Cuff(Transform leader, float leash)
        {
            doing?.Stop();
            led.Begin(leader, leash);
            doing = led;
        }

        // Gone for good in a puff of smoke where it is.

        public void PuffAway()
        {
            doing?.Stop();
            doing = null;
            smokeBomb.LeaveCloud();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        // Runs off the floor (nobody caught it in time); HasLeft once it is out of sight.
        public void RunOff()
        {
            doing?.Stop();
            runOff.Begin();
            doing = runOff;
            Debug.Log("[BossController] Nobody caught it: it runs off the floor", this);
        }

        // Stops it where it is for good (the chase is over).
        public void Finish()
        {
            doing?.Stop();
            Stand();
        }

        // Shoots now, for trying it out (BossChase's number key); only while it runs about.
        public bool TryShoot()
        {
            if (!IsRunning || shooting == null) return false;

            Shoot();
            return true;
        }

        private void Update()
        {
            ShowSeen();
            if (doing == null) return;

            // Credit a player who already reached it before this frame's movement.
            if (CheckTouches()) return;

            if (!doing.Tick())
            {
                if (doing == runOff)
                {
                    doing = null;
                    HasLeft = true;
                    return;
                }

                bool arrived = doing == smokeBomb;
                StartRunning();
                if (arrived)
                {
                    catchableAt = Time.time + body.Settings.ExitGraceSeconds;
                    Vector2 first = body.Settings.FirstShotSeconds;
                    shootAt = Time.time + Random.Range(first.x, Mathf.Max(first.x, first.y));
                }
            }

            if (CheckTouches()) return;
            if (IsRunning && shooting != null && Time.time >= shootAt && (!ShootsAtHuddlesOnly || shooting.SeesHuddle())) Shoot();

        }

        private void OnDestroy()
        {
            doing?.Stop();
        }

        // Standing still on its first walk picture, doing nothing.
        private void Stand()
        {
            doing = null;
            body.Animator.Body.enabled = true;
            body.Animator.Play(body.Walk.Frames, body.Walk.FramesPerSecond, Vector2Int.zero, false);
        }

        private void StartRunning()
        {
            if (climb != null)
            {
                climb.Begin();
                doing = climb;
                return;
            }

            run.Begin();
            doing = run;
        }

        // Fades out while unseen as it walks or shoots; in anything else (its smoke, cuffs) it shows.
        private void ShowSeen()
        {
            bool walking = IsRunning || (doing != null && doing == shooting);
            if (!walking)
            {
                if (shown >= 1f) return;
                shown = 1f;
                body.SetAlpha(1f);
                return;
            }

            shown = Mathf.MoveTowards(shown, Seen ? 1f : 0f, Time.deltaTime / FadeSeconds);
            body.SetAlpha(shown);
        }


        private void Shoot()
        {
            shootAt = Time.time + body.Settings.ShootEverySeconds;
            shooting.Begin();
            doing = shooting;
            Debug.Log("[BossController] The real one shoots", this);
        }

        // A player within touchRadius, the nearest one if there are several.
        private bool CheckTouches()
        {
            if (!doing.Touchable || Time.time < catchableAt) return false;

            body.Players.GetPlayersWithin(body.Position, body.Settings.TouchRadius, nearPlayers);
            if (nearPlayers.Count == 0) return false;

            body.Players.TryGetNearestPlayer(body.Position, out UWBPlayerController player);
            Touched?.Invoke(this, player);
            return true;
        }
    }
}
