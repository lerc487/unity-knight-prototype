using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerCombat))]
    public sealed class PlayerCombatFeedback : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Renderer bodyRenderer;
        [SerializeField] private bool showPhaseColors;
        [SerializeField] private Color startupTint = new(1f, 0.72f, 0.12f);
        [SerializeField] private Color activeTint = new(1f, 0.24f, 0.12f);
        [SerializeField] private Color recoveryTint = new(0.65f, 0.38f, 0.9f);
        [SerializeField] private Color dodgeTint = new(0.12f, 0.43f, 1f);

        private PlayerCombat combat;
        private MaterialPropertyBlock properties;
        private Color normalTint;
        private PlayerCombat.ActionPhase shownPhase;

        private void Awake()
        {
            combat = GetComponent<PlayerCombat>();
            Material material = bodyRenderer != null ? bodyRenderer.sharedMaterial : null;
            if (material == null || !material.HasProperty(BaseColor))
            {
                return;
            }

            properties = new MaterialPropertyBlock();
            bodyRenderer.GetPropertyBlock(properties);
            normalTint = properties.HasColor(BaseColor) ? properties.GetColor(BaseColor) : material.GetColor(BaseColor);
        }

        private void LateUpdate()
        {
            PlayerCombat.ActionPhase phase = showPhaseColors ? combat.Phase : PlayerCombat.ActionPhase.Ready;
            if (phase == shownPhase)
            {
                return;
            }

            shownPhase = phase;
            SetTint(phase switch
            {
                PlayerCombat.ActionPhase.AttackStartup => startupTint,
                PlayerCombat.ActionPhase.AttackActive => activeTint,
                PlayerCombat.ActionPhase.AttackRecovery => recoveryTint,
                PlayerCombat.ActionPhase.Dodge => dodgeTint,
                _ => normalTint
            });
        }

        private void OnDisable()
        {
            if (shownPhase != PlayerCombat.ActionPhase.Ready)
            {
                SetTint(normalTint);
                shownPhase = PlayerCombat.ActionPhase.Ready;
            }
        }

        private void SetTint(Color tint)
        {
            if (bodyRenderer == null || properties == null)
            {
                return;
            }

            bodyRenderer.GetPropertyBlock(properties);
            properties.SetColor(BaseColor, tint);
            bodyRenderer.SetPropertyBlock(properties);
        }
    }
}
