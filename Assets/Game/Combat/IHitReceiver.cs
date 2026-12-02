using UnityEngine;

namespace Game.Combat
{
    public interface IHitReceiver
    {
        void ReceiveHit(int damage, Vector3 sourcePosition);
    }
}
