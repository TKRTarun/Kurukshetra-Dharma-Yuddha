using UnityEngine;
using Fusion;
using System.Collections;

namespace Kurukshetra.Player
{
    /// <summary>
    /// Server-authoritative player controller using Photon Fusion.
    /// Handles third-person movement, sprint, dodge, and jump.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(NetworkObject))]
    public class PlayerController : NetworkBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float walkSpeed = 5f;
        [SerializeField] private float sprintSpeed = 9f;
        [SerializeField] private float jumpForce = 8f;
        [SerializeField] private float gravity = -20f;
        [SerializeField] private float rotationSpeed = 720f;

        [Header("Dodge Settings")]
        [SerializeField] private float dodgeDistance = 4f;
        [SerializeField] private float dodgeDuration = 0.3f;
        [SerializeField] private float dodgeCooldown = 1.5f;

        [Header("Camera")]
        [SerializeField] private Transform cameraFollowTarget;

        // Networked properties
        [Networked] private Vector3 NetworkedPosition { get; set; }
        [Networked] private Quaternion NetworkedRotation { get; set; }
        [Networked] private NetworkBool IsGrounded { get; set; }
        [Networked] private NetworkBool IsSprinting { get; set; }
        [Networked] private NetworkBool IsDodging { get; set; }
        [Networked] public NetworkBool IsAlive { get; set; } = true;
        [Networked] public Team PlayerTeam { get; set; }

        // Components
        private CharacterController _characterController;
        private Animator _animator;
        private NetworkMecanimAnimator _networkAnimator;

        // State
        private Vector3 _velocity;
        private float _dodgeCooldownTimer;
        private bool _isDodging;
        private Vector3 _dodgeDirection;
        private float _dodgeTimer;

        // Animation hashes
        private static readonly int AnimSpeed = Animator.StringToHash("Speed");
        private static readonly int AnimJump = Animator.StringToHash("Jump");
        private static readonly int AnimDodge = Animator.StringToHash("Dodge");
        private static readonly int AnimGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int AnimDead = Animator.StringToHash("IsDead");

        public override void Spawned()
        {
            _characterController = GetComponent<CharacterController>();
            _animator = GetComponentInChildren<Animator>();
            _networkAnimator = GetComponent<NetworkMecanimAnimator>();

            IsAlive = true;

            if (HasInputAuthority)
            {
                // Setup camera for local player
                CameraManager.Instance?.SetFollowTarget(cameraFollowTarget);
                GetComponent<PlayerInputHandler>().enabled = true;
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (!IsAlive) return;

            if (GetInput(out PlayerInputData input))
            {
                HandleMovement(input);
                HandleDodge(input);
                HandleJump(input);
            }

            ApplyGravity();
            SyncNetworkState();
        }

        private void HandleMovement(PlayerInputData input)
        {
            if (_isDodging) return;

            Vector3 moveDirection = new Vector3(input.MoveDirection.x, 0, input.MoveDirection.y);
            moveDirection = Quaternion.Euler(0, Camera.main?.transform.eulerAngles.y ?? 0, 0) * moveDirection;
            moveDirection.Normalize();

            IsSprinting = input.IsSprinting && moveDirection.magnitude > 0.1f;
            float currentSpeed = IsSprinting ? sprintSpeed : walkSpeed;

            if (moveDirection.magnitude > 0.1f)
            {
                // Smooth rotation
                Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, targetRotation,
                    rotationSpeed * Runner.DeltaTime
                );
            }

            Vector3 motion = moveDirection * currentSpeed * Runner.DeltaTime;
            _characterController.Move(motion);

            // Update animation
            float animSpeed = moveDirection.magnitude * (IsSprinting ? 2f : 1f);
            _animator?.SetFloat(AnimSpeed, animSpeed, 0.1f, Runner.DeltaTime);
        }

        private void HandleDodge(PlayerInputData input)
        {
            _dodgeCooldownTimer -= Runner.DeltaTime;

            if (_isDodging)
            {
                _dodgeTimer -= Runner.DeltaTime;
                float dodgeSpeed = (dodgeDistance / dodgeDuration);
                _characterController.Move(_dodgeDirection * dodgeSpeed * Runner.DeltaTime);

                if (_dodgeTimer <= 0)
                {
                    _isDodging = false;
                    IsDodging = false;
                }
                return;
            }

            if (input.DodgePressed && _dodgeCooldownTimer <= 0)
            {
                Vector3 dodgeDir = new Vector3(input.MoveDirection.x, 0, input.MoveDirection.y);
                if (dodgeDir.magnitude < 0.1f) dodgeDir = transform.forward;
                dodgeDir = Quaternion.Euler(0, Camera.main?.transform.eulerAngles.y ?? 0, 0) * dodgeDir;
                dodgeDir.Normalize();

                _dodgeDirection = dodgeDir;
                _dodgeTimer = dodgeDuration;
                _dodgeCooldownTimer = dodgeCooldown;
                _isDodging = true;
                IsDodging = true;

                _networkAnimator?.SetTrigger(AnimDodge);
            }
        }

        private void HandleJump(PlayerInputData input)
        {
            IsGrounded = _characterController.isGrounded;
            _animator?.SetBool(AnimGrounded, IsGrounded);

            if (IsGrounded && _velocity.y < 0)
                _velocity.y = -2f;

            if (input.JumpPressed && IsGrounded)
            {
                _velocity.y = Mathf.Sqrt(jumpForce * -2f * gravity);
                _networkAnimator?.SetTrigger(AnimJump);
            }
        }

        private void ApplyGravity()
        {
            _velocity.y += gravity * Runner.DeltaTime;
            _characterController.Move(_velocity * Runner.DeltaTime);
        }

        private void SyncNetworkState()
        {
            NetworkedPosition = transform.position;
            NetworkedRotation = transform.rotation;
        }

        public override void Render()
        {
            // Interpolation for non-authoritative clients
            if (!HasInputAuthority)
            {
                transform.position = Vector3.Lerp(transform.position, NetworkedPosition, Time.deltaTime * 20f);
                transform.rotation = Quaternion.Lerp(transform.rotation, NetworkedRotation, Time.deltaTime * 20f);
            }
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        public void RPC_OnDeath()
        {
            IsAlive = false;
            _animator?.SetBool(AnimDead, true);
            _characterController.enabled = false;
            GetComponent<CombatSystem>().enabled = false;
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        public void RPC_OnRespawn(Vector3 spawnPosition)
        {
            IsAlive = true;
            transform.position = spawnPosition;
            _animator?.SetBool(AnimDead, false);
            _characterController.enabled = true;
            GetComponent<CombatSystem>().enabled = true;
        }
    }

    public enum Team { Pandavas, Kauravas }
}
