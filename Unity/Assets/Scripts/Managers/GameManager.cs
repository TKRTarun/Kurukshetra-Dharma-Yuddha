using UnityEngine;
using Fusion;
using System.Collections.Generic;
using Kurukshetra.Player;

namespace Kurukshetra.Managers
{
    /// <summary>
    /// Central match manager. Tracks kills, timers, win conditions,
    /// and coordinates all networked game state.
    /// </summary>
    public class GameManager : NetworkBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Match Settings")]
        [SerializeField] private float matchDuration = 1500f; // 25 minutes
        [SerializeField] private int commanderKillsToWin = 1;

        // Networked match state
        [Networked] public int PandavasKills { get; private set; }
        [Networked] public int KauravKills { get; private set; }
        [Networked] public float MatchTimeRemaining { get; private set; }
        [Networked] public MatchState CurrentState { get; private set; }
        [Networked] public Team WinningTeam { get; private set; }
        [Networked] public NetworkBool PandavasBaseDestroyed { get; private set; }
        [Networked] public NetworkBool KauravBaseDestroyed { get; private set; }

        // Kill feed tracking
        private Dictionary<PlayerRef, PlayerStats> _playerStats = new();

        public override void Spawned()
        {
            if (Instance != null) { Runner.Despawn(Object); return; }
            Instance = this;

            if (Object.HasStateAuthority)
            {
                MatchTimeRemaining = matchDuration;
                CurrentState = MatchState.Countdown;
                StartCountdown();
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (!Object.HasStateAuthority) return;
            if (CurrentState != MatchState.InProgress) return;

            MatchTimeRemaining -= Runner.DeltaTime;

            if (MatchTimeRemaining <= 0)
            {
                EndMatch(DetermineWinnerByKills());
            }
        }

        private void StartCountdown()
        {
            Runner.StartTimer(10f, () =>
            {
                CurrentState = MatchState.InProgress;
                RPC_OnMatchStart();
            });
        }

        public void RegisterKill(PlayerRef killer, PlayerRef victim)
        {
            if (!Object.HasStateAuthority) return;

            var killerController = GetPlayerController(killer);
            var victimController = GetPlayerController(victim);
            if (killerController == null || victimController == null) return;

            // Don't count friendly fire (shouldn't happen but safety check)
            if (killerController.PlayerTeam == victimController.PlayerTeam) return;

            if (killerController.PlayerTeam == Team.Pandavas)
                PandavasKills++;
            else
                KauravKills++;

            // Update individual stats
            EnsurePlayerStats(killer);
            _playerStats[killer].Kills++;
            EnsurePlayerStats(victim);
            _playerStats[victim].Deaths++;

            // Dharma rewards
            var killerCombat = killerController.GetComponent<Combat.CombatSystem>();
            killerCombat?.ModifyDharma(8f);

            RPC_BroadcastKill(killer, victim);

            // Check commander kill win condition
            if (victimController.GetComponent<Combat.CommanderClass>() != null)
                CheckCommanderKill(killerController.PlayerTeam, victimController.PlayerTeam);
        }

        public void RegisterBaseDestroyed(Team destroyedTeam)
        {
            if (!Object.HasStateAuthority) return;
            if (destroyedTeam == Team.Pandavas) PandavasBaseDestroyed = true;
            else KauravBaseDestroyed = true;

            Team winner = destroyedTeam == Team.Pandavas ? Team.Kauravas : Team.Pandavas;
            EndMatch(winner);
        }

        private void CheckCommanderKill(Team killerTeam, Team victimTeam)
        {
            EndMatch(killerTeam);
        }

        private Team DetermineWinnerByKills()
        {
            if (PandavasKills > KauravKills) return Team.Pandavas;
            if (KauravKills > PandavasKills) return Team.Kauravas;
            return Team.Pandavas; // Tie goes to Pandavas (dharma wins)
        }

        private void EndMatch(Team winner)
        {
            if (CurrentState == MatchState.Ended) return;
            CurrentState = MatchState.Ended;
            WinningTeam = winner;

            // Send match results to backend
            MatchResultData result = new MatchResultData
            {
                PandavasKills = PandavasKills,
                KauravKills = KauravKills,
                WinningTeam = winner.ToString(),
                MatchDuration = matchDuration - MatchTimeRemaining,
                PlayerStats = SerializePlayerStats()
            };
            BackendService.Instance?.SubmitMatchResult(result);

            RPC_OnMatchEnd(winner);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_OnMatchStart()
        {
            UIManager.Instance?.ShowMatchStart();
            AudioManager.Instance?.PlayWarDrum();
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_OnMatchEnd(Team winner)
        {
            UIManager.Instance?.ShowMatchResult(winner);
            AudioManager.Instance?.PlayVictoryMusic(winner);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_BroadcastKill(PlayerRef killer, PlayerRef victim)
        {
            UIManager.Instance?.AddKillFeedEntry(killer, victim);
        }

        private Player.PlayerController GetPlayerController(PlayerRef playerRef)
        {
            foreach (var pc in FindObjectsOfType<Player.PlayerController>())
                if (pc.Object.InputAuthority == playerRef) return pc;
            return null;
        }

        private void EnsurePlayerStats(PlayerRef player)
        {
            if (!_playerStats.ContainsKey(player))
                _playerStats[player] = new PlayerStats { PlayerRef = player };
        }

        private List<PlayerStats> SerializePlayerStats()
        {
            var list = new List<PlayerStats>();
            foreach (var kvp in _playerStats) list.Add(kvp.Value);
            return list;
        }

        public PlayerStats GetPlayerStats(PlayerRef player)
        {
            _playerStats.TryGetValue(player, out var stats);
            return stats;
        }
    }

    public enum MatchState { Waiting, Countdown, InProgress, Ended }

    [System.Serializable]
    public class PlayerStats
    {
        public PlayerRef PlayerRef;
        public string PlayerId;
        public int Kills;
        public int Deaths;
        public int Assists;
        public float DharmaScore;
    }

    [System.Serializable]
    public class MatchResultData
    {
        public int PandavasKills;
        public int KauravKills;
        public string WinningTeam;
        public float MatchDuration;
        public List<PlayerStats> PlayerStats;
    }
}
