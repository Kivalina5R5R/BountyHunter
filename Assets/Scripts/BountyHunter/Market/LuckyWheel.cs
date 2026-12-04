using System;
using System.Collections;
using System.Collections.Generic;
using Fortal.Displays;
using Fortal.Players;
using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BountyHunter.Thieves
{
    // What the lucky wheel can land on.
    public enum LuckyWheelResult
    {
        // extraSpots more hiding spots spring up for extraSpotSeconds, sparkling so they stand out
        // (ExtraSpotMark), then shrink away (good for the thieves).
        MoreHiding,
        // Every player on the floor gets a stun gun.
        StunGunsForAll,
        // The police cars drive from the left and right ends to the bottom and top (or back).
        MoveCars
    }

    // The market's lucky wheel (stage 3): a mystery box lies in the middle of the floor (the market's
    // hiding spots keep off it: MapSwitcher's Keep Clear).
    // A player who stands on it for holdSeconds sets it off: it goes from the floor in a burst of
    // stars and a wheel spins big on the wall instead, stopping on one result picked by weights
    // (LuckyWheelSpin), which then happens on the floor. Hiding spots creeping away with a thief
    // inside steer round its spot all stage, even while it is away. cooldownSeconds after the spin
    // it springs up again in the same spot. Gone when the floor is cleared.
    public sealed class LuckyWheel : MonoBehaviour
    {
        [SerializeField] private BountyRounds rounds;
        [SerializeField] private UWBPlayerSpawner players;
        // The thieves and their hiding spots, and what lays the hiding spots out.
        [SerializeField] private ThiefSpawner thieves;
        [SerializeField] private BushScatter hidingSpots;
        [SerializeField] private StunGuns stunGuns;
        [SerializeField] private PoliceCuffs cuffs;
        [SerializeField] private int stage = 3;
        // Where the box lies (x and world z).
        [SerializeField] private Vector2 spot = Vector2.zero;
        // The game wall's area the spin fills.
        [SerializeField] private RectTransform wall;

        [Header("Spinning")]
        [SerializeField, Min(0.1f)] private float radius = 0.6f;
        [SerializeField, Min(0.1f)] private float holdSeconds = 1.5f;
        [SerializeField, Min(0f)] private float cooldownSeconds = 20f;
        [SerializeField, Min(0.5f)] private float spinSeconds = 2.5f;
        // How likely each result is, in LuckyWheelResult order.
        [SerializeField] private float[] weights = { 1f, 1f, 1f };
        // Which segment of the wheel picture each result is on (0 centred at the top, then clockwise),
        // in LuckyWheelResult order: the cars at the top, then the stun gun and the extra hiding spots.
        [SerializeField] private int[] segments = { 2, 1, 0 };

        [Header("Results")]
        [SerializeField, Min(1)] private int extraSpots = 2;
        [SerializeField, Min(1f)] private float extraSpotSeconds = 20f;

        [Header("Look")]
        // The wheel with its result icons on its segments (Tools/MarketArt), the pointer over it while
        // it spins on the wall, and each result's icon in LuckyWheelResult order, popped up as it lands.
        [SerializeField] private Sprite wheel;
        [SerializeField] private Sprite pointer;
        [SerializeField] private Sprite[] resultIcons = new Sprite[0];
        // Each result's segment colour, in LuckyWheelResult order, for the glow as it lands.
        [SerializeField] private Color[] resultColours =
        {
            new Color(0.76f, 0.7f, 0.29f, 1f),
            new Color(0.97f, 0.37f, 0.45f, 1f),
            new Color(0.35f, 0.92f, 0.7f, 1f),
        };
        // What each result is, shown under its icon as the wheel lands, in LuckyWheelResult order:
        // its title and a line saying what it does.
        [SerializeField] private string[] resultTitles =
        {
            "MORE HIDING SPOTS",
            "STUN GUNS FOR ALL",
            "POLICE CARS MOVE",
        };
        [SerializeField] private string[] resultLines =
        {
            "Extra hiding boxes pop up for a while",
            "Every player gets a stun gun",
            "The police cars drive to new spots",
        };
        // The same in Thai, shown while the game is in Thai (GameLanguage).
        [SerializeField] private string[] thaiResultTitles =
        {
            "เพิ่มที่ซ่อน",
            "ปืนช็อตไฟฟ้าทุกคน",
            "รถตำรวจย้ายที่",
        };
        [SerializeField] private string[] thaiResultLines =
        {
            "มีกล่องซ่อนตัวโผล่เพิ่มมาชั่วคราว",
            "ผู้เล่นทุกคนได้ปืนช็อตไฟฟ้า",
            "รถตำรวจขับไปจอดที่จุดใหม่",
        };
        // Lettered like the wall's other words: the font and its outlined material (thaiFont in Thai),
        // on this banner.
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Material fontMaterial;
        [SerializeField] private Font thaiFont;
        [SerializeField] private Sprite captionBack;
        // What lies on the floor: the mystery box (the wheel when empty), drawn as it is, about as big
        // as a thief (they stand about 0.66 m) and still inside the ring that fills as a player stands on it.
        [SerializeField] private Sprite mysteryBox;
        // The light behind the box, lit for as long as it lies there.
        [SerializeField] private Sprite boxGlow;
        [SerializeField, Min(0.2f)] private float wheelWidth = 0.66f;
        // The stars twinkling round it while it waits, and the ring filling round it as a player
        // stands on it: the players' own select ring, drawn with the radial fill material.
        [SerializeField] private Sprite[] sparkles = new Sprite[0];
        [SerializeField] private Sprite selectRing;
        [SerializeField] private Material radialFill;
        [SerializeField] private Color selectRingTint = Color.white;

        private static readonly int ResultCount = Enum.GetValues(typeof(LuckyWheelResult)).Length;

        private readonly List<Coroutine> extraSpotTimers = new List<Coroutine>();
        private readonly List<ExtraSpotMark> extraSpotMarks = new List<ExtraSpotMark>();
        private FloorSwitch waiting;
        private Coroutine comingBack;
        private float spunAt = float.MinValue;

        // How far the box and its ring reach from its centre.
        private float Reach => Mathf.Max(radius, wheelWidth * 0.5f);

        private Vector3 Spot => new Vector3(spot.x, 0f, spot.y);

        // The mystery box on the floor now; null while it is away.
        public FloorSwitch Box => waiting;

        // The wheel turning on the wall, and how far through its spin it is (0 to 1).
        public float SpinProgress => Mathf.Clamp01((Time.time - spunAt) / spinSeconds);
        public bool IsSpinning => wall != null && comingBack != null && SpinProgress < 1f;

        // A player set the wheel spinning and it landed on this.
        public event Action<UWBPlayerController, LuckyWheelResult> Landed;

        private void OnEnable()
        {
            if (rounds == null) return;
            rounds.StageStarted += OnStageStarted;
            rounds.FloorCleared += Clear;
        }

        private void OnDisable()
        {
            if (rounds != null)
            {
                rounds.StageStarted -= OnStageStarted;
                rounds.FloorCleared -= Clear;
            }

            Clear();
        }

        private void OnStageStarted(int started)
        {
            Clear();
            if (started != stage) return;

            // The box always comes back to the same spot, so the hiding spots keep off it all stage.
            KeepBushesOff();
            PutBoxDown();
        }

        private void PutBoxDown()
        {
            Sprite onFloor = mysteryBox != null ? mysteryBox : wheel;
            waiting = FloorSwitch.Create(transform, "Lucky Wheel", Spot, onFloor, wheelWidth, null, selectRing, radialFill, selectRingTint, radius,
                holdSeconds, 0f, players, sparkles);
            waiting.UseGlow(boxGlow);
            waiting.Triggered += OnTriggered;
        }

        private void OnTriggered(FloorSwitch tripped, UWBPlayerController player)
        {
            tripped.Triggered -= OnTriggered;
            tripped.Vanish();
            waiting = null;
            spunAt = Time.time;

            var result = (LuckyWheelResult)PickResult();
            int index = (int)result;
            Sprite icon = resultIcons != null && index < resultIcons.Length ? resultIcons[index] : null;
            Color colour = resultColours != null && index < resultColours.Length ? resultColours[index] : Color.white;
            Debug.Log($"[LuckyWheel] Player {(player != null ? player.PlayerId : 0)} spins the wheel: {result}", this);
            int segment = segments != null && index < segments.Length ? segments[index] : index;
            var words = new LuckyWheelWords(WordsAt(resultTitles, index, result.ToString()), WordsAt(resultLines, index, ""),
                WordsAt(thaiResultTitles, index, ""), WordsAt(thaiResultLines, index, ""));
            if (wall != null)
            {
                LuckyWheelSpin.Play(wall, wheel, pointer, icon, segment, ResultCount, spinSeconds, colour, words, captionBack, font, fontMaterial, thaiFont,
                    () => Apply(result, player));
            }
            else
            {
                // Without a wall to spin on, it lands at once.
                Apply(result, player);
            }
            comingBack = StartCoroutine(BringBoxBack());
        }

        private static string WordsAt(string[] list, int index, string otherwise)
        {
            return list != null && index < list.Length ? list[index] : otherwise;
        }

        private void Apply(LuckyWheelResult result, UWBPlayerController player)
        {
            switch (result)
            {
                case LuckyWheelResult.MoreHiding:
                    AddHidingSpots();
                    break;
                case LuckyWheelResult.StunGunsForAll:
                    ArmEveryone();
                    break;
                case LuckyWheelResult.MoveCars:
                    if (cuffs != null) cuffs.MoveCars();
                    break;
            }

            Debug.Log($"[LuckyWheel] The wheel lands on {result}", this);
            Landed?.Invoke(player, result);
        }

        // More hiding spots spring up, keeping off the box and the cars, and go again after a while.
        private void AddHidingSpots()
        {
            if (hidingSpots == null) return;

            IReadOnlyList<ScatteredBush> added = hidingSpots.AddMore(extraSpots);
            var marks = new List<ExtraSpotMark>();
            foreach (ScatteredBush bush in added)
            {
                if (bush.Transform == null) continue;

                ExtraSpotMark mark = ExtraSpotMark.Create(transform, bush.Transform, bush.Reach * 1.5f, sparkles);
                marks.Add(mark);
                extraSpotMarks.Add(mark);
                if (!bush.Transform.TryGetComponent(out BushWalker walker)) continue;

                walker.KeepClearOf(Spot, Reach);
                if (cuffs != null) cuffs.KeepClearOfCars(walker);
            }

            Debug.Log($"[LuckyWheel] {added.Count} of {extraSpots} more hiding spots for {extraSpotSeconds}s", this);
            extraSpotTimers.Add(StartCoroutine(TakeAwayLater(added, marks)));
        }

        private IEnumerator TakeAwayLater(IReadOnlyList<ScatteredBush> added, List<ExtraSpotMark> marks)
        {
            yield return new WaitForSeconds(extraSpotSeconds);
            foreach (ExtraSpotMark mark in marks)
            {
                if (mark != null) mark.Finish();
                extraSpotMarks.Remove(mark);
            }

            foreach (ScatteredBush bush in added)
            {
                if (bush.Transform != null) hidingSpots.Remove(bush.Transform);
            }
        }

        private void ArmEveryone()
        {
            if (stunGuns == null || players == null) return;

            foreach (UWBPlayerController player in players.SpawnedPlayers)
            {
                if (player != null && player.isActiveAndEnabled) stunGuns.Arm(player);
            }
        }

        private IEnumerator BringBoxBack()
        {
            yield return new WaitForSeconds(spinSeconds + cooldownSeconds);
            comingBack = null;
            PutBoxDown();
            Debug.Log("[LuckyWheel] The mystery box is back", this);
        }

        // A result index by the weights (all alike when none are set).
        private int PickResult()
        {
            float total = 0f;
            for (int i = 0; i < ResultCount; i++) total += Weight(i);
            if (total <= 0f) return Random.Range(0, ResultCount);

            float roll = Random.value * total;
            for (int i = 0; i < ResultCount; i++)
            {
                roll -= Weight(i);
                if (roll < 0f) return i;
            }

            return ResultCount - 1;
        }

        private float Weight(int index)
        {
            return weights != null && index < weights.Length ? Mathf.Max(0f, weights[index]) : 1f;
        }

        // Everything the wheel set going stops; the floor is being cleared or another stage starts.
        // Extra hiding spots still up go with the next layout, and so does what the hiding spots keep
        // clear of (each stage lays new ones; the cars' spots must not be forgotten here either).
        private void Clear()
        {
            if (comingBack != null) StopCoroutine(comingBack);
            comingBack = null;
            foreach (Coroutine timer in extraSpotTimers)
            {
                if (timer != null) StopCoroutine(timer);
            }

            extraSpotTimers.Clear();
            foreach (ExtraSpotMark mark in extraSpotMarks)
            {
                if (mark != null) Destroy(mark.gameObject);
            }

            extraSpotMarks.Clear();
            if (waiting != null)
            {
                waiting.Triggered -= OnTriggered;
                Destroy(waiting.gameObject);
            }

            waiting = null;
            if (wall == null) return;

            foreach (LuckyWheelSpin spin in wall.GetComponentsInChildren<LuckyWheelSpin>()) Destroy(spin.gameObject);
        }

        // The hiding spots that creep about steer round the box and its ring.
        private void KeepBushesOff()
        {
            if (thieves == null) return;

            foreach (HidingBush bush in thieves.Bushes)
            {
                if (bush != null && bush.TryGetComponent(out BushWalker walker)) walker.KeepClearOf(Spot, Reach);
            }
        }
    }
}
