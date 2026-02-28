using UnityEngine;
using UnityEngine.InputSystem;
using Fusion;

namespace Kurukshetra.Player
{
    /// <summary>
    /// Collects local player input and feeds it into Photon Fusion's input system.
    /// </summary>
    public class PlayerInputHandler : MonoBehaviour, INetworkRunnerCallbacks
    {
        private PlayerInputData _inputData;
        private Vector2 _moveInput;
        private Vector2 _lookInput;
        private bool _jumpPressed;
        private bool _dodgePressed;
        private bool _attackPressed;
        private bool _heavyAttackPressed;
        private bool _abilityPressed;
        private bool _ultimatePressed;
        private bool _isSprinting;

        // Input Actions (New Input System)
        private PlayerInputActions _inputActions;

        private void Awake()
        {
            _inputActions = new PlayerInputActions();
        }

        private void OnEnable()
        {
            _inputActions.Enable();
            _inputActions.Gameplay.Move.performed += ctx => _moveInput = ctx.ReadValue<Vector2>();
            _inputActions.Gameplay.Move.canceled += ctx => _moveInput = Vector2.zero;
            _inputActions.Gameplay.Look.performed += ctx => _lookInput = ctx.ReadValue<Vector2>();
            _inputActions.Gameplay.Jump.performed += ctx => _jumpPressed = true;
            _inputActions.Gameplay.Dodge.performed += ctx => _dodgePressed = true;
            _inputActions.Gameplay.Attack.performed += ctx => _attackPressed = true;
            _inputActions.Gameplay.HeavyAttack.performed += ctx => _heavyAttackPressed = true;
            _inputActions.Gameplay.Ability.performed += ctx => _abilityPressed = true;
            _inputActions.Gameplay.Ultimate.performed += ctx => _ultimatePressed = true;
            _inputActions.Gameplay.Sprint.started += ctx => _isSprinting = true;
            _inputActions.Gameplay.Sprint.canceled += ctx => _isSprinting = false;
        }

        private void OnDisable()
        {
            _inputActions.Disable();
        }

        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
            _inputData = new PlayerInputData
            {
                MoveDirection = _moveInput,
                LookDirection = _lookInput,
                JumpPressed = _jumpPressed,
                DodgePressed = _dodgePressed,
                AttackPressed = _attackPressed,
                HeavyAttackPressed = _heavyAttackPressed,
                AbilityPressed = _abilityPressed,
                UltimatePressed = _ultimatePressed,
                IsSprinting = _isSprinting
            };

            input.Set(_inputData);

            // Reset one-frame inputs
            _jumpPressed = false;
            _dodgePressed = false;
            _attackPressed = false;
            _heavyAttackPressed = false;
            _abilityPressed = false;
            _ultimatePressed = false;
        }

        // Required INetworkRunnerCallbacks (no-op stubs)
        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) { }
        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) { }
        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason) { }
        public void OnConnectedToServer(NetworkRunner runner) { }
        public void OnDisconnectedFromServer(NetworkRunner runner) { }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessage message) { }
        public void OnSessionListUpdated(NetworkRunner runner, System.Collections.Generic.List<SessionInfo> sessionList) { }
        public void OnCustomAuthenticationResponse(NetworkRunner runner, System.Collections.Generic.Dictionary<string, object> data) { }
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, System.ArraySegment<byte> data) { }
        public void OnSceneLoadDone(NetworkRunner runner) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }
    }

    /// <summary>
    /// Networked input struct - synced every tick to server.
    /// </summary>
    public struct PlayerInputData : INetworkInput
    {
        public Vector2 MoveDirection;
        public Vector2 LookDirection;
        public NetworkBool JumpPressed;
        public NetworkBool DodgePressed;
        public NetworkBool AttackPressed;
        public NetworkBool HeavyAttackPressed;
        public NetworkBool AbilityPressed;
        public NetworkBool UltimatePressed;
        public NetworkBool IsSprinting;
    }
}
