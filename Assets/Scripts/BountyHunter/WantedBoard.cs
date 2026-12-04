using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BountyHunter.Thieves
{
    // The WANTED posters on the wall. Each stage pins a random few up side by side, kept centred on
    // where the posters sit in the scene, each with a slight random tilt and a fresh random bounty.
    // A caught thief's poster is stamped and torn down, its place in the row kept until a new poster
    // goes up there (Replace) or the rest close up, still centred (CloseUp). More can be pinned up at
    // the end (AddPosters), up to mostShown; a row longer than fullSizeUpTo posters shrinks its
    // posters and their spacing to fit the width that many take, and grows back as it gets shorter.
    // One poster per thief while there are enough kinds of thief; past that a thief's poster may show
    // twice (spare copies are made at the start, enough to replace a whole row still being torn down).
    // A thief just caught, or the last one put up, is not the next one up: another comes in between.
    // Posters with no thief tied to them are never picked.
    public sealed class WantedBoard : MonoBehaviour
    {
        // A breath between a caught poster leaving the board and the new one going up in its place.
        private const float NewAfterGoneSeconds = 0.1f;

        [SerializeField] private WantedPoster[] posters;
        // Centre to centre, in the posters' parent units.
        [SerializeField, Min(0f)] private float spacing = 160f;
        [SerializeField, Range(0f, 15f)] private float maxTiltDegrees = 4f;
        // Inclusive range of the random bounty on each poster.
        [SerializeField] private Vector2Int bountyRange = new Vector2Int(10, 15);
        // Gap between posters being pinned up, left to right.
        [SerializeField, Min(0f)] private float pinStagger = 0.22f;
        // Most posters on the wall at once, and how many fit at full size.
        [SerializeField, Min(1)] private int mostShown = 6;
        [SerializeField, Min(1)] private int fullSizeUpTo = 3;

        // The row from left to right, with the torn-down posters whose place is still kept.
        private readonly List<WantedPoster> shown = new List<WantedPoster>();
        private readonly HashSet<WantedPoster> torn = new HashSet<WantedPoster>();
        private readonly Dictionary<WantedPoster, PosterMotion> motions = new Dictionary<WantedPoster, PosterMotion>();
        // The thief on the last poster put up.
        private ThiefController lastUp;
        private Vector2 centre;
        private float posterWidth;
        // The share of full size the row's posters and spacing have now.
        private float size = 1f;

        // Gap between posters being pinned up, left to right.
        public float PinStagger => pinStagger;
        // Posters put up: how many, the delay before the first and the time between them (for sounds).
        public event Action<int, float, float> PostersPutUp;
        // CAUGHT stamped on a poster, and a poster coming off the board (for sounds).
        public event Action PosterStamped;
        public event Action PosterDropped;

        // Takes the posters off the wall straight away, so the first stage drops them in, and makes
        // the spare copies needed.
        private void Awake()
        {
            if (posters == null) return;

            var all = new List<WantedPoster>();
            var kinds = new List<ThiefController>();
            foreach (WantedPoster poster in posters)
            {
                if (poster == null) continue;

                all.Add(poster);
                if (poster.Thief != null && !kinds.Contains(poster.Thief)) kinds.Add(poster.Thief);
            }

            if (all.Count == 0) return;

            // The posters are stacked in the scene; their spot is the centre of the row.
            centre = all[0].Rect.anchoredPosition;
            // Copied before any is made ready, so a copy carries no pin or stamp of its own.
            all.AddRange(Spares(all, kinds.Count));
            foreach (WantedPoster poster in all) Ready(poster);
        }

        // Copies of the posters so more thieves than there are kinds can be wanted at once, with as
        // many again for the ones just caught.
        private List<WantedPoster> Spares(List<WantedPoster> originals, int kinds)
        {
            var spares = new List<WantedPoster>();
            List<WantedPoster> withThief = originals.FindAll(poster => poster.Thief != null);
            for (int i = 0; i < mostShown * 2 - kinds && withThief.Count > 0; i++)
            {
                WantedPoster original = withThief[i % withThief.Count];
                WantedPoster spare = Instantiate(original, original.transform.parent);
                spare.name = original.name + " (spare)";
                spares.Add(spare);
            }

            return spares;
        }

        private void Ready(WantedPoster poster)
        {
            PosterMotion motion = poster.GetComponent<PosterMotion>();
            if (motion == null) motion = poster.gameObject.AddComponent<PosterMotion>();
            motion.Initialize((RectTransform)transform, poster.Font);
            motion.HideNow();
            motion.Stamped += () => PosterStamped?.Invoke();
            motion.Dropping += () => PosterDropped?.Invoke();
            motions[poster] = motion;
            posterWidth = Mathf.Max(posterWidth, motion.FullWidth);
        }

        // After delay seconds, pins up count posters (fewer when not enough have a thief) and returns them.
        public IReadOnlyList<WantedPoster> PutUp(int count, float delay)
        {
            var previous = new List<WantedPoster>(shown);
            shown.Clear();
            shown.AddRange(Pick(Mathf.Min(count, mostShown)));

            foreach (WantedPoster poster in previous)
            {
                if (!shown.Contains(poster) && !torn.Contains(poster)) motions[poster].TakeDown();
            }

            torn.Clear();

            Fit();
            for (int i = 0; i < shown.Count; i++)
            {
                WantedPoster poster = shown[i];
                poster.SetBounty(Random.Range(bountyRange.x, bountyRange.y + 1));
                motions[poster].Appear(Slot(i), Random.Range(-maxTiltDegrees, maxTiltDegrees), delay + i * pinStagger);
            }

            PostersPutUp?.Invoke(shown.Count, delay, pinStagger);
            return shown;
        }

        // A caught poster is still being stamped or falling off the board.
        public bool TearingDown
        {
            get
            {
                foreach (PosterMotion motion in motions.Values)
                {
                    if (motion.SecondsUntilGone > 0f) return true;
                }

                return false;
            }
        }

        // Pins up to count more posters at the end of the row (never past mostShown), the row shrinking

        // to fit and sliding over; returns the new ones.
        public IReadOnlyList<WantedPoster> AddPosters(int count, float delay)
        {
            List<WantedPoster> added = Pick(Mathf.Min(count, mostShown - shown.Count));
            if (added.Count == 0) return added;

            int first = shown.Count;
            shown.AddRange(added);
            Fit();
            SlideToSlots(first);

            for (int i = 0; i < added.Count; i++)
            {
                WantedPoster poster = added[i];
                poster.SetBounty(Random.Range(bountyRange.x, bountyRange.y + 1));
                motions[poster].Appear(Slot(first + i), Random.Range(-maxTiltDegrees, maxTiltDegrees), delay + i * pinStagger);
            }

            PostersPutUp?.Invoke(added.Count, delay, pinStagger);
            return added;
        }

        // Takes every poster off the wall at once, without the tear-down (between stages, while the
        // screen is dark, so the next stage's posters come in on an empty board). Every poster goes,
        // also a caught one still being stamped or falling, which would otherwise stay stuck on the
        // board when the stage is hidden mid-way and turn up over the next stage's posters.
        public void TakeDownNow()
        {
            foreach (PosterMotion motion in motions.Values) motion.HideNow();
            shown.Clear();
            torn.Clear();
        }

        // Stamps the caught thief's poster and tears it down; its place in the row is kept.
        public void MarkCaught(WantedPoster poster)
        {
            if (!shown.Contains(poster) || !torn.Add(poster)) return;

            motions[poster].Caught();
        }

        // Pins a new poster up in the place of a caught one and returns it; null when none is free. It
        // goes up only once the caught one is off the board (plus newAfterGoneSeconds), so the two never
        // overlap however soon it is asked for.

        public WantedPoster Replace(WantedPoster caught)
        {
            if (!torn.Contains(caught)) return null;

            List<WantedPoster> picked = Pick(1, caught.Thief);
            if (picked.Count == 0) return null;

            WantedPoster next = picked[0];
            int slot = shown.IndexOf(caught);
            float delay = motions[caught].SecondsUntilGone > 0f ? motions[caught].SecondsUntilGone + NewAfterGoneSeconds : 0f;
            torn.Remove(caught);
            shown[slot] = next;
            Fit();
            next.SetBounty(Random.Range(bountyRange.x, bountyRange.y + 1));
            motions[next].Appear(Slot(slot), Random.Range(-maxTiltDegrees, maxTiltDegrees), delay);
            PostersPutUp?.Invoke(1, delay, pinStagger);

            return next;
        }

        // Gives up a caught poster's place: the rest of the row closes up around the centre.
        public void CloseUp(WantedPoster caught)
        {
            if (!torn.Remove(caught)) return;

            shown.Remove(caught);
            Fit();
            SlideToSlots(shown.Count);
        }

        // Slides the first count posters of the row to their places; torn-down ones fall where they are.
        private void SlideToSlots(int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (!torn.Contains(shown[i])) motions[shown[i]].SlideTo(Slot(i), 0f);
            }
        }

        // Sizes the row's posters so it is no wider than fullSizeUpTo posters at full size.
        private void Fit()
        {
            float Width(int count) => Mathf.Max(0, count - 1) * spacing + posterWidth;
            size = shown.Count <= fullSizeUpTo ? 1f : Width(fullSizeUpTo) / Mathf.Max(0.0001f, Width(shown.Count));
            foreach (WantedPoster poster in shown) motions[poster].SetSize(size);
        }

        private Vector2 Slot(int index)
        {
            float offset = (index - (shown.Count - 1) * 0.5f) * spacing * size;
            return new Vector2(centre.x + offset, centre.y);
        }

        // Up to count posters not on the wall, at random: of the thieves on the fewest posters now, but
        // never the one put up last nor justCaught (unless there is no other).
        private List<WantedPoster> Pick(int count, ThiefController justCaught = null)
        {
            var picked = new List<WantedPoster>();
            var free = new List<WantedPoster>();
            foreach (WantedPoster poster in motions.Keys)
            {
                if (poster.Thief != null && !shown.Contains(poster)) free.Add(poster);
            }

            while (picked.Count < count && free.Count > 0)
            {
                List<WantedPoster> others = free.FindAll(other => other.Thief != lastUp && other.Thief != justCaught);
                if (others.Count == 0) others = free;
                int fewest = int.MaxValue;
                foreach (WantedPoster other in others) fewest = Mathf.Min(fewest, TimesUp(other.Thief, picked));
                List<WantedPoster> from = others.FindAll(other => TimesUp(other.Thief, picked) == fewest);
                WantedPoster poster = from[Random.Range(0, from.Count)];
                lastUp = poster.Thief;
                picked.Add(poster);
                free.Remove(poster);
            }

            return picked;
        }

        // How many posters of this thief are on the wall or about to go up.
        private int TimesUp(ThiefController thief, List<WantedPoster> picked)
        {
            return shown.FindAll(poster => poster.Thief == thief && !torn.Contains(poster)).Count + picked.FindAll(poster => poster.Thief == thief).Count;
        }
    }
}
