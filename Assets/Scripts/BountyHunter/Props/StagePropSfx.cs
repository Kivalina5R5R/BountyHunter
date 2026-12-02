using System.Collections.Generic;
using Fortal.Players;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // The sounds of the park's and the market's own mechanics (Assets/Audio/Mechanics): a player opening
    // the tape or mystery box, hiding spots taped off, the lucky wheel turning and landing, the police
    // cars driving over and taking thieves, and handcuffs rattling, breaking and changing hands. The
    // handcuffs clicking shut and the bounty's chime are GameSfx's. It listens to them rather than being
    // called; MechanicSfxAutoWire adds it and fills it in when the editor loads.
    public sealed class StagePropSfx : MonoBehaviour
    {
        [Header("Listens to")]
        [SerializeField] private ParkPoliceTape tape;
        [SerializeField] private LuckyWheel wheel;
        [SerializeField] private PoliceCuffs policeCuffs;

        [Header("Boxes on the floor")]
        // In step with the ring round the box.
        [SerializeField] private AudioClip boxHold;
        [SerializeField, Range(0f, 1f)] private float boxHoldVolume = 0.56f;
        [SerializeField] private AudioClip tapeSeal;
        [SerializeField, Range(0f, 1f)] private float tapeSealVolume = 0.53f;

        [Header("The lucky wheel")]
        [SerializeField] private AudioClip wheelSpin;
        [SerializeField, Range(0f, 1f)] private float wheelSpinVolume = 0.79f;
        [SerializeField] private AudioClip wheelLand;
        [SerializeField, Range(0f, 1f)] private float wheelLandVolume = 0.77f;

        [Header("Police cars and handcuffs")]
        [SerializeField] private AudioClip carsMove;
        [SerializeField, Range(0f, 1f)] private float carsMoveVolume = 0.46f;
        [SerializeField] private AudioClip deliver;
        [SerializeField] private AudioClip deliverSeveral;
        [SerializeField, Range(0f, 1f)] private float deliverVolume = 0.65f;
        // In step with the last seconds before a thief breaks free.
        [SerializeField] private AudioClip cuffsShake;
        [SerializeField, Range(0f, 1f)] private float cuffsShakeVolume = 0.6f;
        [SerializeField] private AudioClip cuffsBreak;
        [SerializeField, Range(0f, 1f)] private float cuffsBreakVolume = 0.78f;
        [SerializeField] private AudioClip cuffsTakenOver;
        [SerializeField, Range(0f, 1f)] private float cuffsTakenOverVolume = 0.87f;

        [SerializeField, Min(0f)] private float sameSoundGapSeconds = 0.08f;
        [SerializeField, Range(1, 8)] private int voiceCount = 5;

        private SfxVoices voices;
        private ProgressVoice holding;
        private ProgressVoice spinning;
        private ProgressVoice shaking;

        private void Awake()
        {
            voices = new SfxVoices(transform, voiceCount, sameSoundGapSeconds);
            holding = new ProgressVoice(transform, "Box Hold");
            spinning = new ProgressVoice(transform, "Wheel Spin");
            shaking = new ProgressVoice(transform, "Cuffs Shake");
        }

        private void OnEnable()
        {
            if (tape != null) tape.Taped += OnTaped;
            if (wheel != null) wheel.Landed += OnWheelLanded;
            if (policeCuffs == null) return;

            policeCuffs.CarsMoving += OnCarsMoving;
            policeCuffs.Delivered += OnDelivered;
            policeCuffs.BrokeFree += OnBrokeFree;
            policeCuffs.TakenOver += OnTakenOver;
        }

        private void OnDisable()
        {
            if (tape != null) tape.Taped -= OnTaped;
            if (wheel != null) wheel.Landed -= OnWheelLanded;
            if (policeCuffs != null)
            {
                policeCuffs.CarsMoving -= OnCarsMoving;
                policeCuffs.Delivered -= OnDelivered;
                policeCuffs.BrokeFree -= OnBrokeFree;
                policeCuffs.TakenOver -= OnTakenOver;
            }

            holding.Stop();
            spinning.Stop();
            shaking.Stop();
        }

        private void Update()
        {
            // The two boxes are never out in the same stage.
            FloorSwitch box = tape != null && tape.Box != null ? tape.Box : wheel != null ? wheel.Box : null;
            holding.Follow(boxHold, boxHoldVolume, box != null && box.IsHeld, box != null ? box.Progress : 0f);

            bool turning = wheel != null && wheel.IsSpinning;
            spinning.Follow(wheelSpin, wheelSpinVolume, turning, turning ? wheel.SpinProgress : 0f);

            float warning = 0f;
            bool nearlyFree = policeCuffs != null && policeCuffs.TryGetWarning(out warning);
            shaking.Follow(cuffsShake, cuffsShakeVolume, nearlyFree, warning);
        }

        private void OnTaped(UWBPlayerController player, IReadOnlyList<HidingBush> taped)
        {
            if (taped.Count > 0) voices.Play(tapeSeal, tapeSealVolume);
        }

        private void OnWheelLanded(UWBPlayerController player, LuckyWheelResult result) => voices.Play(wheelLand, wheelLandVolume);

        private void OnCarsMoving() => voices.Play(carsMove, carsMoveVolume);

        private void OnDelivered(UWBPlayerController leader, IReadOnlyList<ThiefController> thieves)
        {
            voices.Play(thieves.Count > 1 ? deliverSeveral : deliver, deliverVolume);
        }

        private void OnBrokeFree(ThiefController thief) => voices.Play(cuffsBreak, cuffsBreakVolume);

        private void OnTakenOver(ThiefController thief, UWBPlayerController player) => voices.Play(cuffsTakenOver, cuffsTakenOverVolume);
    }
}
