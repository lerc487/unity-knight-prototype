using UnityEngine;

namespace Game.Player
{
    public enum WeaponMode { Sword, Shield }

    [CreateAssetMenu(menuName = "Combat/Weapon Skill Set")]
    public sealed class WeaponSkillSet : ScriptableObject
    {
        public const int SlotCount = 4;

        [SerializeField] private WeaponSkill[] slots = new WeaponSkill[SlotCount];

        public WeaponSkill GetSkill(int index) => index >= 0 && index < SlotCount && index < slots.Length
            ? slots[index]
            : null;
    }
}
