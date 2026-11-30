using System;
using System.Linq;
using System.Collections;
using Gameplay.Cards;
using Gameplay.Cards.Effects;
using Gameplay.Characters;
using Gameplay.Relics;
using UI;
using UnityEngine;
using Gameplay.Rewards;
using Gameplay.Animation;

namespace Gameplay.Combat
{
    public class CombatController : MonoBehaviour
    {
        private Turns _currentTurn;
        [SerializeField] private Player player;
        [SerializeField] private Enemy enemy;
        [SerializeField] private Deck.Deck deck;
        [SerializeField] private RumCup rumCup;
        [SerializeField] private PlayerHandUI playerHandUI;
        [SerializeField] private EnemyIntentUI enemyIntentUI;
        [SerializeField] private EnergyUI energyUI;
        [SerializeField] private TurnNotificationUI turnNotificationUI;
        [SerializeField] private RewardController rewardController;
        [SerializeField] private EnemyAnimationController enemyAnimationController;
        [SerializeField] private PlayerAnimationController playerAnimationController;
        [SerializeField] private CameraShake cameraShake;
        
        [Header("Turn Settings")]
        [SerializeField] private float enemyTurnEndDelay = 1f;

        private CombatState _combatState;
        public event Action<CombatState> OnCombatEnded;

        private void Awake()
        {
            player.OnDeath += HandlePlayerDeath;
            enemy.OnDeath += HandleEnemyDeath;
            player.OnHealthDamageTaken += HandlePlayerHealthDamageTaken;
            enemy.OnDamageReceived += HandleEnemyDamageReceived;
            player.OnDamageReceived += HandlePlayerDamageReceived;

        }

        private void OnDestroy()
        {
            if (player != null)
            {
                player.OnDeath -= HandlePlayerDeath;
                player.OnHealthDamageTaken -= HandlePlayerHealthDamageTaken;
                player.OnDamageReceived -= HandlePlayerDamageReceived;
            }

            if (enemy != null)
            {
                enemy.OnDeath -= HandleEnemyDeath;
                enemy.OnDamageReceived -= HandleEnemyDamageReceived;
            }
        }

        private void Start()
        {
            _combatState = CombatState.InProgress;
            StartCoroutine(PlayerTurn());
        }
        
        private void Update()
        {
            if (_combatState != CombatState.InProgress)
                return;
            
            if (Input.GetKeyDown(KeyCode.B))
            {
                foreach (var card in deck.Hand)
                {
                    if (card.Name == "Bash")
                    {
                        PlayCard(card);
                        break;
                    }
                }
            }

            if (Input.GetKeyDown(KeyCode.G))
            {
                foreach (var card in deck.Hand)
                {
                    if (card.Name == "Strike")
                    {
                        PlayCard(card);
                        break;
                    }
                }
            }

            if (Input.GetKeyDown(KeyCode.D))
            {
                foreach (var card in deck.Hand)
                {
                    if (card.Name == "Defend")
                    {
                        PlayCard(card);
                        break;
                    }
                }
            }

            if (Input.GetKeyDown(KeyCode.C))
            {
                EndPlayerTurn();
            }
            
            if (Input.GetKeyDown(KeyCode.F8))
            {
                enemy.TakeDamage(enemy.CurrentHealth);
            }

            if (Input.GetKeyDown(KeyCode.S))
            {
                foreach (var card in deck.Hand)
                {
                    Debug.Log($"Hand card: {card.Name}");
                }

                foreach (var card in deck.Hand)
                {
                    if (card.Name == "Strike")
                    {
                        PlayCard(card);
                        break;
                    }
                }
            }
            
            // Тест: полный блок — атака 8 полностью поглощается
            if (Input.GetKeyDown(KeyCode.F2))
            {
                player.ResetBlock();
                player.GainBlock(8);
                Debug.Log("[DAMAGE TEST] Player block set to 8");
            }

// Тест: смешанный урон — 5 блока и 3 HP
            if (Input.GetKeyDown(KeyCode.F3))
            {
                player.ResetBlock();
                player.GainBlock(5);
                Debug.Log("[DAMAGE TEST] Player block set to 5");
            }

// Тест: чистый урон по HP
            if (Input.GetKeyDown(KeyCode.F4))
            {
                player.ResetBlock();
                Debug.Log("[DAMAGE TEST] Player block set to 0");
            }
            
            if (Input.GetKeyDown(KeyCode.F5))
            {
                enemy.Block = 5;
                enemy.TakeDamage(5, player.transform);
            }

            if (Input.GetKeyDown(KeyCode.F6))
            {
                enemy.ResetBlock();
                enemy.TakeDamage(5, player.transform);
            }

            if (Input.GetKeyDown(KeyCode.F7))
            {
                enemy.Block = 5;
                enemy.TakeDamage(8, player.transform);
            }
        }


        private void EndPlayerTurn()
        {
            if (_combatState != CombatState.InProgress)
                return;

            if (_currentTurn == Turns.PlayerTurn)
            {
                deck.DiscardHand();
                playerHandUI.DiscardHand();
                rumCup.ResetAfterTurn();

                StartCoroutine(EnemyTurn());
            }
        }
        
