using UnityEngine;
using Fusion;

namespace Kurukshetra.Combat
{
    // ─────────────────────────────────────────────────────────────────
    // BASE CLASS
    // ─────────────────────────────────────────────────────────────────
    /// <summary>
    /// Abstract base for all character classes. Override to define
    /// class-specific stats, abilities, and ultimates.
    /// </summary>
    public abstract class CharacterClass : NetworkBehaviour
    {
        public abstract string ClassName { get; }
        public abstract ClassType Type { get; }

        public abstract int GetMaxHealth();
        public abstract int GetBaseArmor();
        public abstract int GetBaseDamage();
        public abstract float GetAttackCooldown();
        public abstract float GetAbilityCooldown();
        public abstract float GetUltimateCooldown();

        public abstract void UseAbility(CombatSystem combat);
        public abstract void UseUltimate(CombatSystem combat);
    }

    public enum ClassType { Archer, GadaWarrior, SpearMaster, Support, Commander }

    // ─────────────────────────────────────────────────────────────────
    // ARCHER CLASS — Arjuna Style
    // ─────────────────────────────────────────────────────────────────
    public class ArcherClass : CharacterClass
    {
        [Header("Archer — Arjuna Style")]
        [SerializeField] private NetworkPrefabRef multiArrowPrefab;
        [SerializeField] private NetworkPrefabRef agneyastraPrefab;
        [SerializeField] private int multiArrowCount = 5;
        [SerializeField] private float multiArrowSpread = 15f;

        public override string ClassName => "Arjuna's Archer";
        public override ClassType Type => ClassType.Archer;
        public override int GetMaxHealth() => 380;
        public override int GetBaseArmor() => 30;
        public override int GetBaseDamage() => 65;
        public override float GetAttackCooldown() => 0.6f;
        public override float GetAbilityCooldown() => 8f;
        public override float GetUltimateCooldown() => 60f;

        /// <summary>Ability: Gandiva Release — fan of 5 arrows.</summary>
        public override void UseAbility(CombatSystem combat)
        {
            if (!Object.HasStateAuthority) return;
            for (int i = 0; i < multiArrowCount; i++)
            {
                float angle = (i - multiArrowCount / 2f) * multiArrowSpread;
                Quaternion rotation = Quaternion.AngleAxis(angle, Vector3.up) * transform.rotation;
                Runner.Spawn(multiArrowPrefab, transform.position + transform.forward, rotation,
                    Object.InputAuthority, (_, obj) =>
                    {
                        obj.GetComponent<ArrowProjectile>()?.Initialize(40, 45f, 9.8f, false,
                            Object.InputAuthority, GetComponent<Player.PlayerController>().PlayerTeam);
                    });
            }
        }

