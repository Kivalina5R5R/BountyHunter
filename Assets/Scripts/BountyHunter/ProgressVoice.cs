using Fortal.Arena;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // A sound that builds up in step with something filling (a lock-on ring, the steal ring, a box
    // being opened): it plays from the point the filling has reached, at the speed it fills, and fades
    // away when the filling stops. Call Follow every frame. Fades on unscaled time, so it also ends
    // when the game freezes.
    public sealed class ProgressVoice
    {
        private const float FadeSeconds = 0.15f;
        // Further off than this it jumps to where the filling is (another one took over).
        private const float MostDriftSeconds = 0.2f;
        private const float SlowestPitch = 0.6f;
        private const float FastestPitch = 1.4f;
        // How quickly the pitch follows the speed, so uneven frames do not wobble it.
        private const float PitchPerSecond = 6f;

        private readonly AudioSource source;
        private float lastProgress;

        public ProgressVoice(Transform owner, string name)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(owner, false);
            source = holder.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }

        // filling: whether it fills now; progress: how far it has got (0 to 1).
        public void Follow(AudioClip clip, float volume, bool filling, float progress)
        {
            if (clip == null || !filling || Time.deltaTime <= 0f)
            {
                lastProgress = progress;
                FadeOut(volume);
                return;
            }

            float at = Mathf.Clamp(progress * clip.length, 0f, clip.length - 0.01f);
            source.volume = volume * FortalArenaSettings.Sfx;
            if (!source.isPlaying || source.clip != clip || Mathf.Abs(source.time - at) > MostDriftSeconds)
            {
                // Played out already and only waiting for the last of the filling.
                if (source.clip == clip && !source.isPlaying && progress > 0.95f) return;

                source.clip = clip;
                source.pitch = 1f;
                source.time = at;
                source.Play();
            }

            float speed = (progress - lastProgress) * clip.length / Time.deltaTime;
            lastProgress = progress;
            source.pitch = Mathf.MoveTowards(source.pitch, Mathf.Clamp(speed, SlowestPitch, FastestPitch), PitchPerSecond * Time.deltaTime);
        }

        public void Stop()
        {
            if (source != null) source.Stop();
        }

        private void FadeOut(float volume)
        {
            if (!source.isPlaying) return;

            source.volume = Mathf.MoveTowards(source.volume, 0f, Mathf.Max(volume, 0.01f) / FadeSeconds * Time.unscaledDeltaTime);
            if (source.volume <= 0f) source.Stop();
        }
    }
}
