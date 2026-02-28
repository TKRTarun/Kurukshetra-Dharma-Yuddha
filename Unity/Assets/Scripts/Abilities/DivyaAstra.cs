using UnityEngine;
using Fusion;
using Kurukshetra.Player;

namespace Kurukshetra.Combat
{
    /// <summary>
    /// Divya Astra — AOE divine weapon with expanding explosion.
    /// Used by archers and support classes for their ultimates.
    /// </summary>
    public class DivyaAstra : NetworkBehaviour
    {
        [SerializeField] private ParticleSystem chargeEffect;
        [SerializeField] private ParticleSystem explosionEffect;
        [SerializeField] private AudioSource explosionAudio;
        [SerializeField] private float expansionSpeed = 15f;

        [Networked] private int Damage { get; set; }
        [Networked] private float Radius { get; set; }
        [Networked] private PlayerRef Shooter { get; set; }
        [Networked] private Team ShooterTeam { get; set; }
        [Networked] private TickTimer ExplosionTimer { get; set; }
        [Networked] private NetworkBool HasExploded { get; set; }

        private float _currentRadius;
        private bool _hasDealtDamage;

        public void Initialize(int damage, float radius, PlayerRef shooter, Team shooterTeam)
        {
            Damage = damage;
            Radius = radius;
            Shooter = shooter;
            ShooterTeam = shooterTeam;
            ExplosionTimer = TickTimer.CreateFromSeconds(Runner, 2.5f); // charge time
        }

        public override void Spawned()
        {
            chargeEffect?.Play();
        }

        public override void FixedUpdateNetwork()
        {
            if (HasExploded) return;

            if (ExplosionTimer.Expired(Runner))
            {
                Explode();
            }
        }

        private void Explode()
        {
            if (!Object.HasStateAuthority || HasExploded) return;
            HasExploded = true;

            // Deal damage to all enemies in radius
            Collider[] hits = Physics.OverlapSphere(transform.position, Radius, LayerMask.GetMask("Player"));
            foreach (var col in hits)
            {
                var pc = col.GetComponent<PlayerController>();
                var cs = col.GetComponent<CombatSystem>();
                if (pc != null && cs != null && pc.PlayerTeam != ShooterTeam)
                {
                    // Damage falloff by distance
                    float dist = Vector3.Distance(transform.position, col.transform.position);
                    float falloff = 1f - Mathf.Clamp01(dist / Radius);
                    int finalDamage = Mathf.RoundToInt(Damage * (0.4f + falloff * 0.6f));
                    cs.TakeDamage(finalDamage, Shooter);
                }
            }

            RPC_PlayExplosion();

            // Despawn after effect
            TickTimer despawn = TickTimer.CreateFromSeconds(Runner, 3f);
            Runner.StartTimer(3f, () => Runner.Despawn(Object));
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlayExplosion()
        {
            chargeEffect?.Stop();
            explosionEffect?.Play();
            explosionAudio?.Play();
            // Camera shake for everyone nearby
            if (Vector3.Distance(Camera.main.transform.position, transform.position) < 30f)
                CameraShake.Instance?.ShakeCamera(0.5f, 1f);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1, 0.4f, 0, 0.3f);
            Gizmos.DrawSphere(transform.position, Radius);
        }
    }
}
