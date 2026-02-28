using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Fusion;
using System.Collections;
using System.Collections.Generic;
using Kurukshetra.Player;
using Kurukshetra.Managers;

namespace Kurukshetra.UI
{
    /// <summary>
    /// Main UI manager. Controls HUD, kill feed, match timer,
    /// scoreboard, and match result screen.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("HUD Elements")]
        [SerializeField] private Slider healthSlider;
        [SerializeField] private TextMeshProUGUI healthText;
        [SerializeField] private Slider dharmaSlider;
        [SerializeField] private TextMeshProUGUI dharmaText;
        [SerializeField] private TextMeshProUGUI matchTimerText;
        [SerializeField] private TextMeshProUGUI killsText;
        [SerializeField] private TextMeshProUGUI pandavasScoreText;
        [SerializeField] private TextMeshProUGUI kauravScoreText;
        [SerializeField] private Image teamColorIndicator;

        [Header("Ability Cooldown UI")]
        [SerializeField] private Image[] abilityCooldownImages; // 4 ability slots
        [SerializeField] private TextMeshProUGUI[] abilityTimerTexts;

        [Header("Kill Feed")]
        [SerializeField] private Transform killFeedContainer;
        [SerializeField] private GameObject killFeedEntryPrefab;
        [SerializeField] private int maxKillFeedEntries = 6;
        private Queue<GameObject> _killFeedEntries = new Queue<GameObject>();

        [Header("Floating Text")]
        [SerializeField] private GameObject floatingTextPrefab;
        [SerializeField] private Canvas worldCanvas;

        [Header("Screens")]
        [SerializeField] private GameObject matchStartScreen;
        [SerializeField] private GameObject matchEndScreen;
        [SerializeField] private TextMeshProUGUI matchEndTitleText;
        [SerializeField] private TextMeshProUGUI matchEndStatsText;
        [SerializeField] private Image matchEndTeamColor;
        [SerializeField] private GameObject loadingScreen;
        [SerializeField] private GameObject hudRoot;
        [SerializeField] private GameObject scoreboardPanel;

        [Header("Minimap")]
        [SerializeField] private RawImage minimapImage;
        [SerializeField] private Transform minimapPlayerDot;

        [Header("Colors")]
        [SerializeField] private Color pandavaColor = new Color(0.2f, 0.5f, 1f);
        [SerializeField] private Color kauravaColor = new Color(0.8f, 0.2f, 0.2f);

        // Local references
        private Combat.CombatSystem _localCombat;
        private PlayerController _localController;
        private bool _scoreboardVisible;

