using Gameplay.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Collections;

namespace UI
{
    public class EnemyHealthUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text healthText;
        [SerializeField] private Enemy enemy;
        [SerializeField] private Image healthFill;
        [SerializeField] private CanvasGroup canvasGroup;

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
            if (enemy != null)
            {
                enemy.OnHealthChanged += HandleHealthChanged;
                enemy.OnBlockChanged += HandleBlockChanged;
                enemy.OnBlockGained += HandleBlockGained;

                if (_hasStarted)
                {
                    HandleHealthChanged(enemy.CurrentHealth);
                    InitializeBlockDisplay(enemy.Block);
                }
            }
        }

        private void Start()
        {
            _hasStarted = true;
            _follow = new HealthBarFollow(canvasGroup != null ? canvasGroup.transform as RectTransform : null,
                characterVisual, worldCamera);
            HandleHealthChanged(enemy.CurrentHealth);
            InitializeBlockDisplay(enemy.Block);
        }

        private void LateUpdate()
        {
            _follow?.UpdatePosition();
        }
        
        public void ShowDeadHealth()
        {
            healthText.text = "— / —";
        }
        
        public IEnumerator FadeOut(float duration)
        {
            float startAlpha = canvasGroup.alpha;

            if (duration <= 0f)
            {
                canvasGroup.alpha = 0f;
                yield break;
            }

            float elapsedTime = 0f;

            while (elapsedTime < duration)
            {
                elapsedTime += Time.deltaTime;

                float progress = Mathf.Clamp01(elapsedTime / duration);
                canvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, progress);

                yield return null;
            }

            canvasGroup.alpha = 0f;
        }

        private void HandleHealthChanged(int currentHealth)
        {
            float healthPercentage = (float)currentHealth / enemy.MaxHealth;
            healthFill.fillAmount = healthPercentage;
            healthText.text = $"{currentHealth}/{enemy.MaxHealth}";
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
            blockText.text = enemy.Block.ToString();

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

        private void OnDisable()
        {
            if (enemy != null)
            {
                enemy.OnHealthChanged -= HandleHealthChanged;
                enemy.OnBlockChanged -= HandleBlockChanged;
                enemy.OnBlockGained -= HandleBlockGained;
            }
        }
    }
}
