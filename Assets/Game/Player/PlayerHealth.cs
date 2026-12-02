using Game.Combat;
using UnityEngine;

namespace Game.Player
{
    public enum DefenseOutcome
    {
        Block,
        SwordParry,
        ShieldCounter
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerCombat), typeof(PlayerResources))]
    public sealed class PlayerHealth : MonoBehaviour, IHitReceiver
    {
        [SerializeField, Min(0f)] private float shieldChargePerDamage = 8f;

        private PlayerCombat combat;
        private PlayerResources resources;
        private PlayerLoadout loadout;

        public event System.Action<DefenseOutcome, Vector3> DefenseContact;

        public int CurrentHealth => resources != null ? resources.Health : 0;
        public bool IsAlive => CurrentHealth > 0;

        private void Awake()
        {
            combat = GetComponent<PlayerCombat>();
            resources = GetComponent<PlayerResources>();
            loadout = GetComponent<PlayerLoadout>();
        }

        public void ReceiveHit(int damage, Vector3 sourcePosition)
        {
            if (!IsAlive || damage <= 0 || combat.IsDodgeInvulnerable)
                return;

            if (combat.CanBlockFrom(sourcePosition))
                DefenseContact?.Invoke(DefenseOutcome.Block, sourcePosition);
            else
                ApplyDamage(damage);
        }

        public void ReceiveEnemyAttack(int damage, Vector3 source, EnemyAttackType type, IStaggerReceiver attacker)
        {
            if (!IsAlive || damage <= 0 || combat.IsDodgeInvulnerable)
                return;

            if (combat.TryCounter(type, attacker))
            {
                DefenseOutcome outcome = type == EnemyAttackType.Yellow
                    ? DefenseOutcome.SwordParry
                    : DefenseOutcome.ShieldCounter;
                DefenseContact?.Invoke(outcome, source);
                return;
            }

            if (type == EnemyAttackType.Red)
            {
                ApplyDamage(damage);
                return;
            }

            ReceiveHit(damage, source);
        }

        private void ApplyDamage(int damage)
        {
            int previousHealth = CurrentHealth;
            resources.TakeDamage(damage);
            if (loadout != null && loadout.Mode == WeaponMode.Shield)
                resources.AddBlueCharge((previousHealth - CurrentHealth) * shieldChargePerDamage);
        }
    }
}
