using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Gameplay.Characters;

namespace UI
{
    public class HealthUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text healthText;
        [SerializeField] private Player player;
        [SerializeField] private Image healthFill;
        [SerializeField] private CanvasGroup displayGroup;

        [Header("Character Follow")]
        [SerializeField] private Transform characterVisual;
        [SerializeField] private Camera worldCamera;

        [Header("Block UI")]
        [SerializeField] private Image blockIcon;
        [SerializeField] private TMP_Text blockText;
        [SerializeField] private Color blockHealthColor = new Color(0.25f, 0.65f, 0.95f, 1f);

        private Color _normalHealthColor;
        private BlockIconTransition _blockIconTransition;
        private bool _hasStarted;
        private HealthBarFollow _follow;

        private void Awake()
        {
            _normalHealthColor = healthFill.color;
            _blockIconTransition = blockIcon.GetComponent<BlockIconTransition>();
        }

        private void OnEnable()
        {
            if (player != null)
            {
                player.OnHealthChanged += HandleHealthChanged;
                player.OnBlockChanged += HandleBlockChanged;
                player.OnBlockGained += HandleBlockGained;

                if (_hasStarted)
                {
                    HandleHealthChanged(player.CurrentHealth);
                    InitializeBlockDisplay(player.Block);
                }
            }
        }

        private void Start()
        {
            _hasStarted = true;
            _follow = new HealthBarFollow(displayGroup != null ? displayGroup.transform as RectTransform : null,
                characterVisual, worldCamera);
            HandleHealthChanged(player.CurrentHealth);
            InitializeBlockDisplay(player.Block);
        }

        private void LateUpdate()
        {
            _follow?.UpdatePosition();
        }

        private void HandleHealthChanged(int currentHealth)
        {
            float healthPercentage = (float)currentHealth / player.MaxHealth;
            healthFill.fillAmount = healthPercentage;
            healthText.text = $"{currentHealth}/{player.MaxHealth}";
        }

        private void HandleBlockChanged(int block)
        {
            bool hasBlock = block > 0;

            if (hasBlock)
            {
                blockText.gameObject.SetActive(true);
                blockText.text = block.ToString();
                blockText.alpha = 1f;
                if (_blockIconTransition == null)
                    blockIcon.gameObject.SetActive(true);
            }
            else if (_blockIconTransition != null && blockIcon.gameObject.activeSelf)
            {
                _blockIconTransition.PlayLoss(blockText, () => blockText.gameObject.SetActive(false));
            }
            else
            {
                blockIcon.gameObject.SetActive(false);
                blockText.gameObject.SetActive(false);
            }

            healthFill.color = hasBlock ? blockHealthColor : _normalHealthColor;
        }

        private void HandleBlockGained(int amount)
        {
            if (amount <= 0)
                return;

            blockText.gameObject.SetActive(true);
            blockText.text = player.Block.ToString();

            if (_blockIconTransition != null)
                _blockIconTransition.PlayGain(blockText);
            else
            {
                blockText.alpha = 1f;
                blockIcon.gameObject.SetActive(true);
            }
        }

        private void InitializeBlockDisplay(int block)
        {
            bool hasBlock = block > 0;
            blockText.alpha = 1f;
            blockText.gameObject.SetActive(hasBlock);
            if (hasBlock)
                blockText.text = block.ToString();

            if (_blockIconTransition != null)
                _blockIconTransition.SetVisibleImmediately(hasBlock);
            else
                blockIcon.gameObject.SetActive(hasBlock);

            healthFill.color = hasBlock ? blockHealthColor : _normalHealthColor;
        }

        public void ShowDeadHealth()
        {
            healthText.text = "— / —";
            blockIcon.gameObject.SetActive(false);
            blockText.gameObject.SetActive(false);
        }

        public void HideHealthDisplay()
        {
            if (healthText != null)
                healthText.gameObject.SetActive(false);
            if (healthFill != null)
                healthFill.gameObject.SetActive(false);
        }

        public IEnumerator FadeOutHealthDisplay(float duration)
        {
            if (displayGroup == null)
            {
                HideHealthDisplay();
                yield break;
            }

            displayGroup.interactable = false;
            displayGroup.blocksRaycasts = false;
            float startAlpha = displayGroup.alpha;

            if (duration <= 0f)
                displayGroup.alpha = 0f;
            else
            {
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    displayGroup.alpha = Mathf.Lerp(startAlpha, 0f, Mathf.Clamp01(elapsed / duration));
                    yield return null;
                }

                displayGroup.alpha = 0f;
            }

            HideHealthDisplay();
        }

        private void OnDisable()
        {
            if (player != null)
            {
                player.OnHealthChanged -= HandleHealthChanged;
                player.OnBlockChanged -= HandleBlockChanged;
                player.OnBlockGained -= HandleBlockGained;
            }
        }
    }
}
