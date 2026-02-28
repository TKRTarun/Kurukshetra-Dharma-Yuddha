using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Networking;
using System.Text;
using Firebase.Auth;
using Kurukshetra.Managers;

namespace Kurukshetra.Network
{
    /// <summary>
    /// Handles all REST API communication with the Node.js backend.
    /// Uses Firebase ID tokens for auth.
    /// </summary>
    public class BackendService : MonoBehaviour
    {
        public static BackendService Instance { get; private set; }

        [SerializeField] private string backendUrl = "https://api.kurukshetra.game";

        private string _firebaseToken;
        private FirebaseUser _currentUser;

        // Events
        public event System.Action<PlayerProfile> OnProfileLoaded;
        public event System.Action<string> OnError;

        private void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        // ─── Authentication ───────────────────────────────────────────────────

        public void SetFirebaseUser(FirebaseUser user, string idToken)
        {
            _currentUser = user;
            _firebaseToken = idToken;
        }

        public IEnumerator RefreshToken()
        {
            if (_currentUser == null) yield break;

            var task = _currentUser.TokenAsync(true);
            yield return new WaitUntil(() => task.IsCompleted);

            if (!task.IsFaulted)
                _firebaseToken = task.Result;
        }

        // ─── Player Profile ───────────────────────────────────────────────────

        public void LoadPlayerProfile()
        {
            StartCoroutine(GetRequest("/api/players/me", (json) =>
            {
                var response = JsonUtility.FromJson<PlayerProfileResponse>(json);
                OnProfileLoaded?.Invoke(response.player);
            }));
        }

        public void RegisterPlayer(string username, string displayName, System.Action<bool> callback)
        {
            var body = new RegisterRequest { username = username, displayName = displayName };
            StartCoroutine(PostRequest("/api/players/register", JsonUtility.ToJson(body), (json) =>
            {
                callback?.Invoke(!string.IsNullOrEmpty(json));
            }));
        }

        public void GetLeaderboard(int limit = 100, System.Action<LeaderboardResponse> callback = null)
        {
            StartCoroutine(GetRequest($"/api/leaderboard/global?limit={limit}", (json) =>
            {
                var lb = JsonUtility.FromJson<LeaderboardResponse>(json);
                callback?.Invoke(lb);
            }));
        }

        public void GetMatchHistory(int page = 1, System.Action<MatchHistoryResponse> callback = null)
        {
            StartCoroutine(GetRequest($"/api/players/me/history?page={page}", (json) =>
            {
                var history = JsonUtility.FromJson<MatchHistoryResponse>(json);
                callback?.Invoke(history);
            }));
        }

        public void SubmitMatchResult(MatchResultData result)
        {
            // This is called from GameManager and submitted by game server
            // Client just sends their final stats; server validates
            Debug.Log($"[BackendService] Match ended. Winner: {result.WinningTeam}");
        }

        // ─── HTTP Helpers ─────────────────────────────────────────────────────

        private IEnumerator GetRequest(string endpoint, System.Action<string> onSuccess)
        {
            using var request = UnityWebRequest.Get(backendUrl + endpoint);
            request.SetRequestHeader("Authorization", $"Bearer {_firebaseToken}");
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
                onSuccess?.Invoke(request.downloadHandler.text);
            else
            {
                Debug.LogError($"[BackendService] GET {endpoint} failed: {request.error}");
                OnError?.Invoke(request.error);
            }
        }

        private IEnumerator PostRequest(string endpoint, string body, System.Action<string> onSuccess)
        {
            using var request = new UnityWebRequest(backendUrl + endpoint, "POST");
            byte[] bodyRaw = Encoding.UTF8.GetBytes(body);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Authorization", $"Bearer {_firebaseToken}");
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
                onSuccess?.Invoke(request.downloadHandler.text);
            else
            {
                Debug.LogError($"[BackendService] POST {endpoint} failed: {request.error}");
                OnError?.Invoke(request.error);
            }
        }
    }

    // ─── Data Models ──────────────────────────────────────────────────────────

    [System.Serializable]
    public class PlayerProfile
    {
        public string _id;
        public string username;
        public string displayName;
        public string avatar;
        public int level;
        public int xp;
        public int rankPoints;
        public string rank;
        public int gems;
        public int gold;
        public bool battlePassActive;
        public int battlePassTier;
        public PlayerStatsData stats;
    }

    [System.Serializable]
    public class PlayerStatsData
    {
        public int totalKills;
        public int totalDeaths;
        public int totalMatches;
        public int totalWins;
        public float averageDharmaScore;
        public string favoriteClass;
    }

    [System.Serializable]
    public class PlayerProfileResponse { public PlayerProfile player; }

    [System.Serializable]
    public class RegisterRequest { public string username; public string displayName; }

    [System.Serializable]
    public class LeaderboardEntry
    {
        public int rank;
        public string username;
        public string displayName;
        public int rankPoints;
        public string playerRank;
        public int totalKills;
        public float winRate;
    }

    [System.Serializable]
    public class LeaderboardResponse { public List<LeaderboardEntry> leaderboard; }

    [System.Serializable]
    public class MatchHistoryResponse { public List<MatchHistorySummary> matches; }

    [System.Serializable]
    public class MatchHistorySummary
    {
        public string matchId;
        public string winner;
        public string winCondition;
        public float durationSeconds;
        public string startedAt;
    }
}
