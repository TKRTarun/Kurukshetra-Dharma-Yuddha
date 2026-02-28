using UnityEngine;
using System.Collections;

namespace Kurukshetra
{
    // ─────────────────────────────────────────────────────────────────
    // CAMERA SHAKE
    // ─────────────────────────────────────────────────────────────────
    public class CameraShake : MonoBehaviour
    {
        public static CameraShake Instance { get; private set; }

        private Coroutine _shakeRoutine;

        private void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
        }

        public void ShakeCamera(float intensity, float duration)
        {
            if (_shakeRoutine != null) StopCoroutine(_shakeRoutine);
            _shakeRoutine = StartCoroutine(ShakeRoutine(intensity, duration));
        }

        private IEnumerator ShakeRoutine(float intensity, float duration)
        {
            Vector3 originalPos = transform.localPosition;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                float x = Random.Range(-1f, 1f) * intensity;
                float y = Random.Range(-1f, 1f) * intensity;
                transform.localPosition = originalPos + new Vector3(x, y, 0);

                elapsed += Time.deltaTime;
                intensity = Mathf.Lerp(intensity, 0f, elapsed / duration);
                yield return null;
            }
            transform.localPosition = originalPos;
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // VFX MANAGER
    // ─────────────────────────────────────────────────────────────────
    public class VFXManager : MonoBehaviour
    {
        public static VFXManager Instance { get; private set; }

        [Header("Effect Prefabs")]
        [SerializeField] private ParticleSystem hitEffectPrefab;
        [SerializeField] private ParticleSystem groundSlamPrefab;
        [SerializeField] private ParticleSystem shieldActivePrefab;
        [SerializeField] private ParticleSystem bloodEffectPrefab;

        [Header("Pool Keys")]
        private const string HIT_POOL = "HitEffect";
        private const string SLAM_POOL = "GroundSlam";

        private void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
        }

        public void PlayHitEffect(Vector3 position)
        {
            var go = Managers.ObjectPoolManager.Instance?.Get(HIT_POOL, position, Quaternion.identity);
            if (go != null)
            {
                var ps = go.GetComponent<ParticleSystem>();
                ps?.Play();
                Managers.ObjectPoolManager.Instance.Return(HIT_POOL, go, ps?.main.duration ?? 1f);
            }
            else
            {
                // Fallback if pool not set up
                if (hitEffectPrefab)
                {
                    var ps = Instantiate(hitEffectPrefab, position, Quaternion.identity);
                    Destroy(ps.gameObject, ps.main.duration);
                }
            }
        }

        public void PlayGroundSlam(Vector3 position)
        {
            if (groundSlamPrefab)
            {
                var ps = Instantiate(groundSlamPrefab, position, Quaternion.identity);
                Destroy(ps.gameObject, ps.main.duration);
            }
        }

        public void ToggleShield(GameObject target, bool active)
        {
            var existing = target.transform.Find("ShieldVFX");
            if (active && existing == null)
            {
                var shield = Instantiate(shieldActivePrefab, target.transform);
                shield.transform.localPosition = Vector3.zero;
                shield.name = "ShieldVFX";
            }
            else if (!active && existing != null)
            {
                Destroy(existing.gameObject);
            }
        }

        public void PlayBloodEffect(Vector3 position, Vector3 direction)
        {
            if (bloodEffectPrefab)
            {
                var ps = Instantiate(bloodEffectPrefab, position, Quaternion.LookRotation(direction));
                Destroy(ps.gameObject, 2f);
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // AUDIO MANAGER
    // ─────────────────────────────────────────────────────────────────
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Music")]
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioClip warDrumClip;
        [SerializeField] private AudioClip pandavasVictoryClip;
        [SerializeField] private AudioClip kauravaVictoryClip;
        [SerializeField] private AudioClip defeatClip;

        [Header("SFX")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip[] swordSwingClips;
        [SerializeField] private AudioClip[] arrowFireClips;
        [SerializeField] private AudioClip arrowHitClip;
        [SerializeField] private AudioClip astraExplosionClip;
        [SerializeField] private AudioClip[] footstepClips;

        private void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public void PlayWarDrum()
        {
            musicSource.clip = warDrumClip;
            musicSource.loop = true;
            musicSource.Play();
        }

        public void PlayVictoryMusic(Player.Team winner)
        {
            musicSource.loop = false;
            musicSource.clip = winner == Player.Team.Pandavas ? pandavasVictoryClip : kauravaVictoryClip;
            musicSource.Play();
        }

        public void PlaySwordSwing()
        {
            if (swordSwingClips.Length > 0)
                sfxSource.PlayOneShot(swordSwingClips[Random.Range(0, swordSwingClips.Length)], 0.7f);
        }

        public void PlayArrowFire()
        {
            if (arrowFireClips.Length > 0)
                sfxSource.PlayOneShot(arrowFireClips[Random.Range(0, arrowFireClips.Length)], 0.8f);
        }

        public void PlayArrowHit() => sfxSource.PlayOneShot(arrowHitClip, 1f);

        public void PlayAstraExplosion()
        {
            if (astraExplosionClip)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.clip = astraExplosionClip;
                src.spatialBlend = 1f;
                src.Play();
                Destroy(src, astraExplosionClip.length);
            }
        }

        public void SetMusicVolume(float vol) => musicSource.volume = Mathf.Clamp01(vol);
        public void SetSFXVolume(float vol) => sfxSource.volume = Mathf.Clamp01(vol);
    }

    // ─────────────────────────────────────────────────────────────────
    // CAMERA MANAGER
    // ─────────────────────────────────────────────────────────────────
    public class CameraManager : MonoBehaviour
    {
        public static CameraManager Instance { get; private set; }

        [Header("Third Person Camera")]
        [SerializeField] private float distance = 6f;
        [SerializeField] private float height = 2.5f;
        [SerializeField] private float sensitivity = 3f;
        [SerializeField] private float smoothing = 10f;
        [SerializeField] private Vector2 verticalClamp = new Vector2(-30f, 60f);
        [SerializeField] private LayerMask collisionMask;

        private Transform _target;
        private float _yaw;
        private float _pitch = 15f;
        private Vector3 _targetPos;

        private void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            Cursor.lockState = CursorLockMode.Locked;
        }

        public void SetFollowTarget(Transform target) => _target = target;

        private void LateUpdate()
        {
            if (_target == null) return;

            // Mouse / touch look
            _yaw += Input.GetAxis("Mouse X") * sensitivity;
            _pitch -= Input.GetAxis("Mouse Y") * sensitivity;
            _pitch = Mathf.Clamp(_pitch, verticalClamp.x, verticalClamp.y);

            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0);
            Vector3 desiredPos = _target.position - (rotation * Vector3.forward * distance) + Vector3.up * height;

            // Camera collision
            if (Physics.SphereCast(_target.position + Vector3.up * height, 0.3f,
                (desiredPos - (_target.position + Vector3.up * height)).normalized,
                out var hit, distance, collisionMask))
            {
                desiredPos = hit.point + hit.normal * 0.3f;
            }

            transform.position = Vector3.Lerp(transform.position, desiredPos, smoothing * Time.deltaTime);
            transform.LookAt(_target.position + Vector3.up * 1.5f);
        }
    }
}
