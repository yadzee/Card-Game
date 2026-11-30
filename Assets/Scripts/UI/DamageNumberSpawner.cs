using Gameplay.Characters;
using Gameplay.Combat;
using UnityEngine;
using Gameplay.Animation;

namespace UI
{
    public class DamageNumberSpawner : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Player player;
        [SerializeField] private Enemy enemy;
        [SerializeField] private SpriteRenderer playerVisual;
        [SerializeField] private SpriteRenderer enemyVisual;
        [SerializeField] private DamageNumber damageNumberPrefab;
        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private SlashEffect slashEffectPrefab;

        [Header("Spawn Settings")]
        [SerializeField] private float spawnHeightOffset = 0.25f;

        private RectTransform _canvasRect;

        private void Awake()
        {
            _canvasRect = targetCanvas.transform as RectTransform;
        }

        private void OnEnable()
        {
            if (player != null)
                player.OnDamageReceived += HandlePlayerDamageReceived;

            if (enemy != null)
                enemy.OnDamageReceived += HandleEnemyDamageReceived;
        }

        private void OnDisable()
        {
            if (player != null)
                player.OnDamageReceived -= HandlePlayerDamageReceived;

            if (enemy != null)
                enemy.OnDamageReceived -= HandleEnemyDamageReceived;
        }

        private void HandlePlayerDamageReceived(DamageResult result)
        {
            SpawnDamageNumbers(
                playerVisual,
                result,
                Vector2.right,
                true
            );
        }

        private void HandleEnemyDamageReceived(DamageResult result)
        {
            SpawnDamageNumbers(
                enemyVisual,
                result,
                Vector2.left,
                false
            );
        }
        
        private void SpawnSlashEffect(SpriteRenderer target, bool flipX)
        {
            SlashEffect slashEffect = Instantiate(
                slashEffectPrefab,
                target.bounds.center,
                Quaternion.identity
            );

            slashEffect.GetComponent<SpriteRenderer>().flipX = flipX;
        }
        
        private void SpawnDamageNumbers(
            SpriteRenderer target,
            DamageResult result,
            Vector2 movementDirection,
            bool flipSlash)
        {
            Bounds bounds = target.bounds;
            SpawnSlashEffect(target, flipSlash);

            // Красное число HP — над персонажем.
            Vector3 healthSpawnPosition = new Vector3(
                bounds.center.x,
                bounds.max.y + spawnHeightOffset,
                bounds.center.z
            );

            // Синее число блока — в центре персонажа.
            Vector3 blockSpawnPosition = bounds.center;

            Vector2 healthScreenPosition =
                worldCamera.WorldToScreenPoint(healthSpawnPosition);

            Vector2 blockScreenPosition =
                worldCamera.WorldToScreenPoint(blockSpawnPosition);

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _canvasRect,
                healthScreenPosition,
                targetCanvas.worldCamera,
                out Vector2 healthLocalPosition
            );

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _canvasRect,
                blockScreenPosition,
                targetCanvas.worldCamera,
                out Vector2 blockLocalPosition
            );

            if (result.BlockDamage > 0)
            {
                SpawnNumber(
                    result.BlockDamage,
                    DamageNumberType.Block,
                    blockLocalPosition,
                    movementDirection
                );
            }

            if (result.HealthDamage > 0)
            {
                SpawnNumber(
                    result.HealthDamage,
                    DamageNumberType.Health,
                    healthLocalPosition,
                    movementDirection
                );
            }
            
        }        private void SpawnNumber(
            int amount,
            DamageNumberType type,
            Vector2 position,
            Vector2 direction)
        {
            DamageNumber damageNumber = Instantiate(
                damageNumberPrefab,
                _canvasRect
            );

            RectTransform damageRect =
                damageNumber.transform as RectTransform;

            damageRect.anchoredPosition = position;

            damageNumber.Play(amount, type, direction);
        }
        
    }
}
