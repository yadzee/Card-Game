using DG.Tweening;
using Gameplay.Relics;
using TMPro;
using UnityEngine;

namespace UI
{
    public sealed class RumCupUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RumCup cup;
        [SerializeField] private RectTransform icon;
        [SerializeField] private TMP_Text counter;

        [Header("Charge")]
        [SerializeField, Min(0.01f), Tooltip("Полная длительность пульса цифр, с.")]
        private float pulseDuration = 0.18f;
        [SerializeField, Range(1f, 2f), Tooltip("Пиковый масштаб цифр относительно исходного.")]
        private float pulseScale = 1.22f;

        [Header("Activation")]
        [SerializeField, Tooltip("Цвет счётчика, пока бонус доступен.")]
        private Color activeColor = new Color32(255, 201, 73, 255);
        [SerializeField, Min(0.01f), Tooltip("Длительность покачивания, с.")]
        private float activationDuration = 0.55f;
        [SerializeField, Range(0, 45), Tooltip("Максимальный наклон кружки, градусы.")]
        private float tilt = 14f;
        [SerializeField, Range(1, 8), Tooltip("Число полных колебаний.")]
        private int swings = 2;

        [Header("End of turn loss")]
        [SerializeField, Tooltip("Цвет счётчика при потере бонуса.")]
        private Color lossColor = new Color32(255, 86, 65, 255);
        [SerializeField, Min(0.01f), Tooltip("Время реакции до сброса счётчика, с.")]
        private float lossDuration = 0.32f;
        [SerializeField, Range(0, 30), Tooltip("Амплитуда дрожания, единицы Canvas.")]
        private float shakeDistance = 5f;
        [SerializeField, Range(1, 10), Tooltip("Число полных колебаний при потере.")]
        private int shakes = 3;

        private Vector2 _position;
        private Quaternion _rotation;
        private Vector3 _scale;
        private Color _normal;
        private Tween _animation;

        private void Awake()
        {
            _position = icon.anchoredPosition;
            _rotation = icon.localRotation;
            _scale = counter.transform.localScale;
            _normal = counter.color;
        }

        private void OnEnable()
        {
            cup.Changed += Play;
            Sync();
        }

        private void OnDisable()
        {
            cup.Changed -= Play;
            ResetVisuals();
        }

        private void ResetVisuals()
        {
            _animation?.Kill();
            _animation = null;
            icon.anchoredPosition = _position;
            icon.localRotation = _rotation;
            counter.transform.localScale = _scale;
            counter.color = _normal;
        }

        private void Sync()
        {
            counter.text = (cup.Threshold - cup.Charges).ToString();
            counter.color = cup.IsActive ? activeColor : _normal;
        }

        private void Play(RumCup.Change change)
        {
            ResetVisuals();
            if (change == RumCup.Change.Spent)
            {
                Sync();
                return;
            }

            if (change == RumCup.Change.Charged)
            {
                Sync();
                _animation = counter.transform.DOScale(_scale * pulseScale, pulseDuration / 2f)
                    .SetEase(Ease.OutQuad).SetLoops(2, LoopType.Yoyo);
            }
            else
            {
                bool lost = change == RumCup.Change.Expired;
                counter.text = "0";
                counter.color = lost ? lossColor : activeColor;
                float amplitude = lost ? shakeDistance : tilt;
                float radians = 2f * Mathf.PI * (lost ? shakes : swings);
                _animation = DOVirtual.Float(0f, 1f, lost ? lossDuration : activationDuration, t =>
                {
                    float offset = amplitude * (1f - t) * Mathf.Sin(radians * t);
                    if (lost)
                        icon.anchoredPosition = _position + Vector2.right * offset;
                    else
                        icon.localRotation = _rotation * Quaternion.Euler(0, 0, offset);
                }).SetEase(Ease.Linear);
            }

            _animation.OnComplete(() =>
            {
                _animation = null;
                ResetVisuals();
                Sync();
            });
        }

#if UNITY_EDITOR
        [ContextMenu("Preview/Charge")]
        private void PreviewCharge() => Play(RumCup.Change.Charged);

        [ContextMenu("Preview/Activation")]
        private void PreviewActivation() => Play(RumCup.Change.Activated);

        [ContextMenu("Preview/Loss")]
        private void PreviewLoss() => Play(RumCup.Change.Expired);

        [ContextMenu("Preview/Charge", true)]
        [ContextMenu("Preview/Activation", true)]
        [ContextMenu("Preview/Loss", true)]
        private bool CanPreview() => Application.isPlaying && isActiveAndEnabled;
#endif
    }
}
