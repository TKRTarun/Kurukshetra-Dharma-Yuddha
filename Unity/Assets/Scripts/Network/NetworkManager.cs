using UnityEngine;
using Fusion;
using Fusion.Sockets;
using System.Collections.Generic;
using System.Threading.Tasks;
using Kurukshetra.Player;

namespace Kurukshetra.Network
{
    /// <summary>
    /// Handles Photon Fusion session creation, matchmaking, and lobby management.
    /// Supports 50-player sessions split into two teams.
    /// </summary>
    public class NetworkManager : MonoBehaviour, INetworkRunnerCallbacks
    {
        public static NetworkManager Instance { get; private set; }

        [Header("Network Config")]
        [SerializeField] private NetworkRunner runnerPrefab;
        [SerializeField] private NetworkPrefabRef playerPrefab;
        [SerializeField] private int maxPlayersPerSession = 50;
        [SerializeField] private int minPlayersToStart = 10;

        [Header("Spawn Points")]
        [SerializeField] private Transform[] pandavaSpawnPoints;
        [SerializeField] private Transform[] kauravaSpawnPoints;

        private NetworkRunner _runner;
        private int _pandavaCount = 0;
        private int _kauravaCount = 0;

        // Events
        public event System.Action<PlayerRef> OnPlayerConnected;
        public event System.Action<PlayerRef> OnPlayerDisconnected;
        public event System.Action<string> OnConnectionError;

        private void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public async Task StartGame(GameMode mode, string roomName)
        {
            _runner = Instantiate(runnerPrefab);
            _runner.AddCallbacks(this);

            var scene = SceneRef.FromIndex(1); // Kurukshetra scene

            var result = await _runner.StartGame(new StartGameArgs
            {
                GameMode = mode,
                SessionName = roomName,
                Scene = scene,
                PlayerCount = maxPlayersPerSession,
                IsVisible = true,
                IsOpen = true,
                SessionProperties = new Dictionary<string, SessionProperty>
                {
                    { "gameVersion", "1.0" },
                    { "region", "asia" }
                }
            });

            if (result.Ok)
            {
                Debug.Log($"[NetworkManager] Game started in mode: {mode}, room: {roomName}");
            }
            else
            {
                OnConnectionError?.Invoke(result.ShutdownReason.ToString());
                Debug.LogError($"[NetworkManager] Failed to start: {result.ShutdownReason}");
            }
        }

        public async Task QuickMatch()
        {
            // Matchmaking: join any open session or create new one
            string roomName = $"kurukshetra_{System.Guid.NewGuid().ToString().Substring(0, 8)}";
            await StartGame(GameMode.AutoHostOrClient, roomName);
        }

        public async Task CreatePrivateRoom(string code)
        {
            await StartGame(GameMode.Host, $"private_{code}");
        }

        public async Task JoinPrivateRoom(string code)
        {
            await StartGame(GameMode.Client, $"private_{code}");
        }

        public void Disconnect()
        {
            _runner?.Shutdown();
        }

        // ── INetworkRunnerCallbacks ──────────────────────────────────

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            Debug.Log($"[NetworkManager] Player joined: {player}");

            if (runner.IsServer)
            {
                // Assign team based on count balance
                Team assignedTeam;
                Vector3 spawnPos;
                Quaternion spawnRot;

                if (_pandavaCount <= _kauravaCount)
                {
                    assignedTeam = Team.Pandavas;
                    var sp = pandavaSpawnPoints[_pandavaCount % pandavaSpawnPoints.Length];
                    spawnPos = sp.position; spawnRot = sp.rotation;
                    _pandavaCount++;
                }
                else
                {
                    assignedTeam = Team.Kauravas;
                    var sp = kauravaSpawnPoints[_kauravaCount % kauravaSpawnPoints.Length];
                    spawnPos = sp.position; spawnRot = sp.rotation;
                    _kauravaCount++;
                }

                var playerObj = runner.Spawn(playerPrefab, spawnPos, spawnRot, player,
                    (_, obj) =>
                    {
                        var pc = obj.GetComponent<PlayerController>();
                        if (pc != null) pc.PlayerTeam = assignedTeam;
                    });

                runner.SetPlayerObject(player, playerObj);
            }

            OnPlayerConnected?.Invoke(player);

            // Check if match can start
            if (runner.IsServer && runner.SessionInfo.PlayerCount >= minPlayersToStart)
                Managers.GameManager.Instance?.RPC_OnMatchStart();
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            Debug.Log($"[NetworkManager] Player left: {player}");
            if (runner.IsServer && runner.TryGetPlayerObject(player, out var playerObj))
                runner.Despawn(playerObj);
            OnPlayerDisconnected?.Invoke(player);
        }

        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
            // Handled by PlayerInputHandler component
        }

        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }

        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            Debug.Log($"[NetworkManager] Shutdown: {shutdownReason}");
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }

        public void OnConnectedToServer(NetworkRunner runner) { }
        public void OnDisconnectedFromServer(NetworkRunner runner) { }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason)
        {
            OnConnectionError?.Invoke(reason.ToString());
        }
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessage message) { }
        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, System.ArraySegment<byte> data) { }
        public void OnSceneLoadDone(NetworkRunner runner) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }
    }
}
