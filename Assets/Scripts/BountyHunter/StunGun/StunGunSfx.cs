using Fortal.Players;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // The stun guns' sounds (Tools/MechanicSounds/make_mechanic_sounds.py, Assets/Audio/Mechanics): a
    // gun picked up, the lock-on building in step with its ring (slower in the mud), the shot, its hit
    // on a thief or a passer-by in the way, and a thief snatching a gun. It listens to the guns rather
    // than being called; MechanicSfxAutoWire adds it and fills it in when the editor loads.
    public sealed class StunGunSfx : MonoBehaviour
    {
        [Header("Listens to")]
        [SerializeField] private StunGuns guns;
        [SerializeField] private StunGunPickups pickups;

        [Header("Sounds")]
        [SerializeField] private AudioClip pickUp;
        [SerializeField, Range(0f, 1f)] private float pickUpVolume = 0.54f;
        [SerializeField] private AudioClip lockOn;
        [SerializeField, Range(0f, 1f)] private float lockOnVolume = 0.5f;
        [SerializeField] private AudioClip fire;
        [SerializeField, Range(0f, 1f)] private float fireVolume = 0.55f;
        [SerializeField] private AudioClip hitThief;
        [SerializeField, Range(0f, 1f)] private float hitThiefVolume = 0.64f;
        [SerializeField] private AudioClip hitPasserBy;
        [SerializeField, Range(0f, 1f)] private float hitPasserByVolume = 0.75f;
        [SerializeField] private AudioClip snatched;
        [SerializeField, Range(0f, 1f)] private float snatchedVolume = 0.45f;

        // The same clip starting again within this long (everyone armed at once) is not played again.
        [SerializeField, Min(0f)] private float sameSoundGapSeconds = 0.08f;
        [SerializeField, Range(1, 8)] private int voiceCount = 4;

        private SfxVoices voices;
        private ProgressVoice locking;

        private void Awake()
        {
            voices = new SfxVoices(transform, voiceCount, sameSoundGapSeconds);
            locking = new ProgressVoice(transform, "Stun Lock");
        }

        private void OnEnable()
        {
            if (guns != null)
            {
                guns.Armed += OnArmed;
                guns.ShotFired += OnShotFired;
                guns.ThiefZapped += OnThiefZapped;
                guns.NpcZapped += OnNpcZapped;
            }

            if (pickups != null) pickups.Snatched += OnSnatched;
        }

        private void OnDisable()
        {
            if (guns != null)
            {
                guns.Armed -= OnArmed;
                guns.ShotFired -= OnShotFired;
                guns.ThiefZapped -= OnThiefZapped;
                guns.NpcZapped -= OnNpcZapped;
            }

            if (pickups != null) pickups.Snatched -= OnSnatched;
            locking.Stop();
        }

        private void Update()
        {
            float charge = 0f;
            bool building = guns != null && guns.TryGetLock(out charge);
            locking.Follow(lockOn, lockOnVolume, building, charge);
        }

        private void OnArmed(UWBPlayerController player, int shots) => voices.Play(pickUp, pickUpVolume);

        private void OnShotFired(UWBPlayerController shooter) => voices.Play(fire, fireVolume);

        private void OnThiefZapped(ThiefController thief) => voices.Play(hitThief, hitThiefVolume);

        private void OnNpcZapped(NpcWalker npc, UWBPlayerController shooter) => voices.Play(hitPasserBy, hitPasserByVolume);

        private void OnSnatched(ThiefController thief) => voices.Play(snatched, snatchedVolume);
    }
}
