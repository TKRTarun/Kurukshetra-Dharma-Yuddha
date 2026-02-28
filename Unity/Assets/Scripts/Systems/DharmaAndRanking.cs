using UnityEngine;
using Fusion;
using System.Collections;
using Kurukshetra.Player;

namespace Kurukshetra.Systems
{
    // ─────────────────────────────────────────────────────────────────
    // DHARMA SYSTEM — Real-time moral alignment tracker
    // ─────────────────────────────────────────────────────────────────
    /// <summary>
    /// Tracks and applies Dharma effects to a player.
    /// Wired into CombatSystem for damage modifiers.
    /// </summary>
    public class DharmaSystem : NetworkBehaviour
    {
        [Header("Dharma Config")]
        [SerializeField] private float dharmaDecayRate = 0.5f; // per minute
        [SerializeField] private float highDharmaThreshold = 70f;
        [SerializeField] private float lowDharmaThreshold = 30f;

        [Networked] public float DharmaPoints { get; set; } = 50f;
        [Networked] public DharmaState CurrentState { get; private set; }

        // Particle effects based on dharma level
        [SerializeField] private ParticleSystem highDharmaAura;
        [SerializeField] private ParticleSystem lowDharmaAura;

        private float _decayTimer;
        private Combat.CombatSystem _combat;

        public override void Spawned()
        {
            _combat = GetComponent<Combat.CombatSystem>();
            DharmaPoints = 50f;
        }

        public override void FixedUpdateNetwork()
        {
            if (!Object.HasStateAuthority) return;

            // Natural decay toward neutral (50)
            _decayTimer += Runner.DeltaTime;
            if (_decayTimer >= 60f)
            {
                _decayTimer = 0f;
                if (DharmaPoints > 50f) DharmaPoints -= dharmaDecayRate;
                else if (DharmaPoints < 50f) DharmaPoints += dharmaDecayRate;
            }

            DharmaState newState = DharmaPoints >= highDharmaThreshold ? DharmaState.High
                : DharmaPoints <= lowDharmaThreshold ? DharmaState.Low
                : DharmaState.Neutral;

            if (newState != CurrentState)
            {
                CurrentState = newState;
                RPC_OnDharmaStateChanged(newState);
            }
        }

        public void AddDharma(float amount, DharmaEventType eventType)
        {
            if (!Object.HasStateAuthority) return;
            DharmaPoints = Mathf.Clamp(DharmaPoints + amount, 0f, 100f);
            LogDharmaEvent(eventType, amount);
        }

        public void RemoveDharma(float amount, DharmaEventType eventType)
        {
            if (!Object.HasStateAuthority) return;
            DharmaPoints = Mathf.Clamp(DharmaPoints - amount, 0f, 100f);
            LogDharmaEvent(eventType, -amount);
        }

        public float GetDamageMultiplier()
        {
            return CurrentState switch
            {
                DharmaState.High => 1.15f,
                DharmaState.Low => 0.90f,
                _ => 1.00f
            };
        }

        public float GetUltimateCostMultiplier()
        {
            return CurrentState switch
            {
                DharmaState.High => 0.8f,   // 20% cheaper
                DharmaState.Low => 1.3f,    // 30% more expensive
                _ => 1.0f
            };
        }

        private void LogDharmaEvent(DharmaEventType eventType, float delta)
        {
            Debug.Log($"[Dharma] {eventType}: {(delta > 0 ? "+" : "")}{delta:F1} → {DharmaPoints:F1}");
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
        private void RPC_OnDharmaStateChanged(DharmaState newState)
        {
            // Visual feedback on state change
            switch (newState)
            {
                case DharmaState.High:
                    highDharmaAura?.Play();
                    lowDharmaAura?.Stop();
                    UI.UIManager.Instance?.ShowFloatingMessage("⚡ HIGH DHARMA — Power Awakened!");
                    break;
                case DharmaState.Low:
                    lowDharmaAura?.Play();
                    highDharmaAura?.Stop();
                    UI.UIManager.Instance?.ShowFloatingMessage("💀 LOW DHARMA — Adharma Weakens You");
                    break;
                default:
                    highDharmaAura?.Stop();
                    lowDharmaAura?.Stop();
                    break;
            }
        }
    }

    public enum DharmaState { Low, Neutral, High }

    public enum DharmaEventType
    {
        EnemyKill, TeamKill, AllyHeal, Assist,
        UltimateUsed, CommanderKill, ObjectiveCaptured,
        MatchWin, SaktiUsed
    }

    // ─────────────────────────────────────────────────────────────────
    // RANKING SYSTEM — Matchmaking Rating (MMR) Calculator
    // ─────────────────────────────────────────────────────────────────
    public static class RankingSystem
    {
        public enum Rank
        {
            Soldier = 0,    // 0–1199
            Warrior = 1,    // 1200–1499
            Kshatriya = 2,  // 1500–1999
            Maharathi = 3,  // 2000–2799
            Chakravyuha = 4,// 2800–3499
            Maharaja = 5    // 3500+
        }

        private static readonly int[] RankThresholds = { 0, 1200, 1500, 2000, 2800, 3500 };

        public static Rank GetRank(int rankPoints)
        {
            for (int i = RankThresholds.Length - 1; i >= 0; i--)
                if (rankPoints >= RankThresholds[i]) return (Rank)i;
            return Rank.Soldier;
        }

        public static int CalculateRankPointChange(
            bool won, int kills, int deaths, int assists,
            float dharmaScore, int teamKills, Rank playerRank, Rank averageEnemyRank)
        {
            // Base win/loss
            int baseChange = won ? 25 : -18;

            // Performance bonus
            float kda = deaths > 0 ? (kills + assists * 0.5f) / deaths : kills + assists;
            int performanceBonus = Mathf.Clamp(Mathf.RoundToInt(kda * 2f), -10, 15);

            // Dharma bonus/penalty
            int dharmaModifier = dharmaScore >= 70f ? 5 : dharmaScore <= 30f ? -5 : 0;

            // Team kill penalty
            int teamKillPenalty = -teamKills * 15;

            // MMR balancing (beating stronger opponents = more points)
            int rankDiff = (int)averageEnemyRank - (int)playerRank;
            int rankBonus = rankDiff * 3; // +3 per rank tier above yours

            int total = baseChange + performanceBonus + dharmaModifier + teamKillPenalty + rankBonus;
            return Mathf.Clamp(total, won ? 5 : -35, won ? 50 : -5);
        }

        public static string GetRankDisplayName(Rank rank)
        {
            return rank switch
            {
                Rank.Soldier => "🛡️ Sainik (Soldier)",
                Rank.Warrior => "⚔️ Yodha (Warrior)",
                Rank.Kshatriya => "🏹 Kshatriya",
                Rank.Maharathi => "🔥 Maharathi",
                Rank.Chakravyuha => "🌀 Chakravyuha Master",
                Rank.Maharaja => "👑 Maharaja",
                _ => "Unknown"
            };
        }

        public static Color GetRankColor(Rank rank)
        {
            return rank switch
            {
                Rank.Soldier => new Color(0.6f, 0.6f, 0.6f),
                Rank.Warrior => new Color(0.2f, 0.8f, 0.2f),
                Rank.Kshatriya => new Color(0.2f, 0.6f, 1f),
                Rank.Maharathi => new Color(0.8f, 0.2f, 0.8f),
                Rank.Chakravyuha => new Color(1f, 0.6f, 0.1f),
                Rank.Maharaja => new Color(1f, 0.85f, 0f),
                _ => Color.white
            };
        }
    }
}
