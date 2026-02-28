using UnityEngine;
using Fusion;
using Kurukshetra.Player;

namespace Kurukshetra.Combat
{
    /// <summary>
    /// Networked arrow projectile with arc trajectory and piercing support.
    /// </summary>
    public class ArrowProjectile : NetworkBehaviour
    {
        [SerializeField] private TrailRenderer trailRenderer;
        [SerializeField] private ParticleSystem hitParticles;
        [SerializeField] private float maxLifetime = 8f;

        [Networked] private int Damage { get; set; }
        [Networked] private float Speed { get; set; }
        [Networked] private float Gravity { get; set; }
        [Networked] private NetworkBool IsPiercing { get; set; }
        [Networked] private PlayerRef Shooter { get; set; }
        [Networked] private Team ShooterTeam { get; set; }
        [Networked] private TickTimer Lifetime { get; set; }

        private Vector3 _velocity;
        private bool _hasHit;

        public void Initialize(int damage, float speed, float gravity, bool isPiercing,
            PlayerRef shooter, Team shooterTeam)
        {
            Damage = damage;
            Speed = speed;
            Gravity = gravity;
            IsPiercing = isPiercing;
            Shooter = shooter;
            ShooterTeam = shooterTeam;
            _velocity = transform.forward * speed;
            Lifetime = TickTimer.CreateFromSeconds(Runner, maxLifetime);
        }

        public override void FixedUpdateNetwork()
        {
            if (_hasHit) return;

            if (Lifetime.Expired(Runner))
            {
                Runner.Despawn(Object);
                return;
            }

            // Physics simulation
            _velocity.y -= Gravity * Runner.DeltaTime;
            Vector3 nextPos = transform.position + _velocity * Runner.DeltaTime;

            // Aim arrow along velocity
            if (_velocity != Vector3.zero)
                transform.rotation = Quaternion.LookRotation(_velocity);

            // Server-side hit detection using lag-compensated raycast
            if (Object.HasStateAuthority)
            {
                var hitOptions = HitOptions.IncludePhysX | HitOptions.SubtickAccuracy;
                if (Runner.LagCompensation.Raycast(
                    transform.position, _velocity.normalized,
                    _velocity.magnitude * Runner.DeltaTime,
                    Shooter, out var hitInfo, ~0, hitOptions))
                {
                    OnHit(hitInfo);
                    if (!IsPiercing) return;
                }
            }

            transform.position = nextPos;
        }

        private void OnHit(LagCompensatedHit hit)
        {
            if (_hasHit && !IsPiercing) return;

            var targetCombat = hit.GameObject?.GetComponent<CombatSystem>();
            if (targetCombat != null)
            {
                var targetController = hit.GameObject?.GetComponent<Player.PlayerController>();
                if (targetController != null && targetController.PlayerTeam != ShooterTeam)
                {
                    targetCombat.TakeDamage(Damage, Shooter);
                    RPC_PlayHitEffect(hit.Point);
                }
            }
            else if (hit.GameObject != null && !hit.GameObject.CompareTag("Player"))
            {
                // Hit terrain/wall
                RPC_PlayHitEffect(hit.Point);
                _hasHit = true;
                Runner.Despawn(Object);
            }
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlayHitEffect(Vector3 position)
        {
            if (hitParticles != null)
            {
                hitParticles.transform.position = position;
                hitParticles.Play();
            }
            if (trailRenderer != null) trailRenderer.enabled = false;
        }
    }
}
