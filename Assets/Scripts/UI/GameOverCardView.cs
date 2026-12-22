using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace UI
{
    /// <summary>Visuals of the non-interactive card used only on defeat.</summary>
    [RequireComponent(typeof(SortingGroup))]
    public sealed class GameOverCardView : MonoBehaviour
    {
        [Serializable]
        public sealed class RevealSettings
        {
            public string title = "ПОСЛЕДНИЙ ШАНС";
            [TextArea(1, 3)] public string description = "Путь героя завершён";
            [Min(0)] public int energy = 3;

            [Header("At Impact")]
            [Range(0f, 1f)] public float initialDarkness = 0.52f;
            [Min(0.01f)] public float flashDuration = 0.22f;
            [Range(0f, 1f)] public float flashPeak = 0.95f;
            [Min(0.01f)] public float characterFadeDuration = 0.16f;
            [Min(0f)] public float detailsFadeDuration = 0.3f;
            [Min(0f)] public float titleDelay;
            [Min(0.01f)] public float titleFadeDuration = 0.18f;

            [Header("Description")]
            [Tooltip("Seconds relative to final arrival. Negative starts during the flight.")]
            public float descriptionOffset;
            [Min(1f)] public float charactersPerSecond = 42f;
        }

        [SerializeField] private SpriteRenderer frame;
        [SerializeField] private SpriteRenderer character;
        [SerializeField] private SpriteRenderer background;
        [SerializeField] private SpriteRenderer energy;
        [SerializeField] private TMP_Text energyText;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text description;

        private SpriteRenderer[] _sprites;
        private Color[] _colors;

        public void Prepare(SpriteRenderer hero)
        {
            var sorting = GetComponent<SortingGroup>();
            sorting.sortingLayerID = hero.sortingLayerID;
            sorting.sortingOrder = hero.sortingOrder + 100;

            // Background also owns the character's SpriteMask. Keep its GameObject active.
            background.enabled = false;
            character.enabled = false;
            energy.gameObject.SetActive(false);
            title.text = string.Empty;
            description.text = string.Empty;
            description.maxVisibleCharacters = 0;

            _sprites = GetComponentsInChildren<SpriteRenderer>(true);
            _colors = new Color[_sprites.Length];
            for (int i = 0; i < _sprites.Length; i++)
                _colors[i] = _sprites[i].color;
        }

        public void FadeInOverHero(float alpha, SpriteRenderer hero)
        {
            for (int i = 0; i < _sprites.Length; i++)
            {
                Color color = _colors[i];
                color.a *= alpha;
                _sprites[i].color = color;
            }

            if (alpha < 0.65f || hero.color.a <= 0f)
                return;

            Bounds cover = frame.bounds;
            Bounds target = hero.bounds;
            if (cover.min.x <= target.min.x && cover.max.x >= target.max.x &&
                cover.min.y <= target.min.y && cover.max.y >= target.max.y)
                HideHero(hero);
        }

        public IEnumerator Capture(SpriteRenderer hero, RevealSettings settings)
        {
            Color heroColor = hero.color;
            heroColor.a = 1f;
            HideHero(hero);
            character.sprite = hero.sprite;
            character.enabled = true;
            background.enabled = true;
            energy.gameObject.SetActive(true);
            energy.enabled = true;
            energyText.text = settings.energy.ToString();
            float energyAlpha = energyText.alpha;
            title.text = settings.title;
            description.text = settings.description;
            description.alpha = 1f;

            // The title, flash and details share a start time but finish independently.
            float duration = Mathf.Max(Mathf.Max(settings.flashDuration, settings.characterFadeDuration),
                Mathf.Max(settings.detailsFadeDuration, settings.titleDelay + settings.titleFadeDuration));
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float flash = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, settings.flashDuration));
                float whiten = Mathf.Sin(flash * Mathf.PI) * settings.flashPeak;
                float heroAlpha = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, settings.characterFadeDuration));
                float details = settings.detailsFadeDuration > 0f
                    ? Mathf.SmoothStep(0f, 1f, elapsed / settings.detailsFadeDuration) : 1f;

                for (int i = 0; i < _sprites.Length; i++)
                {
                    SpriteRenderer sprite = _sprites[i];
                    if (sprite == frame) continue;

                    Color original = sprite == character ? heroColor : _colors[i];
                    Color dimmed = Color.Lerp(original, Color.black, settings.initialDarkness);
                    Color color = Color.Lerp(Color.Lerp(dimmed, original, flash), Color.white, whiten);
                    color.a = original.a;
                    if (sprite == character) color.a *= heroAlpha;
                    if (sprite == background || sprite == energy) color.a *= details;
                    sprite.color = color;
                }

                energyText.alpha = energyAlpha * details;
                title.alpha = Mathf.Clamp01((elapsed - settings.titleDelay) / Mathf.Max(0.01f, settings.titleFadeDuration));
                yield return null;
            }

            for (int i = 0; i < _sprites.Length; i++)
                _sprites[i].color = _sprites[i] == character ? heroColor : _colors[i];
            energyText.alpha = energyAlpha;
            title.alpha = 1f;
        }

        public IEnumerator TypeDescription(RevealSettings settings, float flightDuration)
        {
            float delay = flightDuration + settings.descriptionOffset;
            if (delay > 0f)
                yield return new WaitForSeconds(delay);

            int length = description.text.Length;
            float elapsed = 0f;
            while (description.maxVisibleCharacters < length)
            {
                elapsed += Time.deltaTime;
                description.maxVisibleCharacters = Mathf.Min(length,
                    Mathf.FloorToInt(elapsed * Mathf.Max(1f, settings.charactersPerSecond)));
                yield return null;
            }
        }

        private static void HideHero(SpriteRenderer hero)
        {
            Color color = hero.color;
            color.a = 0f;
            hero.color = color;
        }
    }
}
