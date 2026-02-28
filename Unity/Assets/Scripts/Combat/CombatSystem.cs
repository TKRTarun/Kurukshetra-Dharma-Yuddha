using UnityEngine;
using Fusion;
using System.Collections;
using System.Collections.Generic;

namespace Kurukshetra.Combat
{
    /// <summary>
    /// Core combat system handling melee, ranged, and Astra attacks.
    /// Server-validated to prevent cheating.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class CombatSystem : NetworkBehaviour
    {
        [Header("Melee Settings")]
        [SerializeField] private float meleeRange = 2.5f;
        [SerializeField] private float meleeAngle = 120f;
        [SerializeField] private LayerMask enemyLayerMask;

        [Header("Ranged Settings")]
        [SerializeField] private Transform arrowSpawnPoint;
        [SerializeField] private NetworkPrefabRef arrowPrefab;
        [SerializeField] private float arrowSpeed = 40f;
        [SerializeField] private float arrowGravity = 9.8f;

        [Header("Combo System")]
        [SerializeField] private float comboWindow = 0.8f;
        [SerializeField] private int maxComboCount = 3;

        // Networked state
        [Networked] public int CurrentHealth { get; set; }
        [Networked] public int MaxHealth { get; set; }
        [Networked] public int CurrentArmor { get; set; }
        [Networked] public float DharmaPoints { get; set; }
        [Networked] private TickTimer AttackCooldown { get; set; }
        [Networked] private TickTimer AbilityCooldown { get; set; }
        [Networked] private TickTimer UltimateCooldown { get; set; }
        [Networked] private int ComboCount { get; set; }
        [Networked] private TickTimer ComboTimer { get; set; }

        // Character data
        private CharacterClass _characterClass;
        private Player.PlayerController _playerController;

        // Events
        public event System.Action<int, int> OnHealthChanged;   // current, max
        public event System.Action<int> OnDamageDealt;
        public event System.Action OnDeath;
        public event System.Action<int> OnComboHit;

        // Anti-cheat: server-side damage log
        private Dictionary<PlayerRef, float> _recentDamageTimestamps = new();

        public override void Spawned()
        {
            _characterClass = GetComponent<CharacterClass>();
            _playerController = GetComponent<Player.PlayerController>();

            if (Object.HasStateAuthority)
            {
                MaxHealth = _characterClass?.GetMaxHealth() ?? 500;
                CurrentHealth = MaxHealth;
                CurrentArmor = _characterClass?.GetBaseArmor() ?? 50;
                DharmaPoints = 50f; // Neutral start
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (!_playerController.IsAlive) return;

            if (GetInput(out Player.PlayerInputData input))
            {
                if (input.AttackPressed && AttackCooldown.ExpiredOrNotRunning(Runner))
                    ExecuteLightAttack();

                if (input.HeavyAttackPressed && AttackCooldown.ExpiredOrNotRunning(Runner))
                    ExecuteHeavyAttack();

                if (input.AbilityPressed && AbilityCooldown.ExpiredOrNotRunning(Runner))
                    ExecuteAbility();

                if (input.UltimatePressed && UltimateCooldown.ExpiredOrNotRunning(Runner))
                    ExecuteUltimate();
            }

            // Combo timeout
            if (!ComboTimer.ExpiredOrNotRunning(Runner))
                return;
            ComboCount = 0;
        }

        private void ExecuteLightAttack()
        {
            if (_characterClass is ArcherClass)
            {
                FireArrow(10, false);
            }
            else
            {
                MeleeAttack(GetComboDamage(), false);
            }

            ComboCount = ComboTimer.ExpiredOrNotRunning(Runner) ? 1 : Mathf.Min(ComboCount + 1, maxComboCount);
            ComboTimer = TickTimer.CreateFromSeconds(Runner, comboWindow);
            AttackCooldown = TickTimer.CreateFromSeconds(Runner, _characterClass?.GetAttackCooldown() ?? 0.4f);

            RPC_PlayAttackAnimation(ComboCount, false);
        }

        private void ExecuteHeavyAttack()
        {
            float heavyMultiplier = 2.2f + (ComboCount * 0.3f);
            if (_characterClass is ArcherClass)
                FireArrow(Mathf.RoundToInt(25 * heavyMultiplier), true);
            else
                MeleeAttack(Mathf.RoundToInt(GetComboDamage() * heavyMultiplier), true);

            ComboCount = 0;
            AttackCooldown = TickTimer.CreateFromSeconds(Runner, (_characterClass?.GetAttackCooldown() ?? 0.4f) * 1.8f);

            RPC_PlayAttackAnimation(0, true);
        }

        private void MeleeAttack(int damage, bool isHeavy)
        {
            if (!Object.HasStateAuthority) return;

            // Server-side hit detection
            Collider[] hitColliders = Physics.OverlapSphere(transform.position, meleeRange, enemyLayerMask);

            foreach (var col in hitColliders)
            {
                Vector3 dirToTarget = (col.transform.position - transform.position).normalized;
                float angle = Vector3.Angle(transform.forward, dirToTarget);

                if (angle <= meleeAngle * 0.5f)
                {
                    var targetCombat = col.GetComponent<CombatSystem>();
                    if (targetCombat != null && ValidateAttack(col.GetComponent<NetworkObject>()?.InputAuthority ?? default))
                    {
                        // Dharma modifier
                        int finalDamage = ApplyDharmaModifier(damage);
                        targetCombat.TakeDamage(finalDamage, Object.InputAuthority, isHeavy);
                        OnDamageDealt?.Invoke(finalDamage);
                    }
                }
            }
        }

        private void FireArrow(int damage, bool isPiercing)
        {
            if (!Object.HasStateAuthority) return;

            if (Runner.TrySpawnAsync(arrowPrefab, arrowSpawnPoint.position, arrowSpawnPoint.rotation,
                Object.InputAuthority, (runner, obj) =>
                {
                    var arrow = obj.GetComponent<ArrowProjectile>();
                    arrow.Initialize(damage, arrowSpeed, arrowGravity, isPiercing, Object.InputAuthority,
                        _playerController.PlayerTeam);
                }))
            {
                Debug.Log($"[CombatSystem] Arrow fired by {Object.InputAuthority}");
            }
        }

        private void ExecuteAbility()
        {
            if (_characterClass == null) return;
            _characterClass.UseAbility(this);
            AbilityCooldown = TickTimer.CreateFromSeconds(Runner, _characterClass.GetAbilityCooldown());
        }

        private void ExecuteUltimate()
        {
            if (_characterClass == null) return;
            if (DharmaPoints < 20f)
            {
                RPC_ShowMessage("Dharma too low to use Ultimate!");
                return;
            }
            _characterClass.UseUltimate(this);
            DharmaPoints -= 20f;
            UltimateCooldown = TickTimer.CreateFromSeconds(Runner, _characterClass.GetUltimateCooldown());
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        public void RPC_TakeDamage(int damage, Vector3 hitPoint)
        {
            // VFX, camera shake etc on all clients
            VFXManager.Instance?.PlayHitEffect(hitPoint);
            if (HasInputAuthority)
                CameraShake.Instance?.ShakeCamera(0.2f, 0.3f);
        }

        public void TakeDamage(int rawDamage, PlayerRef attacker, bool isHeavy = false)
        {
            if (!Object.HasStateAuthority) return;
            if (!_playerController.IsAlive) return;

            // Server-side armor calculation
            float armorReduction = CurrentArmor / (CurrentArmor + 100f);
            int finalDamage = Mathf.Max(1, Mathf.RoundToInt(rawDamage * (1f - armorReduction)));

            // Anti-cheat: validate damage frequency
            if (!ValidateIncomingDamage(attacker)) return;

            CurrentHealth = Mathf.Max(0, CurrentHealth - finalDamage);
            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);

            RPC_TakeDamage(finalDamage, transform.position);

            if (CurrentHealth <= 0)
                Die(attacker);
        }

        private void Die(PlayerRef killer)
        {
            if (!Object.HasStateAuthority) return;
            _playerController.IsAlive = false;

            // Notify killer for Dharma points
            GameManager.Instance?.RegisterKill(killer, Object.InputAuthority);

            _playerController.RPC_OnDeath();
            OnDeath?.Invoke();

            // Schedule respawn
            Runner.StartTimer(10f, () =>
            {
                Vector3 spawnPos = SpawnManager.Instance.GetTeamSpawnPoint(_playerController.PlayerTeam);
                CurrentHealth = MaxHealth;
                _playerController.RPC_OnRespawn(spawnPos);
            });
        }

        private int GetComboDamage()
        {
            int baseDamage = _characterClass?.GetBaseDamage() ?? 50;
            float comboMultiplier = 1f + (ComboCount * 0.15f);
            return Mathf.RoundToInt(baseDamage * comboMultiplier);
        }

        private int ApplyDharmaModifier(int damage)
        {
            // High dharma = +15% damage, Low dharma = -10% damage
            float dharmaMultiplier = DharmaPoints >= 70f ? 1.15f : DharmaPoints <= 30f ? 0.90f : 1f;
            return Mathf.RoundToInt(damage * dharmaMultiplier);
        }

        private bool ValidateAttack(PlayerRef target)
        {
            // Server-side: prevent attacking own team
            var targetController = FindObjectsOfType<Player.PlayerController>();
            foreach (var tc in targetController)
            {
                if (tc.Object.InputAuthority == target)
                    return tc.PlayerTeam != _playerController.PlayerTeam;
            }
            return false;
        }

        private bool ValidateIncomingDamage(PlayerRef attacker)
        {
            float now = Runner.SimulationTime;
            if (_recentDamageTimestamps.TryGetValue(attacker, out float lastTime))
            {
                if (now - lastTime < 0.1f) // Anti-cheat: too fast
                {
                    Debug.LogWarning($"[AntiCheat] Suspicious damage rate from {attacker}");
                    return false;
                }
            }
            _recentDamageTimestamps[attacker] = now;
            return true;
        }

        public void ModifyDharma(float delta) => DharmaPoints = Mathf.Clamp(DharmaPoints + delta, 0f, 100f);

        [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
        private void RPC_ShowMessage(string message) => UIManager.Instance?.ShowFloatingMessage(message);

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlayAttackAnimation(int comboIndex, bool isHeavy)
        {
            var animator = GetComponentInChildren<Animator>();
            if (isHeavy) animator?.SetTrigger("HeavyAttack");
            else animator?.SetInteger("ComboIndex", comboIndex);
        }

        public void AddHealth(int amount)
        {
            if (!Object.HasStateAuthority) return;
            CurrentHealth = Mathf.Min(CurrentHealth + amount, MaxHealth);
            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }
    }
}
