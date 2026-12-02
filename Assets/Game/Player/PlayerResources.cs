using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerResources : MonoBehaviour
    {
        [Header("Health")]
        [SerializeField, Min(1)] private int maxHealth = 5;

        [Header("Stamina")]
        [SerializeField, Min(1f)] private float maxStamina = 100f;
        [SerializeField, Min(0f)] private float staminaRecoveryPerSecond = 22f;

        [Header("Mana")]
        [SerializeField, Min(1f)] private float maxMana = 100f;
        [SerializeField, Min(0f)] private float manaRecoveryPerSecond = 4f;

        [Header("Counter charge")]
        [SerializeField, Min(1f)] private float maxRedCharge = 100f;
        [SerializeField, Min(1f)] private float maxBlueCharge = 100f;

        private float stamina;
        private float mana;
        private float redCharge;
        private float blueCharge;

        public int Health { get; private set; }
        public int MaxHealth => maxHealth;
        public float Mana => mana;
        public float StaminaFraction => stamina / maxStamina;
        public float ManaFraction => mana / maxMana;
        public float RedChargeFraction => redCharge / maxRedCharge;
        public float BlueChargeFraction => blueCharge / maxBlueCharge;
        public bool IsAlive => Health > 0;

        private void Awake()
        {
            ResetResources();
        }

        public void ResetResources()
        {
            Health = maxHealth;
            stamina = maxStamina;
            mana = maxMana;
            redCharge = 0f;
            blueCharge = 0f;
        }

        public bool TrySpendStamina(float amount)
        {
            if (!IsAlive || !(amount >= 0f) || amount > stamina)
            {
                return false;
            }

            stamina -= amount;
            return true;
        }

        public bool TrySpendMana(float amount)
        {
            if (!IsAlive || !(amount >= 0f) || amount > mana)
            {
                return false;
            }

            mana -= amount;
            return true;
        }

        public void RestoreMana(float amount)
        {
            if (amount > 0f)
            {
                mana = Mathf.Min(maxMana, mana + amount);
            }
        }

        public void AddRedCharge(float amount)
        {
            if (amount > 0f)
            {
                redCharge = Mathf.Min(maxRedCharge, redCharge + amount);
            }
        }

        public void AddBlueCharge(float amount)
        {
            if (amount > 0f)
            {
                blueCharge = Mathf.Min(maxBlueCharge, blueCharge + amount);
            }
        }

        public void TakeDamage(int damage)
        {
            if (damage > 0)
            {
                Health = Mathf.Max(0, Health - damage);
            }
        }

        public void Advance(float deltaTime, bool holdingGuard)
        {
            if (!IsAlive || !(deltaTime > 0f))
            {
                return;
            }

            if (!holdingGuard)
            {
                stamina = Mathf.Min(maxStamina, stamina + staminaRecoveryPerSecond * deltaTime);
            }

            RestoreMana(manaRecoveryPerSecond * deltaTime);
        }
    }
}
