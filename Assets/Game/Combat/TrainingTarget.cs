using UnityEngine;

namespace Game.Combat
{
    [DisallowMultipleComponent]
    public sealed class TrainingTarget : MonoBehaviour, IHitReceiver
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private Color hitTint = new(1f, 0.92f, 0.3f);
        [SerializeField, Min(0.01f)] private float flashDuration = 0.2f;

        private MaterialPropertyBlock properties;
        private Color normalTint;
        private float flashRemaining;

        public int HitCount { get; private set; }

        private void Awake()
        {
            Material material = targetRenderer != null ? targetRenderer.sharedMaterial : null;
            if (material == null || !material.HasProperty(BaseColor))
            {
                return;
            }

            properties = new MaterialPropertyBlock();
            targetRenderer.GetPropertyBlock(properties);
            normalTint = properties.HasColor(BaseColor) ? properties.GetColor(BaseColor) : material.GetColor(BaseColor);
        }

        public void ReceiveHit(int damage, Vector3 sourcePosition)
        {
            if (damage <= 0 || !isActiveAndEnabled)
            {
                return;
            }

            HitCount++;
            flashRemaining = flashDuration;
            SetTint(hitTint);
        }

        private void Update()
        {
            if (flashRemaining <= 0f)
            {
                return;
            }

            flashRemaining -= Time.deltaTime;
            if (flashRemaining <= 0f)
            {
                SetTint(normalTint);
            }
        }

        private void OnDisable()
        {
            if (flashRemaining > 0f)
            {
                SetTint(normalTint);
                flashRemaining = 0f;
            }
        }

        private void SetTint(Color tint)
        {
            if (targetRenderer == null || properties == null)
            {
                return;
            }

            targetRenderer.GetPropertyBlock(properties);
            properties.SetColor(BaseColor, tint);
            targetRenderer.SetPropertyBlock(properties);
        }
    }
}
