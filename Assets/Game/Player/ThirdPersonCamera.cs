using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField, Min(0f)] private float pivotHeight = 1.5f;
        [SerializeField, Min(0.1f)] private float distance = 4f;
        [SerializeField] private float yaw;
        [SerializeField] private float pitch = 15f;
        [SerializeField, Range(0f, 89f)] private float lookUpLimit = 60f;
        [SerializeField, Range(0f, 89f)] private float lookDownLimit = 75f;

        [SerializeField] private LayerMask obstructionMask = Physics.DefaultRaycastLayers;
        [SerializeField, Min(0.01f)] private float obstructionRadius = 0.25f;
        [SerializeField, Min(0f)] private float obstructionPadding = 0.05f;
        [SerializeField, Min(0.1f)] private float returnSpeed = 8f;

        private float currentDistance;

        private Quaternion YawRotation => Quaternion.Euler(0f, yaw, 0f);
        public Vector3 PlanarForward => YawRotation * Vector3.forward;
        public Vector3 PlanarRight => YawRotation * Vector3.right;

        private void OnEnable()
        {
            pitch = Mathf.Clamp(pitch, -lookUpLimit, lookDownLimit);
            currentDistance = distance;
        }

        public void ApplyLook(Vector2 angleDelta)
        {
            yaw = Mathf.Repeat(yaw + angleDelta.x, 360f);
            pitch = Mathf.Clamp(pitch - angleDelta.y, -lookUpLimit, lookDownLimit);
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            Vector3 pivot = target.position + Vector3.up * pivotHeight;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 direction = rotation * Vector3.back;
            float availableDistance = distance;

            if (Physics.SphereCast(pivot, obstructionRadius, direction, out RaycastHit hit,
                    distance, obstructionMask, QueryTriggerInteraction.Ignore))
            {
                availableDistance = Mathf.Max(0f, hit.distance - obstructionPadding);
            }

            if (availableDistance < currentDistance)
            {
                currentDistance = availableDistance;
            }
            else
            {
                float blend = 1f - Mathf.Exp(-returnSpeed * Time.deltaTime);
                currentDistance = Mathf.Lerp(currentDistance, availableDistance, blend);
            }

            transform.SetPositionAndRotation(pivot + direction * currentDistance, rotation);
        }
    }
}
