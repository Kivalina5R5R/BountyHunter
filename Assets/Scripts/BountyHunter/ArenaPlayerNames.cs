using System.Linq;
using Fortal.Arena;
using Fortal.Players;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // Tells the Fortal launcher which UWB tag plays as Player 1, 2, ... and puts each paying
    // customer's name (the launcher sends one per tag) on that player's tag on the wall; a player
    // with no name keeps "PLAYER N". Checks twice a second, so tags joining and the tags being handed
    // out at the start both show. It adds itself next to the player spawner as the scene loads.
    // Console lines start with [ArenaPlayerNames].
    public sealed class ArenaPlayerNames : MonoBehaviour
    {
        private const float CheckSeconds = 0.5f;

        private UWBPlayerSpawner spawner;
        private PlayerScoreTag[] scoreTags;
        private int[] seats = new int[0];
        private float nextCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var playerSpawner = FindFirstObjectByType<UWBPlayerSpawner>(FindObjectsInactive.Include);
            if (playerSpawner == null)
            {
                Debug.LogWarning("[ArenaPlayerNames] No player spawner: the launcher gets no players");
                return;
            }

            if (!playerSpawner.TryGetComponent(out ArenaPlayerNames link)) link = playerSpawner.gameObject.AddComponent<ArenaPlayerNames>();
            link.Connect(playerSpawner, FindObjectsByType<PlayerScoreTag>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        }

        private void Connect(UWBPlayerSpawner playerSpawner, PlayerScoreTag[] tags)
        {
            spawner = playerSpawner;
            scoreTags = tags;
            Debug.Log($"[ArenaPlayerNames] Launcher names go on {tags.Length} player tags", this);
        }

        private void OnEnable()
        {
            FortalArenaPlayers.Changed += OnLauncherListChanged;
        }

        private void OnDisable()
        {
            FortalArenaPlayers.Changed -= OnLauncherListChanged;
        }

        private void OnLauncherListChanged()
        {
            string list = string.Join(", ", FortalArenaPlayers.Players.Select(p => $"tag {p.tag} = {p.name}"));
            Debug.Log($"[ArenaPlayerNames] Launcher list: {(list.Length > 0 ? list : "nobody")}", this);
            WarnAboutUnknownSeats();
            ShowNames();
        }

        // A seated tag the launcher's list does not have keeps "PLAYER N"; this says so, so a tag
        // number picked wrong on the launcher page is easy to spot.
        private void WarnAboutUnknownSeats()
        {
            if (FortalArenaPlayers.Players.Count == 0) return;

            for (int slot = 0; slot < seats.Length; slot++)
            {
                if (seats[slot] <= 0 || FortalArenaPlayers.TryGetByTag(seats[slot], out _)) continue;
                Debug.LogWarning($"[ArenaPlayerNames] Player {slot + 1} carries tag {seats[slot]}, which is not on the launcher's list", this);
            }
        }

        private void Update()
        {
            if (spawner == null || Time.unscaledTime < nextCheck) return;

            nextCheck = Time.unscaledTime + CheckSeconds;
            ReportSeats();
            ShowNames();
        }

        // Slot 0 is Player 1. Only a tag on the floor now counts: a player without a tag, off the
        // launcher's list, out of the locked round or with a lost signal (all hidden) sits empty (-1),
        // because the launcher refuses START while it sees a seated tag it has no name for.
        private void ReportSeats()
        {
            int[] now = new int[spawner.SpawnedPlayers.Count];
            for (int slot = 0; slot < now.Length; slot++) now[slot] = SeatedTagOf(slot + 1);
            if (now.SequenceEqual(seats)) return;

            seats = now;
            FortalArenaPlayers.SetSeats(seats);
            Debug.Log($"[ArenaPlayerNames] Seats by player: {string.Join(", ", seats)}", this);
            WarnAboutUnknownSeats();
        }

        private void ShowNames()
        {
            if (spawner == null || scoreTags == null) return;

            foreach (PlayerScoreTag tag in scoreTags)
            {
                if (tag != null) tag.SetPlayerName(ShownNameOf(tag.PlayerNumber));
            }
        }

        // "" when the player has no customer. An emoji-only name reads "Player1", "Player2", ... here too
        // while the player's signal is lost and the seat is therefore empty.
        private string ShownNameOf(int playerId)
        {
            int tagId = TagOf(playerId);
            if (!FortalArenaPlayers.TryGetByTag(tagId, out _)) return "";
            return FortalArenaPlayers.LabelForTag(tagId, "Player" + playerId);
        }

        private int SeatedTagOf(int playerId)
        {
            if (!spawner.TryGetPlayer(playerId, out UWBPlayerController player)) return UWBPlayerController.NoTag;
            return player.gameObject.activeInHierarchy && spawner.IsListedPlayer(player) ? player.TagId : UWBPlayerController.NoTag;
        }

        private int TagOf(int playerId)
        {
            return spawner.TryGetPlayer(playerId, out UWBPlayerController player) ? player.TagId : UWBPlayerController.NoTag;
        }
    }
}
