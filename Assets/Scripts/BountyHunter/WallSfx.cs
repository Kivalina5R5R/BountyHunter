using UnityEngine;

namespace BountyHunter.Thieves
{
    // The wall's sounds (Assets/Audio/Mechanics): CAUGHT stamped on a poster and the poster coming
    // down, the sheriff star flying to a new leader and pinned on, and the boss board's handcuffs
    // snapping shut. Pinning a poster up is GameSfx's. It listens to them rather than being called;
    // MechanicSfxAutoWire adds it and fills it in when the editor loads.
    public sealed class WallSfx : MonoBehaviour
    {
        [Header("Listens to")]
        [SerializeField] private WantedBoard posters;
        [SerializeField] private LeaderStar star;
        [SerializeField] private BossChaseBoard bossBoard;

        [Header("Sounds")]
        [SerializeField] private AudioClip posterStamp;
        [SerializeField, Range(0f, 1f)] private float posterStampVolume = 0.57f;
        [SerializeField] private AudioClip posterDrop;
        [SerializeField, Range(0f, 1f)] private float posterDropVolume = 0.59f;
        [SerializeField] private AudioClip starFly;
        [SerializeField, Range(0f, 1f)] private float starFlyVolume = 0.48f;
        [SerializeField] private AudioClip starPinned;
        [SerializeField, Range(0f, 1f)] private float starPinnedVolume = 0.51f;
        [SerializeField] private AudioClip bossCuffs;
        [SerializeField, Range(0f, 1f)] private float bossCuffsVolume = 0.7f;

        [SerializeField, Min(0f)] private float sameSoundGapSeconds = 0.08f;
        [SerializeField, Range(1, 8)] private int voiceCount = 4;

        private SfxVoices voices;

        private void Awake()
        {
            voices = new SfxVoices(transform, voiceCount, sameSoundGapSeconds);
        }

        private void OnEnable()
        {
            if (posters != null)
            {
                posters.PosterStamped += OnPosterStamped;
                posters.PosterDropped += OnPosterDropped;
            }

            if (star != null)
            {
                star.Flying += OnStarFlying;
                star.Pinned += OnStarPinned;
            }

            if (bossBoard != null) bossBoard.CuffsSnapped += OnBossCuffsSnapped;
        }

        private void OnDisable()
        {
            if (posters != null)
            {
                posters.PosterStamped -= OnPosterStamped;
                posters.PosterDropped -= OnPosterDropped;
            }

            if (star != null)
            {
                star.Flying -= OnStarFlying;
                star.Pinned -= OnStarPinned;
            }

            if (bossBoard != null) bossBoard.CuffsSnapped -= OnBossCuffsSnapped;
        }

        private void OnPosterStamped() => voices.Play(posterStamp, posterStampVolume);

        private void OnPosterDropped() => voices.Play(posterDrop, posterDropVolume);

        private void OnStarFlying() => voices.Play(starFly, starFlyVolume);

        private void OnStarPinned() => voices.Play(starPinned, starPinnedVolume);

        private void OnBossCuffsSnapped() => voices.Play(bossCuffs, bossCuffsVolume);
    }
}