        /// <summary>Ultimate: Agneyastra — fire explosion AOE Astra.</summary>
        public override void UseUltimate(CombatSystem combat)
        {
            if (!Object.HasStateAuthority) return;
            Runner.Spawn(agneyastraPrefab, transform.position + transform.forward * 2f,
                transform.rotation, Object.InputAuthority, (_, obj) =>
                {
                    var astra = obj.GetComponent<DivyaAstra>();
                    astra?.Initialize(200, 8f, Object.InputAuthority,
                        GetComponent<Player.PlayerController>().PlayerTeam);
                });
            combat.ModifyDharma(5f);
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // GADA WARRIOR CLASS — Bhima Style
    // ─────────────────────────────────────────────────────────────────
    public class GadaWarriorClass : CharacterClass
    {
        [Header("Gada Warrior — Bhima Style")]
        [SerializeField] private float groundSlamRadius = 5f;
        [SerializeField] private float chargeSpeed = 18f;
        [SerializeField] private float chargeDuration = 0.8f;

        public override string ClassName => "Bhima's Gada Warrior";
        public override ClassType Type => ClassType.GadaWarrior;
        public override int GetMaxHealth() => 700;
        public override int GetBaseArmor() => 80;
        public override int GetBaseDamage() => 90;
        public override float GetAttackCooldown() => 0.9f;
        public override float GetAbilityCooldown() => 10f;
        public override float GetUltimateCooldown() => 75f;

        private float _chargeTimer;
        private bool _isCharging;

        /// <summary>Ability: Gada Slam — AOE ground pound.</summary>
        public override void UseAbility(CombatSystem combat)
        {
            if (!Object.HasStateAuthority) return;
            Collider[] hits = Physics.OverlapSphere(transform.position, groundSlamRadius,
                LayerMask.GetMask("Player"));
            foreach (var col in hits)
            {
                var target = col.GetComponent<CombatSystem>();
                if (target != null && col.transform != transform)
                {
                    target.TakeDamage(150, Object.InputAuthority);
                    // Apply knockback
                    Vector3 dir = (col.transform.position - transform.position).normalized;
                    col.GetComponent<CharacterController>()?.Move(dir * 6f);
                }
            }
            RPC_PlaySlamEffect();
        }

        /// <summary>Ultimate: Vrukodara Fury — berserker charge.</summary>
        public override void UseUltimate(CombatSystem combat)
        {
            if (!Object.HasStateAuthority) return;
            _isCharging = true;
            _chargeTimer = chargeDuration;
            // Temporarily boost stats
            StartCoroutine(BerserkerFury(combat));
        }

        private System.Collections.IEnumerator BerserkerFury(CombatSystem combat)
        {
            // Simulate via repeated checks during fury
            float furyDuration = 8f;
            float elapsed = 0f;
            while (elapsed < furyDuration)
            {
                elapsed += Time.deltaTime;
                // Deal damage to nearby enemies
                Collider[] hits = Physics.OverlapSphere(transform.position, 3f, LayerMask.GetMask("Player"));
                foreach (var col in hits)
                {
                    var target = col.GetComponent<CombatSystem>();
                    if (target != null && col.transform != transform)
                        target.TakeDamage(20, Object.InputAuthority);
                }
                yield return new WaitForSeconds(0.5f);
            }
            combat.ModifyDharma(-5f); // Berserker rage reduces dharma
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlaySlamEffect() => VFXManager.Instance?.PlayGroundSlam(transform.position);
    }

    // ─────────────────────────────────────────────────────────────────
    // SPEAR MASTER CLASS — Karna Style
    // ─────────────────────────────────────────────────────────────────
    public class SpearMasterClass : CharacterClass
    {
        [Header("Spear Master — Karna Style")]
        [SerializeField] private NetworkPrefabRef spearThrowPrefab;
        [SerializeField] private NetworkPrefabRef shaktiPrefab;

        public override string ClassName => "Karna's Spear Master";
        public override ClassType Type => ClassType.SpearMaster;
        public override int GetMaxHealth() => 550;
        public override int GetBaseArmor() => 60;
        public override int GetBaseDamage() => 80;
        public override float GetAttackCooldown() => 0.7f;
        public override float GetAbilityCooldown() => 9f;
        public override float GetUltimateCooldown() => 70f;

        /// <summary>Ability: Spear Throw — piercing projectile.</summary>
        public override void UseAbility(CombatSystem combat)
        {
            if (!Object.HasStateAuthority) return;
            Runner.Spawn(spearThrowPrefab, transform.position + transform.forward,
                transform.rotation, Object.InputAuthority, (_, obj) =>
                {
                    obj.GetComponent<ArrowProjectile>()?.Initialize(120, 35f, 5f, true,
                        Object.InputAuthority,
                        GetComponent<Player.PlayerController>().PlayerTeam);
                });
        }

        /// <summary>Ultimate: Shakti — guaranteed kill on single target (one-time use per match).</summary>
        public override void UseUltimate(CombatSystem combat)
        {
            if (!Object.HasStateAuthority) return;
            // Lock onto nearest enemy and deal massive damage
            Collider[] hits = Physics.OverlapSphere(transform.position, 30f, LayerMask.GetMask("Player"));
            float nearest = float.MaxValue;
            CombatSystem target = null;

            foreach (var col in hits)
            {
                var tc = col.GetComponent<Player.PlayerController>();
                if (tc != null && tc.PlayerTeam != GetComponent<Player.PlayerController>().PlayerTeam)
                {
                    float dist = Vector3.Distance(transform.position, col.transform.position);
                    if (dist < nearest) { nearest = dist; target = col.GetComponent<CombatSystem>(); }
                }
            }

            target?.TakeDamage(9999, Object.InputAuthority); // Instakill
            combat.ModifyDharma(-15f); // Adharmic sacrifice
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // SUPPORT CLASS — Krishna-Inspired
    // ─────────────────────────────────────────────────────────────────
    public class SupportClass : CharacterClass
    {
        [Header("Support — Krishna Inspired")]
        [SerializeField] private float healAura = 8f;
        [SerializeField] private int healAmount = 30;
        [SerializeField] private float sudarshanaRadius = 12f;

        public override string ClassName => "Krishna's Guide";
        public override ClassType Type => ClassType.Support;
        public override int GetMaxHealth() => 450;
        public override int GetBaseArmor() => 45;
        public override int GetBaseDamage() => 45;
        public override float GetAttackCooldown() => 0.5f;
        public override float GetAbilityCooldown() => 12f;
        public override float GetUltimateCooldown() => 90f;

        /// <summary>Ability: Divine Blessing — AOE team heal.</summary>
        public override void UseAbility(CombatSystem combat)
        {
            if (!Object.HasStateAuthority) return;
            Collider[] allies = Physics.OverlapSphere(transform.position, healAura, LayerMask.GetMask("Player"));
            foreach (var col in allies)
            {
                var ally = col.GetComponent<Player.PlayerController>();
                if (ally != null && ally.PlayerTeam == GetComponent<Player.PlayerController>().PlayerTeam)
                    col.GetComponent<CombatSystem>()?.AddHealth(healAmount);
            }
            combat.ModifyDharma(10f); // Healing boosts dharma
        }

        /// <summary>Ultimate: Vishwaroopa — reveal all enemies + team damage boost for 15s.</summary>
        public override void UseUltimate(CombatSystem combat)
        {
            if (!Object.HasStateAuthority) return;
            Collider[] allies = Physics.OverlapSphere(transform.position, sudarshanaRadius, LayerMask.GetMask("Player"));
            foreach (var col in allies)
            {
                var ally = col.GetComponent<Player.PlayerController>();
                if (ally != null && ally.PlayerTeam == GetComponent<Player.PlayerController>().PlayerTeam)
                    col.GetComponent<CombatSystem>()?.ModifyDharma(20f);
            }
            RPC_ActivateVishwaroopa();
            combat.ModifyDharma(25f);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_ActivateVishwaroopa() => UIManager.Instance?.ShowWorldEffect("Vishwaroopa");
    }

    // ─────────────────────────────────────────────────────────────────
    // COMMANDER CLASS — Duryodhana Type
    // ─────────────────────────────────────────────────────────────────
    public class CommanderClass : CharacterClass
    {
        [Header("Commander — Duryodhana Type")]
        [SerializeField] private float warCryRadius = 20f;

        public override string ClassName => "Duryodhana's Commander";
        public override ClassType Type => ClassType.Commander;
        public override int GetMaxHealth() => 800;
        public override int GetBaseArmor() => 100;
        public override int GetBaseDamage() => 75;
        public override float GetAttackCooldown() => 0.8f;
        public override float GetAbilityCooldown() => 15f;
        public override float GetUltimateCooldown() => 80f;

        private bool _isShieldActive;

        /// <summary>Ability: Iron Will — absorb next 200 damage.</summary>
        public override void UseAbility(CombatSystem combat)
        {
            if (!Object.HasStateAuthority) return;
            _isShieldActive = true;
            // Shield handled in CombatSystem.TakeDamage via Commander override
            StartCoroutine(DeactivateShield(8f));
            RPC_ShowShieldVFX(true);
        }

        /// <summary>Ultimate: Kaurava War Cry — team-wide armor buff + fear debuff to enemies.</summary>
        public override void UseUltimate(CombatSystem combat)
        {
            if (!Object.HasStateAuthority) return;
            Collider[] nearby = Physics.OverlapSphere(transform.position, warCryRadius, LayerMask.GetMask("Player"));
            foreach (var col in nearby)
            {
                var pc = col.GetComponent<Player.PlayerController>();
                var cs = col.GetComponent<CombatSystem>();
                if (pc == null || cs == null) continue;

                if (pc.PlayerTeam == GetComponent<Player.PlayerController>().PlayerTeam)
                    cs.ModifyDharma(15f); // Inspire allies
                else
                    cs.TakeDamage(50, Object.InputAuthority); // Fear debuff damage
            }
        }

        private System.Collections.IEnumerator DeactivateShield(float duration)
        {
            yield return new WaitForSeconds(duration);
            _isShieldActive = false;
            RPC_ShowShieldVFX(false);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_ShowShieldVFX(bool active) => VFXManager.Instance?.ToggleShield(gameObject, active);
    }
}
