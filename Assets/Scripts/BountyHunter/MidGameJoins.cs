using Fortal.Players;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // Lets new players into a game already being played: from the first stage until the result, a new
    // tag (or a simulated player) joins at once with a random character nobody plays, their dog and
    // score tag coming onto the wall at 0$. When every number is used, a new customer may take over
    // the player of one who left: same character, but money, gun and tie-break counts start over.
    // That waits out a mini game, which may still owe the one who left. It adds itself next to the
    // player spawner as the scene loads. Console lines start with [MidGameJoins].
    public sealed class MidGameJoins : MonoBehaviour
    {
        private UWBPlayerSpawner spawner;
        private IntroSequence intro;
        private CharacterSelect characters;
        private CharacterScoreTags scoreTags;
        // Any of these may be missing from the scene.
        private ResultSequence result;
        private MapSwitcher maps;
        private MatchStats stats;
        private StunGuns guns;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var playerSpawner = FindFirstObjectByType<UWBPlayerSpawner>(FindObjectsInactive.Include);
            var introSequence = FindFirstObjectByType<IntroSequence>(FindObjectsInactive.Include);
            var select = FindFirstObjectByType<CharacterSelect>(FindObjectsInactive.Include);
            var tags = FindFirstObjectByType<CharacterScoreTags>(FindObjectsInactive.Include);
            if (playerSpawner == null || introSequence == null || select == null || tags == null)
            {
                Debug.LogWarning("[MidGameJoins] Needs the spawner, the intro, the character select and the score tags: nobody can join mid-game");
                return;
            }

            if (!playerSpawner.TryGetComponent(out MidGameJoins joins)) joins = playerSpawner.gameObject.AddComponent<MidGameJoins>();
            joins.Connect(playerSpawner, introSequence, select, tags);
        }

        private void Connect(UWBPlayerSpawner playerSpawner, IntroSequence introSequence, CharacterSelect select, CharacterScoreTags tags)
        {
            spawner = playerSpawner;
            intro = introSequence;
            characters = select;
            scoreTags = tags;
            result = FindFirstObjectByType<ResultSequence>(FindObjectsInactive.Include);
            maps = FindFirstObjectByType<MapSwitcher>(FindObjectsInactive.Include);
            stats = FindFirstObjectByType<MatchStats>(FindObjectsInactive.Include);
            guns = FindFirstObjectByType<StunGuns>(FindObjectsInactive.Include);

            intro.GameStarted += spawner.OpenMidGameJoins;
            if (result != null) result.GameEnded += spawner.CloseMidGameJoins;
            spawner.JoinedMidGame += OnJoined;
            spawner.SlotTakenOver += OnSlotTakenOver;
        }

        private void OnDestroy()
        {
            if (spawner == null) return;

            if (intro != null) intro.GameStarted -= spawner.OpenMidGameJoins;
            if (result != null) result.GameEnded -= spawner.CloseMidGameJoins;
            spawner.JoinedMidGame -= OnJoined;
            spawner.SlotTakenOver -= OnSlotTakenOver;
        }

        private void Update()
        {
            if (spawner != null && maps != null) spawner.HoldTakeovers(maps.MiniGamePlaying);
        }

        private void OnJoined(UWBPlayerController player)
        {
            if (!characters.PickAtRandom(player))
            {
                Debug.LogWarning($"[MidGameJoins] No character is left for player {player.PlayerId}", this);
                return;
            }

            scoreTags.Join(player.PlayerId, characters.Chosen);
            if (stats != null) stats.StartOver(player.PlayerId);
        }

        private void OnSlotTakenOver(UWBPlayerController player)
        {
            scoreTags.ClearScore(player.PlayerId);
            if (stats != null) stats.StartOver(player.PlayerId);
            if (guns != null) guns.Disarm(player);
            Debug.Log($"[MidGameJoins] Player {player.PlayerId} starts over for a new customer", this);
        }
    }
}
