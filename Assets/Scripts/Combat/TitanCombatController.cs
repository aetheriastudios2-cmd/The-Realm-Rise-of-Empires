using System.Collections.Generic;
using UnityEngine;
using Titanforge.Core;
using Titanforge.Titans;

namespace Titanforge.Combat
{
    /// <summary>Current behavior state of a Titan on the battlefield.</summary>
    public enum CombatState
    {
        Idle,
        Moving,
        Attacking,
        Dead
    }

    /// <summary>
    /// Drives one TitanUnit's in-battle behavior: finding the nearest enemy,
    /// moving into range, and attacking on cooldown (basic attacks and
    /// abilities). Pure gameplay logic - visuals/animation should listen to
    /// this controller's state rather than the other way around.
    /// </summary>
    [RequireComponent(typeof(TitanUnit))]
    public class TitanCombatController : MonoBehaviour
    {
        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        [Header("Detection")]
        [Tooltip("How far this Titan can see enemies, independent of its attack range.")]
        [Min(0.1f)] [SerializeField] private float detectionRange = 12f;

        [Header("Live State (Inspector-Friendly)")]
        [SerializeField] private CombatState state = CombatState.Idle;
        [SerializeField] private MonoBehaviour currentTargetDebugView;
        [SerializeField] private float basicAttackCooldownRemaining = 0f;
        [SerializeField] private List<float> abilityCooldownsRemaining = new List<float>();

        private TitanUnit _unit;
        private ICombatTarget _currentTarget;

        private void Awake()
        {
            _unit = GetComponent<TitanUnit>();

            if (_unit == null)
            {
                Debug.LogError("[TitanCombatController] No TitanUnit found on this GameObject - combat controller will be disabled.");
                enabled = false;
                return;
            }

            _unit.OnDied += HandleOwnerDied;
            _unit.OnRespawned += HandleOwnerRespawned;
        }

        private void OnDestroy()
        {
            if (_unit != null)
            {
                _unit.OnDied -= HandleOwnerDied;
                _unit.OnRespawned -= HandleOwnerRespawned;
            }
        }

        private void Update()
        {
            if (_unit == null || _unit.IsDead)
            {
                return;
            }

            EnsureAbilityCooldownListSize();
            TickCooldowns(Time.deltaTime);

            if (_currentTarget == null || _currentTarget.IsDead)
            {
                AcquireTarget();
            }

            if (_currentTarget == null)
            {
                state = CombatState.Idle;
                return;
            }

            float distance = Vector3.Distance(transform.position, _currentTarget.TargetTransform.position);

            if (distance > _unit.Stats.attackRange)
            {
                MoveTowardTarget();
            }
            else
            {
                AttemptAttack();
            }
        }

        private void EnsureAbilityCooldownListSize()
        {
            int abilityCount = _unit.Data != null && _unit.Data.abilities != null ? _unit.Data.abilities.Count : 0;

            while (abilityCooldownsRemaining.Count < abilityCount)
            {
                abilityCooldownsRemaining.Add(0f);
            }

            while (abilityCooldownsRemaining.Count > abilityCount)
            {
                abilityCooldownsRemaining.RemoveAt(abilityCooldownsRemaining.Count - 1);
            }
        }

        private void TickCooldowns(float deltaTime)
        {
            basicAttackCooldownRemaining = Mathf.Max(0f, basicAttackCooldownRemaining - deltaTime);

            for (int i = 0; i < abilityCooldownsRemaining.Count; i++)
            {
                abilityCooldownsRemaining[i] = Mathf.Max(0f, abilityCooldownsRemaining[i] - deltaTime);
            }
        }

        private void AcquireTarget()
        {
            if (BattlefieldManager.Instance == null)
            {
                if (enableDebugLogs)
                {
                    Debug.LogWarning("[TitanCombatController] BattlefieldManager.Instance is null - cannot search for targets.");
                }
                return;
            }

            _currentTarget = BattlefieldManager.Instance.FindNearestEnemy(_unit.UnitFaction, transform.position, detectionRange);
            currentTargetDebugView = _currentTarget as MonoBehaviour;

            if (_currentTarget != null && enableDebugLogs)
            {
                Debug.Log($"[TitanCombatController:{name}] Acquired target {currentTargetDebugView?.name}.");
            }
        }

        private void MoveTowardTarget()
        {
            state = CombatState.Moving;
            Vector3 direction = (_currentTarget.TargetTransform.position - transform.position).normalized;
            transform.position += direction * _unit.Stats.moveSpeed * Time.deltaTime;

            if (direction.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(direction);
            }
        }

