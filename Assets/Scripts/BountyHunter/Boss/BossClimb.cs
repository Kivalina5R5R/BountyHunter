using System;
using System.Collections.Generic;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // The boss making for a spot (the helicopter's rope ladder, boss phase 2), the way it makes for
    // the diamond in the vault: straight there, steering round the players, kept off the floor's edges
    // and corners, and standing still once it is on it. The spot is asked for every frame, so when the
    // ladder moves the boss turns for it at once. It walks at approachSpeed, or sneakSpeed once it
    // has been caught or thrown its smoke bomb. It never ends by itself.
    public sealed class BossClimb : IBossAction
    {
        // How far round a player it steers, and how hard (as in the vault).
        private const float AvoidRadius = 1.6f;
        private const float AvoidWeight = 1.4f;
        // Close enough to the spot to stand still on it, and how far out it starts slowing.
        private const float StandOnSpot = 0.15f;
        private const float SlowWithin = 0.5f;
        // Near its spot the floor's edges and corners push less, so they never hold it off the spot.
        private const float EdgesFadeWithin = 1.2f;

        private readonly List<Vector3> playerPositions = new List<Vector3>();
        private readonly BossBody body;
        private readonly Func<Vector3> target;
        private readonly float approachSpeed;
        private readonly float sneakSpeed;

        public BossClimb(BossBody body, Func<Vector3> target, float approachSpeed, float sneakSpeed)
        {
            this.body = body;
            this.target = target;
            this.approachSpeed = approachSpeed;
            this.sneakSpeed = sneakSpeed;
        }

        public bool Touchable => true;

        // Sneaking (after a catch or its smoke bomb), when it can only be seen close to.
        public bool Sneaking { get; private set; }

        // From now on it sneaks.
        public void Sneak()
        {
            Sneaking = true;
        }

        public void Begin()
        {
            body.PlayWalk();
        }

        public bool Tick()
        {
            Vector3 velocity = Steering() * (Sneaking ? sneakSpeed : approachSpeed);
            body.Step(velocity, false);
            body.FaceWhereMoving();
            body.PaceWalk(velocity.magnitude);
            return true;
        }

        public void Stop()
        {
        }

        private Vector3 Steering()
        {
            Vector3 position = body.Position;
            Vector3 toSpot = target() - position;
            toSpot.y = 0f;
            float distance = toSpot.magnitude;
            if (distance <= StandOnSpot) return Vector3.zero;

            Vector3 wanted = toSpot / distance;
            body.Players.GetAll(playerPositions);
            foreach (Vector3 player in playerPositions)
            {
                Vector3 away = position - player;
                away.y = 0f;
                float gap = away.magnitude;
                if (gap >= AvoidRadius || gap < 0.001f) continue;
                wanted += away / gap * (1f - gap / AvoidRadius) * AvoidWeight;
            }

            float edges = Mathf.Clamp01(distance / EdgesFadeWithin);
            wanted += body.PasserPush(position) + (body.EdgePush(position) + body.CornerPush(position)) * edges;
            wanted.y = 0f;
            float slow = Mathf.Clamp01(distance / SlowWithin);
            return wanted.sqrMagnitude > 0.0001f ? wanted.normalized * slow : Vector3.zero;
        }
    }
}