        public void HandleEndTurnButtonClicked()
        {
            EndPlayerTurn();
        }

        private IEnumerator PlayerTurn()
        {
            if (_combatState != CombatState.InProgress)
                yield break;

            // Блокируем действия игрока на время уведомления.
            _currentTurn = Turns.EnemyTurn;

            yield return StartCoroutine(
                turnNotificationUI.ShowTurnNotification("ХОД ИГРОКА")
            );

            if (_combatState != CombatState.InProgress)
                yield break;

            player.ResetEnergy();
            energyUI.PlayTurnStartAnimation();
            
            player.ResetBlock();

            deck.DrawCards(5);

            Debug.Log($"Cards in hand: {deck.Hand.Count}");

            playerHandUI.AddCardsToHand(deck.Hand);

            // Показываем следующее намерение врага.
            yield return StartCoroutine(enemyIntentUI.FadeIn());

            // Только теперь разрешаем игроку действовать.
            _currentTurn = Turns.PlayerTurn;

            Debug.Log("Player turn " + _currentTurn);
        }
        
        private IEnumerator EnemyTurn()
        {
            if (_combatState != CombatState.InProgress)
                yield break;

            _currentTurn = Turns.EnemyTurn;

            // Сначала уведомление.
            yield return StartCoroutine(
                turnNotificationUI.ShowTurnNotification("ХОД ПРОТИВНИКА")
            );

            if (_combatState != CombatState.InProgress)
                yield break;

            // Затем анимация намерения.
            yield return StartCoroutine(enemyIntentUI.PlayScalePulse());
            yield return StartCoroutine(enemyIntentUI.FadeOut());

            Debug.Log("Enemy turn");
            Debug.Log($"[BLOCK TEST] Enemy Block at turn start: {enemy.Block}");

            enemy.ResetBlock();

            EnemyAction action = enemy.ExecuteIntent();

            switch (action.Intent)
            {
                case EnemyIntent.Attack:
                    Debug.Log($"Enemy attacks player for {action.Value} damage");

                    yield return StartCoroutine(
                        enemyAnimationController.PlayAttackAnimation(
                            player.transform,
                            () => player.TakeDamage(action.Value, enemy.transform)
                        )
                    );

                    break;

                case EnemyIntent.Block:
                    enemy.Block = action.Value;
                    Debug.Log($"Enemy blocked: {enemy.Block}");
                    break;
            }

            if (_combatState != CombatState.InProgress)
                yield break;

            enemy.ReduceVulnerable();
            enemy.ChooseNextIntent();

            Debug.Log("Enemy turn End");

            // Пауза после завершения действий врага.
            yield return new WaitForSeconds(enemyTurnEndDelay);

            // Начинаем ход игрока.
            yield return StartCoroutine(PlayerTurn());
        }
        
        public bool PlayCard(Card card)
        {
            if (_combatState != CombatState.InProgress ||
                _currentTurn != Turns.PlayerTurn)
            {
                return false;
            }
            Debug.Log("PlayCard called");
            if (deck.Hand.Contains(card))
            {
                Debug.Log("Card is in hand");
                Debug.Log($"Card cost: {card.EnergyCost}, Current energy: {player.CurrentEnergy}");
                if (card.EnergyCost <= player.CurrentEnergy)
                {
                    Debug.Log("Enough energy");
                    CardEffect chosenEffect = rumCup.ChooseCard(card);

                    player.SpendEnergy(card.EnergyCost);
                    foreach (var effect in card.CardEffects)
                    {
                        if (effect == chosenEffect)
                        {
                            if (effect is DamageEffect)
                                ((DamageEffect)effect).ExecuteMultiplier(player, enemy,
                                    rumCup.GetEffectMultiplier(effect));
                            else if (effect is BlockEffect)
                                ((BlockEffect)effect).ExecuteMultiplier(player, enemy,
                                    rumCup.GetEffectMultiplier(effect));
                            rumCup.ConsumeBonus();
                        }

                        else
                        {
                            effect.Execute(player, enemy);
                        }
                    }

                    deck.DiscardCard(card);
                    rumCup.RegisterCardPlayed();
                    return true;
                }

                energyUI?.PlayInsufficientEnergyFeedback();
            }

            return false;
        }
        
        private void HandlePlayerDeath()
        {
            _combatState = CombatState.Defeat;
            Debug.Log("COMBAT: Player died");
            OnCombatEnded?.Invoke(CombatState.Defeat);
        }
        
        private void HandleEnemyDeath()
        {
            _combatState = CombatState.Victory;
            Debug.Log("COMBAT: Enemy died");

            rewardController.GenerateRewards();

            OnCombatEnded?.Invoke(CombatState.Victory);
        }
        
        private void HandlePlayerHealthDamageTaken(int damage)
        {
            playerAnimationController.PlayHitReaction(
                enemyAnimationController.transform
            );
        }
        
        private void HandleEnemyDamageReceived(DamageResult result)
        {
            enemyAnimationController.PlayHitReaction();
            cameraShake.Shake(CameraShake.ShakePreset.Light);
        }

        private void HandlePlayerDamageReceived(DamageResult result)
        {
            cameraShake.Shake(CameraShake.ShakePreset.Medium);
        }
       
    }
}
