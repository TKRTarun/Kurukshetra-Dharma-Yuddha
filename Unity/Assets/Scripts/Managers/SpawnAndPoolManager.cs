using UnityEngine;
using Fusion;
using System.Collections.Generic;
using Kurukshetra.Player;

namespace Kurukshetra.Managers
{
    /// <summary>
    /// Manages team spawn points and respawn logic.
    /// </summary>
    public class SpawnManager : MonoBehaviour
    {
        public static SpawnManager Instance { get; private set; }

        [Header("Pandava Spawns")]
        [SerializeField] private Transform[] pandavaSpawns;

        [Header("Kaurava Spawns")]
        [SerializeField] private Transform[] kauravaSpawns;

        [Header("Commander Spawns (protected)")]
        [SerializeField] private Transform pandavaCommanderSpawn;
        [SerializeField] private Transform kauravaCommanderSpawn;

        private int _pandavaSpawnIndex = 0;
        private int _kauravaSpawnIndex = 0;

        private void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
        }

        public Vector3 GetTeamSpawnPoint(Team team)
        {
            Transform[] spawns = team == Team.Pandavas ? pandavaSpawns : kauravaSpawns;
            if (spawns == null || spawns.Length == 0) return Vector3.zero;

            // Round-robin spawn
            int index = team == Team.Pandavas ? _pandavaSpawnIndex++ % spawns.Length
                                               : _kauravaSpawnIndex++ % spawns.Length;
            return spawns[index].position + Random.insideUnitSphere * 2f;
        }

        public Vector3 GetCommanderSpawn(Team team)
        {
            return team == Team.Pandavas
                ? pandavaCommanderSpawn.position
                : kauravaCommanderSpawn.position;
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    // OBJECT POOL MANAGER — Critical for 60 FPS with 50 players
    // ─────────────────────────────────────────────────────────────────────
    /// <summary>
    /// Custom object pool manager for frequently spawned objects like arrows,
    /// particles, and hit effects. Reduces GC pressure on mobile.
    /// </summary>
    public class ObjectPoolManager : MonoBehaviour
    {
        public static ObjectPoolManager Instance { get; private set; }

        [System.Serializable]
        public class PoolConfig
        {
            public string key;
            public GameObject prefab;
            public int initialSize = 20;
            public int maxSize = 100;
            public bool autoExpand = true;
        }

        [SerializeField] private List<PoolConfig> pools;

        private Dictionary<string, Queue<GameObject>> _pools = new();
        private Dictionary<string, PoolConfig> _configs = new();
        private Dictionary<string, Transform> _poolContainers = new();

        private void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            InitializePools();
        }

        private void InitializePools()
        {
            foreach (var config in pools)
            {
                _pools[config.key] = new Queue<GameObject>();
                _configs[config.key] = config;

                var container = new GameObject($"Pool_{config.key}");
                container.transform.parent = transform;
                _poolContainers[config.key] = container.transform;

                for (int i = 0; i < config.initialSize; i++)
                    CreateNewInstance(config.key);

                Debug.Log($"[Pool] Initialized '{config.key}' with {config.initialSize} objects");
            }
        }

        private void CreateNewInstance(string key)
        {
            if (!_configs.ContainsKey(key)) return;
            var config = _configs[key];
            var obj = Instantiate(config.prefab, _poolContainers[key]);
            obj.SetActive(false);
            _pools[key].Enqueue(obj);
        }

        public GameObject Get(string key, Vector3 position, Quaternion rotation)
        {
            if (!_pools.TryGetValue(key, out var pool))
            {
                Debug.LogError($"[Pool] Key '{key}' not found!");
                return null;
            }

            GameObject obj;
            if (pool.Count > 0)
            {
                obj = pool.Dequeue();
            }
            else
            {
                var config = _configs[key];
                if (!config.autoExpand || CountActive(key) >= config.maxSize)
                {
                    Debug.LogWarning($"[Pool] '{key}' pool exhausted!");
                    return null;
                }
                obj = Instantiate(config.prefab, _poolContainers[key]);
                Debug.Log($"[Pool] Expanded '{key}' pool");
            }

            obj.transform.position = position;
            obj.transform.rotation = rotation;
            obj.SetActive(true);
            return obj;
        }

        public void Return(string key, GameObject obj, float delay = 0f)
        {
            if (delay > 0)
            {
                StartCoroutine(ReturnAfterDelay(key, obj, delay));
                return;
            }
            ReturnImmediate(key, obj);
        }

        private System.Collections.IEnumerator ReturnAfterDelay(string key, GameObject obj, float delay)
        {
            yield return new WaitForSeconds(delay);
            ReturnImmediate(key, obj);
        }

        private void ReturnImmediate(string key, GameObject obj)
        {
            obj.SetActive(false);
            obj.transform.parent = _poolContainers.ContainsKey(key) ? _poolContainers[key] : transform;
            _pools[key].Enqueue(obj);
        }

        private int CountActive(string key)
        {
            int total = _configs[key].initialSize;
            int inPool = _pools[key].Count;
            return total - inPool; // Approximate
        }

        public void ClearPool(string key)
        {
            if (_pools.TryGetValue(key, out var pool))
            {
                while (pool.Count > 0)
                    Destroy(pool.Dequeue());
            }
        }
    }
}
