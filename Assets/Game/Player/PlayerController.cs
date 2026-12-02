using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInput), typeof(PlayerMotor), typeof(PlayerCombat))]
    [RequireComponent(typeof(PlayerLoadout), typeof(PlayerResources))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private ThirdPersonCamera view;
        [SerializeField, Min(0f)] private float mouseSensitivity = 0.15f;
        [SerializeField, Min(0f)] private float gamepadLookSpeed = 180f;
        [SerializeField, Range(0.05f, 1f)] private float guardMoveMultiplier = 0.45f;

        private PlayerInput playerInput;
        private PlayerMotor motor;
        private PlayerCombat combat;
        private PlayerLoadout loadout;
        private PlayerResources resources;
        private InputAction moveAction;
        private InputAction lookAction;
        private InputAction attackAction;
        private InputAction dodgeAction;
        private InputAction jumpAction;
        private InputAction blockAction;
        private readonly InputAction[] skillActions = new InputAction[WeaponSkillSet.SlotCount];
        private InputAction switchWeaponAction;
        private InputAction resetAction;
        private int firstMouseLookFrame;
        private bool guardExhausted;
        private bool resetting;

        private void Start()
        {
            playerInput = GetComponent<PlayerInput>();
            motor = GetComponent<PlayerMotor>();
            combat = GetComponent<PlayerCombat>();
            loadout = GetComponent<PlayerLoadout>();
            resources = GetComponent<PlayerResources>();

            // PlayerInput has initialized this player's actions by the time Start runs.
            InputActionMap actions = playerInput.actions?.FindActionMap("Player");
            moveAction = actions?.FindAction("Move");
            lookAction = actions?.FindAction("Look");
            attackAction = actions?.FindAction("Attack");
            dodgeAction = actions?.FindAction("Dodge");
            jumpAction = actions?.FindAction("Jump");
            blockAction = actions?.FindAction("Block");
            switchWeaponAction = actions?.FindAction("SwitchWeapon");
            resetAction = actions?.FindAction("ResetEncounter");
            bool hasSkills = actions != null;
            for (int index = 0; index < skillActions.Length; index++)
            {
                skillActions[index] = actions?.FindAction($"Skill{index + 1}");
                hasSkills &= skillActions[index] != null;
            }

            if (view == null || moveAction == null || lookAction == null || attackAction == null
                || dodgeAction == null || jumpAction == null || blockAction == null || !hasSkills
                || switchWeaponAction == null || resetAction == null)
            {
                Debug.LogError("PlayerController requires a camera and the configured Player input actions.", this);
                enabled = false;
                return;
            }

            if (Application.isFocused)
                SetCursorLocked(true);
        }

        private void Update()
        {
            UpdateCursorLock();
            if (Application.isFocused && resetAction.WasPressedThisFrame())
                ResetEncounter();
            if (resetting)
                return;

            float deltaTime = Time.deltaTime;
            bool usingGamepad = playerInput.currentControlScheme == "Gamepad";
            bool acceptsInput = resources.IsAlive && Application.isFocused
                && (usingGamepad || Cursor.lockState == CursorLockMode.Locked);
            Vector3 worldDirection = Vector3.zero;
            UpdateGuard(acceptsInput, deltaTime);

            if (acceptsInput)
            {
                bool canReadLookAndAttack = usingGamepad || Time.frameCount >= firstMouseLookFrame;
                if (canReadLookAndAttack)
                {
                    // The mouse reports a frame delta. A held stick represents a rotation speed.
                    float lookScale = usingGamepad ? gamepadLookSpeed * deltaTime : mouseSensitivity;
                    view.ApplyLook(lookAction.ReadValue<Vector2>() * lookScale);
                }

                Vector2 move = moveAction.ReadValue<Vector2>();
                worldDirection = view.PlanarRight * move.x + view.PlanarForward * move.y;
                if (motor.IsGrounded && switchWeaponAction.WasPressedThisFrame())
                    loadout.TrySwitchMode();
                TryStartAction(worldDirection, canReadLookAndAttack);
            }

            bool guarding = combat.IsBlocking;
            if (combat.IsDashSlashing)
                motor.MoveWithLockedFacing(combat.GetActionVelocity(deltaTime), deltaTime);
            else if (combat.BlocksMovement)
                motor.MoveWithVelocity(combat.GetActionVelocity(deltaTime), deltaTime);
            else if (guarding)
            {
                motor.Face(view.PlanarForward, deltaTime);
                motor.MoveGuarded(worldDirection, guardMoveMultiplier, deltaTime);
            }
            else
                motor.Move(worldDirection, deltaTime);

            if (!motor.IsGrounded)
                combat.SetGuardHeld(false);
            combat.Advance(deltaTime);
            resources.Advance(deltaTime, guarding);
        }

        private void UpdateGuard(bool acceptsInput, float deltaTime)
        {
            bool pressed = blockAction.IsPressed();
            if (!pressed)
                guardExhausted = false;

            bool canGuard = acceptsInput && pressed && !guardExhausted && motor.IsGrounded && !combat.BlocksMovement;
            if (canGuard && !combat.CanMaintainGuard(deltaTime))
            {
                guardExhausted = true;
                canGuard = false;
                loadout.ShowNotice("精力不足 · 松开右键恢复");
            }

            combat.SetGuardHeld(canGuard);
        }

        public void ResetEncounter()
        {
            if (resetting || gameObject.scene.buildIndex < 0)
                return;

            resetting = true;
            SceneManager.LoadSceneAsync(gameObject.scene.buildIndex);
        }

        private void TryStartAction(Vector3 worldDirection, bool canReadAttack)
        {
            if (!motor.IsGrounded || !combat.CanStartAction)
                return;
            if (dodgeAction.WasPressedThisFrame() && combat.TryStartDodge(worldDirection))
                return;
            if (jumpAction.WasPressedThisFrame() && motor.TryJump())
                return;
            for (int index = 0; index < skillActions.Length; index++)
            {
                if (skillActions[index].WasPressedThisFrame() && loadout.TryUseSlot(index))
                    return;
            }
            if (canReadAttack && attackAction.WasPressedThisFrame())
                combat.TryStartAttack();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                ReleaseControl();
        }

        private void OnDisable()
        {
            ReleaseControl();
        }

        private void ReleaseControl()
        {
            SetCursorLocked(false);
            if (combat != null)
                combat.SetGuardHeld(false);
        }

        private void UpdateCursorLock()
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                SetCursorLocked(false);
            else if (Application.isFocused && Cursor.lockState != CursorLockMode.Locked &&
                     Mouse.current?.leftButton.wasPressedThisFrame == true)
                SetCursorLocked(true);
        }

        private void SetCursorLocked(bool locked)
        {
            if (locked)
            {
                // Use the capture click to lock the pointer and ignore the resulting pointer motion.
                firstMouseLookFrame = Time.frameCount + 2;
            }

            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        }
    }
}
