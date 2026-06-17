using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Titanforge.Titans;

namespace Titanforge.UI
{
    /// <summary>
    /// World-space health bar that follows a Titan, billboards to face the
    /// camera, flashes on damage, fades on death, and recolors green to
    /// red based on remaining health percentage.
    /// </summary>
    public class TitanHealthBar : MonoBehaviour
    {
        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = false;

        [Header("Target")]
        [Tooltip("World-space offset above the Titan's transform this bar should sit at.")]
        [SerializeField] private Vector3 worldOffset = new Vector3(0f, 2.5f, 0f);

        [Header("UI References")]
        [SerializeField] private Image fillImage;
        [SerializeField] private TextMeshProUGUI healthLabel;
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("Color Thresholds")]
        [Range(0f, 1f)] [SerializeField] private float yellowThreshold = 0.6f;
        [Range(0f, 1f)] [SerializeField] private float redThreshold = 0.3f;
        [SerializeField] private Color healthyColor = Color.green;
        [SerializeField] private Color damagedColor = Color.yellow;
        [SerializeField] private Color criticalColor = Color.red;

        [Header("Animation")]
        [Min(0f)] [SerializeField] private float damageFlashDuration = 0.15f;
        [Min(0f)] [SerializeField] private float deathFadeDuration = 0.6f;
        [SerializeField] private Color damageFlashColor = Color.white;

        private TitanUnit _target;
        private Transform _targetTransform;
        private Camera _mainCamera;
        private Coroutine _flashRoutine;

        /// <summary>Binds this health bar to a Titan. Must be called once after instantiation.</summary>
        public void Initialize(TitanUnit titan)
        {
            if (titan == null)
            {
                Debug.LogError("[TitanHealthBar] Initialize called with a null TitanUnit.");
                return;
            }

            UnbindTarget();

            _target = titan;
            _targetTransform = titan.transform;
            _target.OnHealthChanged += HandleHealthChanged;
            _target.OnDied += HandleDied;
            _target.OnRespawned += HandleRespawned;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
            }

            HandleHealthChanged(_target.CurrentHealth, _target.MaxHealth);
        }

        private void Awake()
        {
            _mainCamera = Camera.main;
        }

        private void LateUpdate()
        {
            if (_targetTransform == null)
            {
                return;
            }

            transform.position = _targetTransform.position + worldOffset;

            if (_mainCamera != null)
            {
                transform.rotation = _mainCamera.transform.rotation;
            }
        }

        private void HandleHealthChanged(int current, int max)
        {
            float ratio = max > 0 ? (float)current / max : 0f;

            if (fillImage != null)
            {
                fillImage.fillAmount = ratio;
                fillImage.color = GetColorForRatio(ratio);
            }

            if (healthLabel != null)
            {
                healthLabel.text = $"{current} / {max}";
            }

            if (damageFlashDuration > 0f && fillImage != null)
            {
                if (_flashRoutine != null)
                {
                    StopCoroutine(_flashRoutine);
                }
                _flashRoutine = StartCoroutine(FlashOnDamage(ratio));
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[TitanHealthBar] Health updated: {current}/{max} ({ratio:P0}).");
            }
        }

        private Color GetColorForRatio(float ratio)
        {
            if (ratio <= redThreshold)
            {
                return criticalColor;
            }

            if (ratio <= yellowThreshold)
            {
                return damagedColor;
            }

            return healthyColor;
        }

        private IEnumerator FlashOnDamage(float settledRatio)
        {
            Color settledColor = GetColorForRatio(settledRatio);
            fillImage.color = damageFlashColor;

            float elapsed = 0f;
            while (elapsed < damageFlashDuration)
            {
                elapsed += Time.deltaTime;
                fillImage.color = Color.Lerp(damageFlashColor, settledColor, elapsed / damageFlashDuration);
                yield return null;
            }

            fillImage.color = settledColor;
        }

        private void HandleDied(TitanUnit unit)
        {
            StartCoroutine(FadeOutAndHide());
        }

        private void HandleRespawned(TitanUnit unit)
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
            }
            gameObject.SetActive(true);
        }

        private IEnumerator FadeOutAndHide()
        {
            if (canvasGroup == null)
            {
                gameObject.SetActive(false);
                yield break;
            }

            float startAlpha = canvasGroup.alpha;
            float elapsed = 0f;

            while (elapsed < deathFadeDuration)
            {
                elapsed += Time.deltaTime;
                canvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, elapsed / deathFadeDuration);
                yield return null;
            }

            canvasGroup.alpha = 0f;
        }

        private void UnbindTarget()
        {
            if (_target == null)
            {
                return;
            }

            _target.OnHealthChanged -= HandleHealthChanged;
            _target.OnDied -= HandleDied;
            _target.OnRespawned -= HandleRespawned;
            _target = null;
            _targetTransform = null;
        }

        private void OnDestroy()
        {
            UnbindTarget();
        }
    }
}