        private void AttemptAttack()
        {
            state = CombatState.Attacking;

            // Try to use an ability first if any are off cooldown, otherwise fall back to a basic attack.
            int readyAbilityIndex = FindReadyAbilityIndex();
            if (readyAbilityIndex >= 0)
            {
                UseAbility(readyAbilityIndex);
                return;
            }

            if (basicAttackCooldownRemaining <= 0f)
            {
                PerformBasicAttack();
            }
        }

        private int FindReadyAbilityIndex()
        {
            if (_unit.Data == null || _unit.Data.abilities == null)
            {
                return -1;
            }

            for (int i = 0; i < _unit.Data.abilities.Count && i < abilityCooldownsRemaining.Count; i++)
            {
                if (abilityCooldownsRemaining[i] <= 0f)
                {
                    return i;
                }
            }

            return -1;
        }

        private void PerformBasicAttack()
        {
            if (_currentTarget == null)
            {
                return;
            }

            TitanElement defenderElement = GetTargetElement(_currentTarget);
            int damage = TitanBattleCombat.CalculateBasicAttackDamage(_unit, defenderElement, out bool wasCritical);

            _currentTarget.TakeDamage(damage);
            basicAttackCooldownRemaining = _unit.Stats.attackCooldownSeconds;

            if (enableDebugLogs)
            {
                Debug.Log($"[TitanCombatController:{name}] Basic attack hits {currentTargetDebugView?.name} for {damage}{(wasCritical ? " (CRIT)" : "")}.");
            }
        }

        private void UseAbility(int abilityIndex)
        {
            if (_currentTarget == null || _unit.Data == null)
            {
                return;
            }

            TitanAbility ability = _unit.Data.abilities[abilityIndex];

            switch (ability.effectType)
            {
                case AbilityEffectType.Heal:
                    int healAmount = Mathf.RoundToInt(_unit.Stats.attack * ability.powerMultiplier);
                    _unit.Heal(healAmount);
                    if (enableDebugLogs)
                    {
                        Debug.Log($"[TitanCombatController:{name}] Used '{ability.abilityName}' to heal for {healAmount}.");
                    }
                    break;

                case AbilityEffectType.BuffAttack:
                case AbilityEffectType.BuffDefense:
                    // Buff abilities modify the caster's own resolved stats temporarily.
                    ApplyTemporaryBuff(ability);
                    break;

                case AbilityEffectType.Stun:
                case AbilityEffectType.Damage:
                default:
                    TitanElement defenderElement = GetTargetElement(_currentTarget);
                    int damage = TitanBattleCombat.CalculateAbilityDamage(_unit, defenderElement, ability, out bool wasCritical);
                    _currentTarget.TakeDamage(damage);

                    if (enableDebugLogs)
                    {
                        Debug.Log($"[TitanCombatController:{name}] Used '{ability.abilityName}' on {currentTargetDebugView?.name} for {damage}{(wasCritical ? " (CRIT)" : "")}.");
                    }
                    break;
            }

            if (abilityIndex < abilityCooldownsRemaining.Count)
            {
                abilityCooldownsRemaining[abilityIndex] = ability.cooldownSeconds;
            }
        }

        private void ApplyTemporaryBuff(TitanAbility ability)
        {
            TitanStats buffed = _unit.Stats;

            if (ability.effectType == AbilityEffectType.BuffAttack)
            {
                buffed.attack = Mathf.CeilToInt(buffed.attack * ability.powerMultiplier);
            }
            else if (ability.effectType == AbilityEffectType.BuffDefense)
            {
                buffed.defense = Mathf.CeilToInt(buffed.defense * ability.powerMultiplier);
            }

            _unit.ApplyStatOverride(buffed);

            if (enableDebugLogs)
            {
                Debug.Log($"[TitanCombatController:{name}] Used '{ability.abilityName}' to buff self.");
            }
        }

        private static TitanElement GetTargetElement(ICombatTarget target)
        {
            return target is TitanUnit titan ? titan.Element : TitanElement.Earth;
        }

        private void HandleOwnerDied(TitanUnit unit)
        {
            state = CombatState.Dead;
            _currentTarget = null;
        }

        private void HandleOwnerRespawned(TitanUnit unit)
        {
            state = CombatState.Idle;
            basicAttackCooldownRemaining = 0f;
            abilityCooldownsRemaining.Clear();
        }
    }
}
