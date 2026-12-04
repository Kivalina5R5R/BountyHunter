using UnityEngine;

namespace BountyHunter.Thieves
{
    // The boss in handcuffs (boss phase 2), led by a player the way a cuffed thief is: it trails
    // leash metres behind them, facing the way it is pulled, and walks only while pulled. It cannot be
    // touched meanwhile, nor does it shoot. It never ends by itself: the chase frees it or hands it over.
    public sealed class BossLed : IBossAction
    {
        private readonly BossBody body;
        private Transform leader;
        private float leash;

        public BossLed(BossBody body)
        {
            this.body = body;
        }

        public bool Touchable => false;

        // Behind leader from now on.
        public void Begin(Transform newLeader, float newLeash)
        {
            leader = newLeader;
            leash = newLeash;
            body.PlayWalk();
        }

        public bool Tick()
        {
            if (leader == null) return true;

            Vector3 position = body.Position;
            Vector3 toLeader = leader.position - position;
            toLeader.y = 0f;
            float distance = toLeader.magnitude;
            if (distance <= leash || distance < 0.0001f)
            {
                body.PaceWalk(0f);
                return true;
            }

            body.MoveTo(body.KeepOnFloor(position + toLeader / distance * (distance - leash)), false);
            body.FaceWhereMoving();
            body.PaceWalk(Time.deltaTime > 0f ? BossBody.FlatDistance(position, body.Position) / Time.deltaTime : 0f);
            return true;
        }

        public void Stop()
        {
            leader = null;
        }
    }
}