        private void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            // Find local player components
            StartCoroutine(FindLocalPlayer());
        }

        private IEnumerator FindLocalPlayer()
        {
            while (_localCombat == null)
            {
                foreach (var pc in FindObjectsOfType<PlayerController>())
                {
                    if (pc.HasInputAuthority)
                    {
                        _localController = pc;
                        _localCombat = pc.GetComponent<Combat.CombatSystem>();
                        InitializeHUD(pc.PlayerTeam);
                        _localCombat.OnHealthChanged += UpdateHealth;
                        break;
                    }
                }
                yield return new WaitForSeconds(0.5f);
            }
        }

        private void InitializeHUD(Team team)
        {
            teamColorIndicator.color = team == Team.Pandavas ? pandavaColor : kauravaColor;
            hudRoot.SetActive(true);
            loadingScreen.SetActive(false);
        }

        private void Update()
        {
            UpdateMatchTimer();
            UpdateScores();
            UpdateDharma();
            HandleScoreboard();
        }

        private void UpdateMatchTimer()
        {
            if (GameManager.Instance == null) return;
            float t = GameManager.Instance.MatchTimeRemaining;
            int minutes = Mathf.FloorToInt(t / 60f);
            int seconds = Mathf.FloorToInt(t % 60f);
            matchTimerText.text = $"{minutes:00}:{seconds:00}";

            // Flash red when under 2 minutes
            matchTimerText.color = t < 120f && Mathf.Sin(Time.time * 4f) > 0 ? Color.red : Color.white;
        }

        private void UpdateScores()
        {
            if (GameManager.Instance == null) return;
            pandavasScoreText.text = GameManager.Instance.PandavasKills.ToString();
            kauravScoreText.text = GameManager.Instance.KauravKills.ToString();
        }

        private void UpdateDharma()
        {
            if (_localCombat == null) return;
            float dharma = _localCombat.DharmaPoints;
            dharmaSlider.value = dharma / 100f;
            dharmaText.text = $"Dharma: {dharma:F0}";

            // Color indicator
            dharmaSlider.fillRect.GetComponent<Image>().color =
                dharma >= 70f ? Color.yellow : dharma <= 30f ? Color.gray : Color.white;
        }

        private void HandleScoreboard()
        {
            bool tabHeld = Input.GetKey(KeyCode.Tab);
            if (tabHeld != _scoreboardVisible)
            {
                _scoreboardVisible = tabHeld;
                scoreboardPanel.SetActive(_scoreboardVisible);
            }
        }

        public void UpdateHealth(int current, int max)
        {
            healthSlider.value = (float)current / max;
            healthText.text = $"{current}/{max}";

            // Flash red on low health
            if (current < max * 0.25f)
                StartCoroutine(FlashHealthIndicator());
        }

        private IEnumerator FlashHealthIndicator()
        {
            var img = healthSlider.fillRect.GetComponent<Image>();
            img.color = Color.red;
            yield return new WaitForSeconds(0.15f);
            img.color = new Color(0.8f, 0.1f, 0.1f);
        }

        public void AddKillFeedEntry(PlayerRef killer, PlayerRef victim)
        {
            if (_killFeedEntries.Count >= maxKillFeedEntries)
            {
                var old = _killFeedEntries.Dequeue();
                Destroy(old);
            }

            var entry = Instantiate(killFeedEntryPrefab, killFeedContainer);
            _killFeedEntries.Enqueue(entry);

            var texts = entry.GetComponentsInChildren<TextMeshProUGUI>();
            if (texts.Length >= 3)
            {
                texts[0].text = "Killer"; // Would be player username in production
                texts[1].text = "⚔️";
                texts[2].text = "Victim";
            }

            StartCoroutine(RemoveKillFeedEntry(entry, 5f));
        }

        private IEnumerator RemoveKillFeedEntry(GameObject entry, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (entry != null)
            {
                _killFeedEntries.TryDequeue(out _);
                Destroy(entry);
            }
        }

        public void ShowFloatingMessage(string message)
        {
            if (_localCombat == null) return;
            var floatObj = Instantiate(floatingTextPrefab, worldCanvas.transform);
            var txt = floatObj.GetComponent<TextMeshProUGUI>();
            txt.text = message;
            StartCoroutine(AnimateFloatingText(floatObj));
        }

        public void ShowFloatingDamage(Vector3 worldPos, int damage, bool isCritical = false)
        {
            var floatObj = Instantiate(floatingTextPrefab, worldCanvas.transform);
            var txt = floatObj.GetComponent<TextMeshProUGUI>();
            txt.text = isCritical ? $"⚡{damage}!" : damage.ToString();
            txt.color = isCritical ? Color.yellow : Color.red;
            txt.fontSize = isCritical ? 36 : 24;

            // Convert world to screen position
            Vector3 screenPos = Camera.main.WorldToScreenPoint(worldPos + Vector3.up * 2f);
            floatObj.GetComponent<RectTransform>().position = screenPos;
            StartCoroutine(AnimateFloatingText(floatObj));
        }

        private IEnumerator AnimateFloatingText(GameObject obj)
        {
            var rect = obj.GetComponent<RectTransform>();
            var txt = obj.GetComponent<TextMeshProUGUI>();
            float t = 0;
            Vector3 startPos = rect.position;

            while (t < 1.5f)
            {
                t += Time.deltaTime;
                rect.position = startPos + Vector3.up * (t * 60f);
                txt.alpha = 1f - (t / 1.5f);
                yield return null;
            }
            Destroy(obj);
        }

        public void ShowMatchStart()
        {
            StartCoroutine(ShowMatchStartRoutine());
        }

        private IEnumerator ShowMatchStartRoutine()
        {
            matchStartScreen.SetActive(true);
            yield return new WaitForSeconds(3f);
            matchStartScreen.SetActive(false);
        }

        public void ShowMatchResult(Team winner)
        {
            matchEndScreen.SetActive(true);
            hudRoot.SetActive(false);

            bool localWon = _localController?.PlayerTeam == winner;
            matchEndTitleText.text = localWon ? "🏆 DHARMA VIJAY!" : "☠️ YUDH SAMAPT";
            matchEndTitleText.color = localWon ? Color.yellow : Color.red;
            matchEndTeamColor.color = winner == Team.Pandavas ? pandavaColor : kauravaColor;

            if (GameManager.Instance != null && _localController != null)
            {
                var stats = GameManager.Instance.GetPlayerStats(_localController.Object.InputAuthority);
                matchEndStatsText.text = stats != null
                    ? $"Kills: {stats.Kills}  Deaths: {stats.Deaths}  Assists: {stats.Assists}"
                    : "";
            }
        }

        public void ShowWorldEffect(string effectName)
        {
            Debug.Log($"[UIManager] World effect: {effectName}");
            // Trigger screen-wide effect overlay
        }

        public void ShowLoadingScreen(bool show) => loadingScreen.SetActive(show);
        public void UpdateAbilityCooldown(int slot, float remaining, float total)
        {
            if (slot >= abilityCooldownImages.Length) return;
            abilityCooldownImages[slot].fillAmount = remaining / total;
            abilityTimerTexts[slot].text = remaining > 0 ? remaining.ToString("F0") : "";
        }
    }
}
