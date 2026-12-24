using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Gameplay.Cards.Effects;
using Gameplay.Deck;
using Gameplay.Relics;
using Tools.UI.Card;
using UnityEngine;

namespace UI
{
    public sealed class RumCupHandUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RumCup cup;
        [SerializeField] private UiPlayerHand hand;
        [SerializeField] private Deck deck;
        [SerializeField, Tooltip("Тот же источник цветов, который использует DamageNumberSpawner.")]
        private DamageNumber numberColors;

        [Header("Icon column")]
        [SerializeField, Tooltip("Центр первой иконки в локальных координатах карты. X вправо, Y вверх.")]
        private Vector2 offset = new Vector2(0.056f, 0.123f);
        [SerializeField, Range(0.01f, 0.1f), Tooltip("Высота иконки в локальных единицах карты.")]
        private float size = 0.052f;
        [SerializeField, Min(0), Tooltip("Зазор по вертикали в локальных единицах карты.")]
        private float spacing = 0.003f;

        [Header("Shared glint")]
        [SerializeField, Min(0.05f), Tooltip("Длительность одного проблеска, с.")]
        private float duration = 0.38f;
        [SerializeField, Min(0), Tooltip("Пауза между проблесками, с.")]
        private float interval = 1.2f;
        [SerializeField, Range(0, 1), Tooltip("Прирост яркости до исходного цвета спрайта, доля.")]
        private float intensity = 0.28f;
        [SerializeField, Range(1, 1.5f), Tooltip("Масштаб в пике проблеска, множитель.")]
        private float peakScale = 1.12f;

        private readonly List<UiCardLink> _shown = new();
        private float _start;
        private float _duration, _interval, _intensity, _peakScale;
        private bool _preview;

        private void OnEnable()
        {
            cup.Changed += OnCupChanged;
            hand.OnPileChanged += OnHandChanged;
            BeginGlint();
            Refresh();
        }

        private void OnDisable()
        {
            if (cup != null) cup.Changed -= OnCupChanged;
            if (hand != null) hand.OnPileChanged -= OnHandChanged;
            _preview = false;
            Hide();
        }

        private void OnCupChanged(RumCup.Change change)
        {
            _preview = false;
            BeginGlint();
            Refresh();
        }

        private void BeginGlint()
        {
            _start = Time.time;
            _duration = duration;
            _interval = interval;
            _intensity = intensity;
            _peakScale = peakScale;
        }

        private void OnHandChanged(IUiCard[] cards) => Refresh();

        private void Hide()
        {
            foreach (var link in _shown)
            {
                if (link == null) continue;
                link.DescriptionText.text = link.Card.Description;
                var column = link.RelicIcons;
                column.gameObject.SetActive(false);
                Layout(column, size, Color.white);
            }
            _shown.Clear();
        }

        private void Refresh()
        {
            Hide();
            if ((!cup.IsActive && !_preview) || hand.Cards == null) return;

            foreach (var card in hand.Cards)
            {
                // The played card stays in the visual hand until its lift/hold finishes.
                if (card.MonoBehavior == null || !card.MonoBehavior.TryGetComponent(out UiCardLink link)
                    || link.RelicIcons == null || !deck.Hand.Contains(link.Card)) continue;

                var effect = RumCup.FirstSuitableEffect(link.Card);
                if (effect == null) continue;

                link.RelicIcons.gameObject.SetActive(true);
                if (cup.IsActive)
                    link.DescriptionText.text = FormatBonus(link.Card.Description, effect);
                _shown.Add(link);
            }
        }

        // CardData contains authored Russian text, not a numeric template. Match both
        // the effect's unit and its actual value, leaving unrelated numbers intact.
        private static readonly Regex DamageValue = new Regex(
            @"(?<![\w.,-])\d+(?=\s+урон(?:а|у)?\b)", RegexOptions.IgnoreCase);
        private static readonly Regex BlockValue = new Regex(
            @"(?<![\w.,-])\d+(?=\s+(?:к\s+)?блок(?:а|у|ов)?\b)", RegexOptions.IgnoreCase);

        private string FormatBonus(string text, CardEffect effect)
        {
            if (string.IsNullOrEmpty(text) || numberColors == null) return text;
            int amount, boosted;
            Regex pattern;
            DamageNumberType type;
            switch (effect)
            {
                case DamageEffect damage:
                    amount = damage.Amount();
                    boosted = damage.Amount(RumCup.EffectMultiplier);
                    pattern = DamageValue;
                    type = DamageNumberType.Health;
                    break;
                case BlockEffect block:
                    amount = block.Amount();
                    boosted = block.Amount(RumCup.EffectMultiplier);
                    pattern = BlockValue;
                    type = DamageNumberType.Block;
                    break;
                default:
                    return text;
            }

            for (Match match = pattern.Match(text); match.Success; match = match.NextMatch())
            {
                if (!int.TryParse(match.Value, out int value) || value != amount) continue;
                string color = ColorUtility.ToHtmlStringRGB(numberColors.GetColor(type));
                return text.Insert(match.Index + match.Length, $"\u00A0<color=#{color}>(+{boosted - amount})</color>");
            }
            return text;
        }

        private void LateUpdate()
        {
            float elapsed = Time.time - _start;
            if (_preview && elapsed >= _duration)
            {
                _preview = false;
                Refresh();
            }
            if (_shown.Count == 0) return;

            if (elapsed >= _duration + _interval)
            {
                BeginGlint();
                elapsed = 0f;
            }
            float phase = elapsed / _duration;
            float pulse = phase < 1f ? Mathf.Sin(phase * Mathf.PI) : 0f;
            float brightness = 1f - _intensity * (1f - pulse);
            float height = size * Mathf.Lerp(1f, _peakScale, pulse);
            var color = new Color(brightness, brightness, brightness, 1);

            foreach (var link in _shown)
                if (link != null) Layout(link.RelicIcons, height, color);
        }

        private void Layout(Transform column, float height, Color color)
        {
            column.localPosition = offset;
            // The hand scales card width and height differently. Keep the sprite proportional.
            Vector3 scale = column.parent.lossyScale;
            float aspect = Mathf.Abs(scale.y) / Mathf.Max(0.001f, Mathf.Abs(scale.x));
            int row = 0;
            for (int i = 0; i < column.childCount; i++)
            {
                Transform child = column.GetChild(i);
                if (!child.gameObject.activeSelf || !child.TryGetComponent(out SpriteRenderer icon)
                    || icon.sprite == null) continue;

                float factor = height / icon.sprite.bounds.size.y;
                child.localPosition = Vector3.up * (row++ * (size * _peakScale + spacing));
                child.localScale = new Vector3(aspect * factor, factor, 1);
                icon.color = color;
            }
        }

#if UNITY_EDITOR
        [ContextMenu("Preview/Glint")]
        private void PreviewGlint()
        {
            _preview = true;
            BeginGlint();
            Refresh();
        }

        [ContextMenu("Preview/Glint", true)]
        private bool CanPreview() => Application.isPlaying && isActiveAndEnabled;
#endif
    }
}
