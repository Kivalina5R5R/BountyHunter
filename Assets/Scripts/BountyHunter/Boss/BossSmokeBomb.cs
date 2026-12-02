using System;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // The boss's smoke bomb, two ways in:
    // - Throw: it takes the bomb out, throws it down and the cloud covers it; or, cut short (a touch),
    //   the same from the bomb going down (warpFromFrame). The cloud sits there until vanishAtFrame,
    //   is left where it was and clears (originCloudFrames, then a fade), and only then does a new
    //   cloud puff up at the spot pickSpot gives.
    // - ArriveAt: straight to coming out of a cloud at a set spot (its entrance, or a copy's).
    // It shows in the new cloud and steps out while a copy of the cloud stays over it and thins away
    // slowly. It cannot be touched all the while (so nobody gains by waiting for it).
    public sealed class BossSmokeBomb : IBossAction
    {
        private readonly BossBody body;
        private readonly BossMove smoke;
        private readonly BossMoments moments;
        private Func<Vector3> pickSpot;
        // Out of the cloud elsewhere (or arriving): the second half.
        private bool teleported;
        // Gone from where it was, waiting for the cloud left there to clear until arriveAt.
        private bool betweenClouds;
        private float arriveAt;
        private bool cloudLingering;
        // The bomb has gone down and its cloud burst, this throw.
        private bool burst;

        // moments hears the bomb lit, the cloud bursting and the boss appearing out of one.
        public BossSmokeBomb(BossBody body, BossMove smoke, BossMoments moments)
        {
            this.body = body;
            this.smoke = smoke;
            this.moments = moments;
        }

        public bool IsEmpty => smoke.IsEmpty;
        public bool Touchable => false;

        // whole plays it from taking the bomb out, otherwise from the bomb going down.
        public void Throw(bool whole, Func<Vector3> comingOutAt)
        {
            Begin(false);
            pickSpot = comingOutAt;
            Vector2Int frames = body.Settings.SmokeFrames;
            if (!whole) frames.x = body.Settings.WarpFromFrame;
            body.Animator.Body.enabled = true;
            body.Animator.Play(smoke.Frames, smoke.FramesPerSecond, frames, false);
            if (whole) moments.RaiseSmokeLit();
        }

        public void ArriveAt(Vector3 position)
        {
            Begin(true);
            PlayArrival(position);
        }

        public bool Tick()
        {
            BossSettings settings = body.Settings;
            if (!teleported && !betweenClouds)
            {
                if (!burst && body.Animator.Frame >= settings.WarpFromFrame)
                {
                    burst = true;
                    moments.RaiseSmokeBurst();
                }

                if (body.Animator.Frame >= settings.VanishAtFrame) Vanish();
            }

            if (betweenClouds && Time.time >= arriveAt)
            {
                betweenClouds = false;
                teleported = true;
                PlayArrival(pickSpot());
            }

            if (teleported && !cloudLingering && body.Animator.Frame >= settings.SteppedOutFrame)
            {
                cloudLingering = true;
                Vector2Int cloud = new Vector2Int(settings.LingeringCloudFrame, settings.LingeringCloudFrame);
                SpriteFadeOut.LeaveBehind(body.Animator.Body, smoke.Frames, smoke.FramesPerSecond, cloud, settings.LingeringCloudFadeSeconds, body.Parent, 1, true);
            }

            return !(teleported && body.Animator.Done);
        }

        public void Stop()
        {
            betweenClouds = false;
        }

        // A cloud where it is, billowing once and clearing.
        public void LeaveCloud()
        {
            if (IsEmpty || !body.Animator.Body.enabled) return;

            BossSettings settings = body.Settings;
            SpriteFadeOut.LeaveBehind(body.Animator.Body, smoke.Frames, smoke.FramesPerSecond, settings.OriginCloudFrames, settings.OriginCloudFadeSeconds, body.Parent,
                fadeWhilePlaying: true);
        }

        private void Begin(bool arrived)
        {
            burst = false;
            teleported = arrived;
            betweenClouds = false;
            cloudLingering = false;
        }

        // The cloud stays where it was and clears; it is gone from sight until then.
        private void Vanish()
        {
            BossSettings settings = body.Settings;
            LeaveCloud();
            betweenClouds = true;
            Vector2Int cloud = settings.OriginCloudFrames;
            arriveAt = Time.time + Mathf.Max(0, cloud.y - cloud.x + 1) / smoke.FramesPerSecond + settings.OriginCloudFadeSeconds;
            body.Animator.Body.enabled = false;
            body.Animator.Paused = true;
        }

        private void PlayArrival(Vector3 position)
        {
            body.Position = position;
            body.Animator.Body.enabled = true;
            body.Animator.Play(smoke.Frames, smoke.FramesPerSecond, new Vector2Int(body.Settings.ArriveFrame, body.Settings.SmokeFrames.y), false);
            moments.RaiseAppeared();
        }
    }
}
