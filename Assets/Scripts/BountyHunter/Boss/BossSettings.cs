using System;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // How the boss moves and acts, tuned in BossChase's Inspector. Distances are metres on the floor,
    // frame numbers count from 0 in the move's sheet (15 a second).
    [Serializable]
    public sealed class BossSettings
    {
        [Header("Look")]
        // Pixels of the sheets per metre on the floor: 340 makes the boss about 1 m tall.
        [SerializeField, Min(1f)] private float pixelsPerUnit = 340f;
        // Over the passers-by (8, and 9 while their pictures cross-fade), so one never hides it.
        [SerializeField] private int bodySortingOrder = 10;

        [Header("Running away")]
        [SerializeField, Min(0.1f)] private float runSpeed = 1.2f;
        // How far one frame of the walk carries it (metres). The walk plays as fast as it moves, so
        // the feet keep up with the floor; at 0.06 a run of 1.2 m/s plays the walk at 20 frames a
        // second instead of its own 15.
        [SerializeField, Min(0.005f)] private float metresPerWalkFrame = 0.06f;
        // Sways this far either side of its way at full run (less when slower), once every wobbleSeconds.
        [SerializeField, Min(0f)] private float wobble = 0.1f;
        [SerializeField, Min(0.1f)] private float wobbleSeconds = 1.4f;
        // Runs from every player closer than this; with none that close it strolls about.
        [SerializeField, Min(0.5f)] private float fleeRadius = 3.2f;
        // Starts turning away from an edge this far from it, so it does not run into a corner.
        [SerializeField, Min(0f)] private float edgeMargin = 0.9f;
        // Like a thief: running in the open it picks a way out and sticks to it this long (unless a
        // player or the edge is right ahead), so it breaks away instead of running in circles; it
        // gets up to speed at this rate; and it only calms down once no player has been within
        // fleeRadius for calmSeconds.
        [SerializeField, Min(0f)] private float commitSeconds = 1f;
        [SerializeField, Min(0.1f)] private float acceleration = 2.5f;
        [SerializeField, Min(0f)] private float calmSeconds = 1.2f;
        // It never goes into a corner of the floor: each corner is rounded off this far (metres).
        [SerializeField, Min(0f)] private float cornerSize = 1.6f;

        // Steers round passers-by closer than passerClearance and never comes nearer than passerGap.
        [SerializeField, Min(0f)] private float passerClearance = 1.1f;
        [SerializeField, Min(0f)] private float passerGap = 0.6f;

        [Header("Being touched")]
        // Not while it is in its smoke, nor for exitGraceSeconds after it steps out of it, a fair head start.
        [SerializeField, Min(0.1f)] private float touchRadius = 0.6f;
        [SerializeField, Min(0f)] private float exitGraceSeconds = 1f;
        // Running, it never steps closer than this to a player ahead.
        [SerializeField, Min(0f)] private float routeClearance = 0.9f;

        [Header("Shoot")]
        // Only the real boss shoots: first a time in this range after it comes out of its smoke (so it
        // does not give itself away at once), then this often.
        [SerializeField] private Vector2 firstShotSeconds = new Vector2(3f, 5f);
        [SerializeField, Min(0f)] private float shootEverySeconds = 7f;
        // Two players this close together get the first of the water.
        [SerializeField, Min(0.1f)] private float huddleRadius = 2f;
        // The stretch of Shoot from the gun already raised to the end of its first shot (the video
        // fires three times), and the stretch played after it to lower the gun. As the water leaves the
        // gun (releaseFrame) it comes down in rainCircles circles this wide (radius) at random spots,
        // landing rainWarningSeconds after they show.
        [SerializeField] private Vector2Int firingFrames = new Vector2Int(8, 25);
        // The water comes down from the moment this frame shows (the water leaving the gun).
        [SerializeField, Min(0)] private int releaseFrame = 17;
        [SerializeField] private Vector2Int lowerGunFrames = new Vector2Int(55, 64);
        [SerializeField, Min(1)] private int rainCircles = 7;
        [SerializeField, Min(0.1f)] private float rainRadius = 0.7f;
        [SerializeField, Min(0.1f)] private float rainWarningSeconds = 1.6f;
        [SerializeField] private Color rainColor = new Color(0.25f, 0.7f, 1f, 0.45f);
        [SerializeField] private BossWaterArt water = new BossWaterArt();

        [Header("Smoke bomb")]
        // The stretch of SmokeBomb played. It throws the bomb down and the cloud covers it; the cloud
        // sits there until vanishAtFrame, when the cloud is left fading where it was
        // (originCloudFrames) and, once it is gone, the boss and its copies come out over the floor.
        // There a cloud picks up from arriveFromFrame (already puffed up) and billows a while before
        // it clears to show them (the cloud frames up to 66, then coming out of it). They cannot be
        // touched all the while.
        [SerializeField] private Vector2Int smokeFrames = new Vector2Int(20, 76);
        [SerializeField, Min(0)] private int vanishAtFrame = 40;
        [SerializeField, Min(0)] private int arriveFromFrame = 54;
        // From steppedOutFrame (the boss coming out of the cloud) a copy of the cloud alone
        // (lingeringCloudFrame) stays over it and fades over lingeringCloudFadeSeconds.
        [SerializeField, Min(0)] private int steppedOutFrame = 66;
        [SerializeField, Min(0)] private int lingeringCloudFrame = 55;
        [SerializeField, Min(0.05f)] private float lingeringCloudFadeSeconds = 0.9f;
        // Where the smoke bomb starts when a touch sets it off (the bomb going down).
        [SerializeField, Min(0)] private int warpFromFrame = 34;
        // The cloud left where it vanished billows through these frames (cloud only), then fades this
        // fast; only once it is gone does the new cloud puff up where the boss comes out.
        [SerializeField] private Vector2Int originCloudFrames = new Vector2Int(40, 52);
        [SerializeField, Min(0.05f)] private float originCloudFadeSeconds = 0.25f;

        [Header("Disguise")]
        // In the vault only (VaultBoss).
        // The give-away: its top hat stays on, this wide, and it flickers in this colour now and then.
        [SerializeField] private Sprite hat;
        [SerializeField, Min(0.05f)] private float hatWidth = 0.32f;
        [SerializeField, Min(0.2f)] private float shimmerEverySeconds = 2.2f;
        [SerializeField] private Color shimmerColor = new Color(0.55f, 0.75f, 1f, 1f);

        public float PixelsPerUnit => pixelsPerUnit;
        public int SortingOrder => bodySortingOrder;
        public float RunSpeed => runSpeed;
        public float MetresPerWalkFrame => metresPerWalkFrame;
        public float Wobble => wobble;
        public float WobbleSeconds => wobbleSeconds;
        public float FleeRadius => fleeRadius;
        public float EdgeMargin => edgeMargin;
        public float CommitSeconds => commitSeconds;
        public float Acceleration => acceleration;
        public float CalmSeconds => calmSeconds;
        public float CornerSize => cornerSize;
        public float TouchRadius => touchRadius;
        public float HuddleRadius => huddleRadius;
        public Vector2 FirstShotSeconds => firstShotSeconds;
        public float ShootEverySeconds => shootEverySeconds;
        public float RouteClearance => routeClearance;
        public float ExitGraceSeconds => exitGraceSeconds;
        public Vector2Int FiringFrames => firingFrames;
        public int ReleaseFrame => releaseFrame;
        public Vector2Int LowerGunFrames => lowerGunFrames;
        public int RainCircles => rainCircles;
        public float RainRadius => rainRadius;
        public float RainWarningSeconds => rainWarningSeconds;
        public Color RainColor => rainColor;
        public BossWaterArt Water => water;
        public Vector2Int SmokeFrames => smokeFrames;
        public int VanishAtFrame => vanishAtFrame;
        public int ArriveFrame => arriveFromFrame;
        public int SteppedOutFrame => steppedOutFrame;
        public int LingeringCloudFrame => lingeringCloudFrame;
        public float LingeringCloudFadeSeconds => lingeringCloudFadeSeconds;
        public int WarpFromFrame => warpFromFrame;
        public Vector2Int OriginCloudFrames => originCloudFrames;
        public float OriginCloudFadeSeconds => originCloudFadeSeconds;
        public float PasserClearance => passerClearance;
        public float PasserGap => passerGap;
        public Sprite Hat => hat;
        public float HatWidth => hatWidth;
        public float ShimmerEverySeconds => shimmerEverySeconds;
        public Color ShimmerColor => shimmerColor;
    }
}
