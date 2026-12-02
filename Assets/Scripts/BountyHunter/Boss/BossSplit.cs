using System;
using System.Collections.Generic;
using Fortal.Players;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BountyHunter.Thieves
{
    // The boss splitting into several bodies (BossChase's rounds): Scatter spreads spots over the floor,
    // apart from each other and away from the players, puts a copy on all but one and returns that one
    // for the real boss, so all of them come out of their smoke at the same moment and any of them may
    // be the real one. A player who touches a copy bursts it into water (BossWaterVolley's splash, no
    // circles) and CopyTouched says who. PuffAway takes the copies left in smoke. The bodies keep clear
    // of each other as they run (IFloorWalkers).
    public sealed class BossSplit : IFloorWalkers
    {
        // Spots weighed on a grid over the floor, and how much a player near counts against one.
        private const int Columns = 11;
        private const int Rows = 5;
        private const float PlayerRoom = 2.5f;
        private const float Chance = 0.6f;

        // Makes a copy standing at a spot, running at a share of the boss's speed.
        public delegate BossController CopyMaker(Vector3 position, float runShare);

        private readonly List<BossController> copies = new List<BossController>();
        private readonly List<Vector3> spots = new List<Vector3>();
        private readonly SpawnerPlayerLocator players;
        private readonly BossSettings settings;
        private readonly Transform parent;
        private readonly Vector2 areaMin;
        private readonly Vector2 areaMax;
        private readonly CopyMaker makeCopy;
        private BossController real;

        public BossSplit(SpawnerPlayerLocator players, BossSettings settings, Transform parent, Vector2 areaMin, Vector2 areaMax, CopyMaker makeCopy)
        {
            this.players = players;
            this.settings = settings;
            this.parent = parent;
            this.areaMin = areaMin;
            this.areaMax = areaMax;
            this.makeCopy = makeCopy;
        }

        // A player touched a copy, which burst.
        public event Action<UWBPlayerController> CopyTouched;

        // The real boss, which the copies keep clear of too; before the first Scatter.
        public void Follow(BossController boss)
        {
            real = boss;
        }

        // The floor now holds bodies of them, the real one included: a copy arrives at each spot but the
        // one returned. Copies run at copyShare of the boss's speed.
        public Vector3 Scatter(int bodies, float copyShare)
        {
            PickSpots(bodies);
            int realOne = Random.Range(0, spots.Count);
            for (int i = 0; i < spots.Count; i++)
            {
                if (i == realOne) continue;

                BossController copy = makeCopy(spots[i], copyShare);
                copy.Touched += OnTouched;
                copies.Add(copy);
                copy.ArriveAt(spots[i]);
            }

            return spots[realOne];
        }

        // Every copy left goes in a puff of smoke at once.
        public void PuffAway()
        {
            foreach (BossController copy in copies)
            {
                if (copy == null) continue;
                copy.Touched -= OnTouched;
                copy.PuffAway();
            }

            copies.Clear();
        }

        public void AddPositions(List<Vector3> positions, Transform except)
        {
            if (real != null && real.transform != except && real.Picture.enabled) positions.Add(real.Position);
            foreach (BossController copy in copies)
            {
                if (copy != null && copy.transform != except) positions.Add(copy.Position);
            }
        }

        public void AddTakenSpots(List<Vector3> taken)
        {
        }

        private void OnTouched(BossController copy, UWBPlayerController player)
        {
            copy.Touched -= OnTouched;
            copies.Remove(copy);
            BossWaterVolley.Burst(copy.Position, settings.RainRadius, settings.Water, settings.SortingOrder - 3, parent);
            UnityEngine.Object.Destroy(copy.gameObject);
            copy.gameObject.SetActive(false);
            CopyTouched?.Invoke(player);
        }

        // One after another, each the grid spot with the most room from those picked before and the
        // players (with a little chance mixed in, so they are not the same each round).
        private void PickSpots(int count)
        {
            spots.Clear();
            float inset = settings.EdgeMargin * 0.5f;
            for (int i = 0; i < count; i++)
            {
                Vector3 best = Vector3.zero;
                float bestScore = float.MinValue;
                for (int cell = 0; cell < Columns * Rows; cell++)
                {
                    float x = cell % Columns / (float)(Columns - 1);
                    float z = cell / Columns / (float)(Rows - 1);
                    Vector3 spot = real.OnFloor(new Vector3(
                        Mathf.Lerp(areaMin.x + inset, areaMax.x - inset, x), 0f, Mathf.Lerp(areaMin.y, areaMax.y, z)));
                    float score = Room(spot) + Random.value * Chance;
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = spot;
                }

                spots.Add(best);
            }
        }

        private float Room(Vector3 spot)
        {
            float room = players.TryGetNearest(spot, out _, out float nearest) ? Mathf.Min(nearest, PlayerRoom) : PlayerRoom;
            // Two bodies on one spot is worse than a player near.
            foreach (Vector3 other in spots) room = Mathf.Min(room, SpawnerPlayerLocator.FlatDistance(spot, other));
            return room;
        }
    }
}
