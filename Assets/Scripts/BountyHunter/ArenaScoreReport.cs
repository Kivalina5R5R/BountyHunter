using System.Collections.Generic;
using Fortal.Arena;
using Fortal.Players;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // Sends the final standings to the Fortal launcher as the result screen comes up: each player's
    // bounty by their UWB tag, in player order, with the winner starred. A player with no tag (as in
    // Simulation) is left out. It adds itself next to the score tags as the scene loads.
    // Console lines start with [ArenaScoreReport].
    public sealed class ArenaScoreReport : MonoBehaviour
    {
        private UWBPlayerSpawner spawner;
        private CharacterScoreTags scoreTags;
        private ResultScreen result;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var playerSpawner = FindFirstObjectByType<UWBPlayerSpawner>(FindObjectsInactive.Include);
            var tags = FindFirstObjectByType<CharacterScoreTags>(FindObjectsInactive.Include);
            var screen = FindFirstObjectByType<ResultScreen>(FindObjectsInactive.Include);
            if (playerSpawner == null || tags == null || screen == null)
            {
                Debug.LogWarning("[ArenaScoreReport] Needs the spawner, the score tags and the result screen: no scores go to the launcher");
                return;
            }

            if (!tags.TryGetComponent(out ArenaScoreReport report)) report = tags.gameObject.AddComponent<ArenaScoreReport>();
            report.Connect(playerSpawner, tags, screen);
        }

        private void Connect(UWBPlayerSpawner playerSpawner, CharacterScoreTags tags, ResultScreen screen)
        {
            spawner = playerSpawner;
            scoreTags = tags;
            result = screen;
            result.Showing += Report;
        }

        private void OnDestroy()
        {
            if (result != null) result.Showing -= Report;
        }

        private void Report()
        {
            List<ResultStanding> standings = scoreTags.Standings();
            if (standings.Count == 0) return;

            int winner = standings[0].Player;
            standings.Sort((a, b) => a.Player.CompareTo(b.Player));

            var tags = new List<int>();
            var scores = new List<int>();
            var wins = new List<bool>();
            foreach (ResultStanding standing in standings)
            {
                // A slot emptied on the launcher has nobody to credit, so it is left out.
                if (!spawner.TryGetPlayer(standing.Player, out UWBPlayerController player) || player.TagId <= 0) continue;
                if (!spawner.IsListedPlayer(player)) continue;

                tags.Add(player.TagId);
                scores.Add(standing.Score);
                wins.Add(standing.Player == winner);
            }

            if (tags.Count == 0)
            {
                Debug.Log("[ArenaScoreReport] No player has a UWB tag: no scores sent", this);
                return;
            }

            FortalArenaPlayers.ReportScoresByTag(tags.ToArray(), scores.ToArray(), wins.ToArray());
            Debug.Log($"[ArenaScoreReport] Scores sent for tags {string.Join(", ", tags)}", this);
        }
    }
}
