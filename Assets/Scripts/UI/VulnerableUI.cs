using Gameplay.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public class VulnerableUI : MonoBehaviour
    {
        [SerializeField] private Enemy enemy;
        [SerializeField] private Image vulnerableIcon;
        [SerializeField] private TMP_Text vulnerableValueText;

        private BlockIconTransition _iconTransition;
        private bool _hasStarted;

        private void Awake()
        {
            _iconTransition = vulnerableIcon.GetComponent<BlockIconTransition>();
        }

        private void OnEnable()
        {
            if (enemy != null)
            {
                enemy.OnVulnerableChanged += HandleVulnerableChanged;

                if (_hasStarted)
                    InitializeDisplay(enemy.Vulnerable);
            }
        }

        private void Start()
        {
            _hasStarted = true;
            InitializeDisplay(enemy.Vulnerable);
        }

        private void HandleVulnerableChanged(int value)
        {
            if (value > 0)
            {
                vulnerableValueText.gameObject.SetActive(true);
                vulnerableValueText.text = value.ToString();
                vulnerableValueText.alpha = 1f;

                if (_iconTransition != null)
                    _iconTransition.SetVisibleImmediately(true);
                else
                    vulnerableIcon.gameObject.SetActive(true);
            }
            else if (_iconTransition != null && vulnerableIcon.gameObject.activeSelf)
            {
                _iconTransition.PlayLoss(
                    vulnerableValueText,
                    () => vulnerableValueText.gameObject.SetActive(false)
                );
            }
            else
            {
                vulnerableIcon.gameObject.SetActive(false);
                vulnerableValueText.alpha = 1f;
                vulnerableValueText.gameObject.SetActive(false);
            }
        }

        private void InitializeDisplay(int value)
        {
            bool isVulnerable = value > 0;
            vulnerableValueText.alpha = 1f;
            vulnerableValueText.gameObject.SetActive(isVulnerable);

            if (isVulnerable)
                vulnerableValueText.text = value.ToString();

            if (_iconTransition != null)
                _iconTransition.SetVisibleImmediately(isVulnerable);
            else
                vulnerableIcon.gameObject.SetActive(isVulnerable);
        }

        private void OnDisable()
        {
            if (enemy != null)
                enemy.OnVulnerableChanged -= HandleVulnerableChanged;
        }
    }
}
