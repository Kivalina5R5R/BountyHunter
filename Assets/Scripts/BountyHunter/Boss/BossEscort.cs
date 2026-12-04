using System;
using System.Collections.Generic;
using Fortal.Players;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // The boss led away in handcuffs (boss phase 2, after the last touch), as a thief is in the market
    // (PoliceCuffs, whose pictures and numbers it shares): handcuffs slam down over the boss's head, the
    // boss trails leash metres behind the player who cuffed it, and one police car drives in to the car
    // spot farther from where it was cuffed, its ring pulsing and its siren flashing. The boss led into
    // the car's ring is delivered (Delivered: the car bounces). After escortSeconds, or should its
    // leader leave the floor, it breaks free (BrokeFree); in the last warnSeconds the handcuffs flash red
    // and shake. Its owner makes it, listens to it and destroys it.
    public sealed class BossEscort : MonoBehaviour
    {
        private const float Height = 0.03f;
        // The ring under the car, the car over it, the handcuffs over the boss (10).
        private const int RingOrder = 5;
        private const int CarOrder = 6;
        private const int HandcuffsOrder = 12;
        private const float SlamSize = 2.4f;
        private const float SlamSeconds = 0.3f;
        private const float BounceAmount = 0.22f;
        private const float BounceSeconds = 0.7f;
        // Where the car comes in from: this far past its spot, off the floor's end.
        private const float DriveInFrom = 3f;

        // What the chase sets in the inspector (the market's police car, ring and handcuffs).
        [Serializable]
        public sealed class Settings
        {
            [SerializeField, Min(0.1f)] private float leash = 0.6f;
            [SerializeField, Min(1f)] private float escortSeconds = 12f;
            [SerializeField, Min(0f)] private float warnSeconds = 3f;
            // Mid-way along the floor's left and right ends; the one farther from the cuffs is used.
            [SerializeField] private Vector2[] carSpots = { new Vector2(-4.6f, 0f), new Vector2(4.6f, 0f) };
            [SerializeField, Min(0.1f)] private float driveSeconds = 1.4f;
            [SerializeField, Min(0.1f)] private float carRadius = 0.85f;
            [SerializeField] private Sprite policeCar;
            [SerializeField, Min(0.1f)] private float carLength = 1.6f;
            [SerializeField] private Sprite carRing;
            [SerializeField] private Color carRingColour = new Color(0.35f, 0.65f, 1f, 1f);
            [SerializeField] private Color sirenRed = new Color(1f, 0.2f, 0.2f, 1f);
            [SerializeField] private Color sirenBlue = new Color(0.2f, 0.45f, 1f, 1f);
            [SerializeField] private Sprite handcuffs;
            [SerializeField, Min(0.05f)] private float handcuffsWidth = 0.32f;
            [SerializeField] private Color warnColour = new Color(1f, 0.3f, 0.25f, 1f);
            [SerializeField] private Color burstColour = new Color(1f, 0.85f, 0.25f, 1f);

            public float Leash => leash;
            public float EscortSeconds => escortSeconds;
            public float WarnSeconds => warnSeconds;
            public IReadOnlyList<Vector2> CarSpots => carSpots;
            public float DriveSeconds => driveSeconds;
            public float CarRadius => carRadius;
            public Sprite PoliceCar => policeCar;
            public float CarLength => carLength;
            public Sprite CarRing => carRing;
            public Color CarRingColour => carRingColour;
            public Color SirenRed => sirenRed;
            public Color SirenBlue => sirenBlue;
            public Sprite Handcuffs => handcuffs;
            public float HandcuffsWidth => handcuffsWidth;
            public Color WarnColour => warnColour;
            public Color BurstColour => burstColour;
        }

        private Settings settings;
        private BossController boss;
        private UWBPlayerController leader;
        private Transform car;
        private SpriteRenderer ring;
        private SpriteRenderer siren;
        private SpriteRenderer cuffs;
        private Vector3 carFrom;
        private Vector3 carSpot;
        private float since;
        private float bouncedAt = float.MinValue;
        private bool over;

        // The boss handed over at the car by the player who led it.
        public event Action<UWBPlayerController> Delivered;
        // The boss broke free of the handcuffs.
        public event Action BrokeFree;

        // Seconds left before the boss breaks free.
        public float SecondsLeft => Mathf.Max(0f, settings.EscortSeconds - (Time.time - since));

        // boss is cuffed to leader now; the car comes in to the spot farther from it.
        public static BossEscort Begin(Transform parent, Settings settings, BossController boss, UWBPlayerController leader)
        {
            var root = new GameObject("Boss Escort");
            root.transform.SetParent(parent, false);
            var escort = root.AddComponent<BossEscort>();
            escort.settings = settings;
            escort.boss = boss;
            escort.leader = leader;
            escort.since = Time.time;
            boss.Cuff(leader.transform, settings.Leash);
            escort.PutCarDown(boss.Position);
            escort.cuffs = Part(root.transform, "Handcuffs", settings.Handcuffs, HandcuffsOrder);
            CuffBurst.Play(boss.Position, settings.HandcuffsWidth * 4f, settings.BurstColour, parent);
            escort.Update();
            return escort;
        }

        private void Update()
        {
            ShowCar();
            if (over) return;

            if (boss == null)
            {
                over = true;
                return;
            }

            if (leader == null || !leader.isActiveAndEnabled || Time.time - since >= settings.EscortSeconds)
            {
                over = true;
                if (cuffs != null) cuffs.enabled = false;
                Debug.Log("[BossChase] The boss breaks free of the handcuffs", this);
                BrokeFree?.Invoke();
                return;
            }

            ShowHandcuffs();
            if (Flat(boss.Position, car.position) > settings.CarRadius) return;

            over = true;
            bouncedAt = Time.time;
            if (cuffs != null) cuffs.enabled = false;
            CuffBurst.Play(car.position, settings.CarLength * 1.2f, settings.CarRingColour, transform.parent);
            Debug.Log($"[BossChase] Player {leader.PlayerId} hands the boss over at the police car after {Time.time - since:0.0}s", this);
            Delivered?.Invoke(leader);
        }

        // The spot farther from where the boss was cuffed; the car comes in from off the floor past it.
        private void PutCarDown(Vector3 cuffedAt)
        {
            carSpot = new Vector3(0f, Height, 0f);
            float farthest = float.MinValue;
            foreach (Vector2 spot in settings.CarSpots)
            {
                var at = new Vector3(spot.x, Height, spot.y);
                float distance = Flat(at, cuffedAt);
                if (distance <= farthest) continue;
                farthest = distance;
                carSpot = at;
            }

            carFrom = carSpot + new Vector3(Mathf.Sign(carSpot.x == 0f ? 1f : carSpot.x) * DriveInFrom, 0f, 0f);
            var carObject = new GameObject("Police Car");
            car = carObject.transform;
            car.SetParent(transform, false);
            // Nose up on the left and down on the right, as the market's cars park.
            car.SetPositionAndRotation(carFrom, Quaternion.Euler(90f, 0f, carSpot.x > 0f ? 180f : 0f));

            ring = Part(car, "Ring", settings.CarRing != null ? settings.CarRing : PosterSprites.Ring, RingOrder);
            ring.transform.localScale = Vector3.one * (settings.CarRadius * 2f / Mathf.Max(0.0001f, ring.sprite.bounds.size.x));
            if (settings.PoliceCar != null)
            {
                SpriteRenderer body = Part(car, "Car", settings.PoliceCar, CarOrder);
                body.transform.localScale = Vector3.one * (settings.CarLength / Mathf.Max(0.0001f, settings.PoliceCar.bounds.size.y));
            }

            siren = Part(car, "Siren", PosterSprites.Dot, CarOrder + 1);
            siren.transform.localScale = Vector3.one * (settings.CarLength * 0.55f / Mathf.Max(0.0001f, PosterSprites.Dot.bounds.size.x));
        }

        // The car eases in to its spot with a little hop and parks with a bounce; its ring pulses and
        // its siren flashes all the while.
        private void ShowCar()
        {
            if (car == null) return;

            float driven = (Time.time - since) / settings.DriveSeconds;
            if (driven < 1f)
            {
                Vector3 at = Vector3.Lerp(carFrom, carSpot, Mathf.SmoothStep(0f, 1f, driven));
                at.z += 0.15f * Mathf.Sin(driven * Mathf.PI);
                car.position = at;
            }
            else if (car.position != carSpot)
            {
                car.position = carSpot;
                bouncedAt = Time.time;
            }

            float t = (Time.time - bouncedAt) / BounceSeconds;
            float wobble = t < 1f ? BounceAmount * Mathf.Sin(t * Mathf.PI * 3f) * (1f - t) * (1f - t) : 0f;
            car.localScale = new Vector3(1f + wobble, 1f - wobble, 1f);

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f);
            Color ringColour = settings.CarRingColour;
            ringColour.a = 0.55f + 0.45f * pulse;
            ring.color = ringColour;
            Color sirenColour = Mathf.Repeat(Time.time * 2.5f, 1f) < 0.5f ? settings.SirenRed : settings.SirenBlue;
            sirenColour.a = 0.85f;
            siren.color = sirenColour;
        }

        // The handcuffs bob over the boss's head: they slam down big as it is cuffed and settle, and
        // flash red and shake as its time runs out.
        private void ShowHandcuffs()
        {
            if (cuffs == null || cuffs.sprite == null) return;

            float held = Time.time - since;
            float left = settings.EscortSeconds - held;
            float warning = settings.WarnSeconds > 0f ? Mathf.Clamp01(1f - left / settings.WarnSeconds) : 0f;
            bool flash = warning > 0f && Mathf.Repeat(Time.time * (3f + 5f * warning), 1f) < 0.5f;
            float slam = held < SlamSeconds ? Mathf.LerpUnclamped(SlamSize, 1f, EaseOutBack(held / SlamSeconds)) : 1f;

            Vector3 at = boss.Position;
            float top = boss.Picture != null ? boss.Picture.bounds.max.z : at.z + 0.6f;
            float bob = 0.03f * Mathf.Sin(Time.time * 4f);
            float shake = warning > 0f ? 18f * warning * Mathf.Sin(Time.time * 40f) : 0f;
            cuffs.transform.SetPositionAndRotation(new Vector3(at.x, Height + 0.02f, top + bob), Quaternion.Euler(90f, 0f, shake));
            cuffs.transform.localScale = Vector3.one * (slam * settings.HandcuffsWidth / Mathf.Max(0.0001f, cuffs.sprite.bounds.size.x));
            cuffs.color = flash ? settings.WarnColour : Color.white;
        }

        private static float EaseOutBack(float t)
        {
            const float overshoot = 1.70158f;
            float back = Mathf.Clamp01(t) - 1f;
            return 1f + (overshoot + 1f) * back * back * back + overshoot * back * back;
        }

        private static SpriteRenderer Part(Transform parent, string name, Sprite sprite, int order)
        {
            var piece = new GameObject(name, typeof(SpriteRenderer));
            piece.transform.SetParent(parent, false);
            var part = piece.GetComponent<SpriteRenderer>();
            part.sprite = sprite;
            part.sortingOrder = order;
            return part;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }
    }
}
