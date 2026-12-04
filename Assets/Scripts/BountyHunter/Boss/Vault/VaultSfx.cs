using System.Collections;
using Fortal.Players;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // The vault's sounds (boss phase 1): the steal ring filling in step with its sound, the laser alarm,
    // the diamond stolen or kept safe (Assets/Audio/Mechanics), and the chase's own sounds for the boss
    // caught, its smoke and its coming back. Its coming back sounds the same whatever it looks like,
    // and a disguise has no sound, so nothing gives it away. The siren warns of the blackout (the
    // alarm's sound until the design team gives it its own). It listens to the vault rather than being
    // called; MechanicSfxAutoWire adds it and fills it in when the editor loads.
    public sealed class VaultSfx : MonoBehaviour
    {
        // The bounty's chime follows the bonk of a catch, as in the chase.
        private const float CoinDelay = 0.15f;

        [Header("Listens to")]
        [SerializeField] private BossVault vault;

        [Header("The diamond")]
        [SerializeField] private AudioClip steal;
        [SerializeField, Range(0f, 1f)] private float stealVolume = 0.68f;
        [SerializeField] private AudioClip stolen;
        [SerializeField] private AudioClip secured;
        [SerializeField, Range(0f, 1f)] private float endVolume = 0.81f;

        [Header("The boss")]
        [SerializeField] private AudioClip alarm;
        [SerializeField, Range(0f, 1f)] private float alarmVolume = 0.46f;
        [SerializeField] private AudioClip siren;
        [SerializeField, Range(0f, 1f)] private float sirenVolume = 0.6f;

        [SerializeField] private AudioClip hit;
        [SerializeField, Range(0f, 1f)] private float hitVolume = 0.7f;
        [SerializeField] private AudioClip coin;
        [SerializeField, Range(0f, 1f)] private float coinVolume = 0.8f;
        [SerializeField] private AudioClip smoke;
        [SerializeField, Range(0f, 1f)] private float smokeVolume = 0.6f;
        [SerializeField] private AudioClip appear;
        [SerializeField, Range(0f, 1f)] private float appearVolume = 0.6f;

        [SerializeField, Min(0f)] private float sameSoundGapSeconds = 0.08f;
        [SerializeField, Range(1, 8)] private int voiceCount = 5;

        private SfxVoices voices;
        private ProgressVoice stealing;

        private void Awake()
        {
            voices = new SfxVoices(transform, voiceCount, sameSoundGapSeconds);
            stealing = new ProgressVoice(transform, "Steal");
        }

        private void OnEnable()
        {
            if (vault == null) return;

            vault.AlarmRang += OnAlarmRang;
            vault.BossBumped += OnBossBumped;
            vault.SmokeBurst += OnSmokeBurst;
            vault.CameBack += OnCameBack;
            vault.LightsWarned += OnLightsWarned;

            vault.Ended += OnEnded;
        }

        private void OnDisable()
        {
            if (vault != null)
            {
                vault.AlarmRang -= OnAlarmRang;
                vault.BossBumped -= OnBossBumped;
                vault.SmokeBurst -= OnSmokeBurst;
                vault.CameBack -= OnCameBack;
                vault.LightsWarned -= OnLightsWarned;

                vault.Ended -= OnEnded;
            }

            stealing.Stop();
        }

        private void Update()
        {
            if (vault != null) stealing.Follow(steal, stealVolume, vault.IsStealing, vault.Stolen);
        }

        private void OnAlarmRang() => voices.Play(alarm, alarmVolume);

        private void OnLightsWarned() => voices.Play(siren != null ? siren : alarm, sirenVolume);


        private void OnBossBumped(UWBPlayerController player)
        {
            voices.Play(hit, hitVolume);
            StartCoroutine(PlayCoin());
        }

        private IEnumerator PlayCoin()
        {
            yield return new WaitForSeconds(CoinDelay);
            voices.Play(coin, coinVolume);
        }

        private void OnSmokeBurst() => voices.Play(smoke, smokeVolume);

        private void OnCameBack() => voices.Play(appear, appearVolume);

        private void OnEnded(bool diamondStolen) => voices.Play(diamondStolen ? stolen : secured, endVolume);
    }
}
