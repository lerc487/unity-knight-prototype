using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float moveSpeed = 4.5f;
        [SerializeField, Min(0f)] private float turnSpeed = 720f;
        [SerializeField, Min(0f)] private float gravity = 25f;
        [SerializeField, Min(0f)] private float groundStickSpeed = 5f;
        [SerializeField, Min(0f)] private float maxFallSpeed = 30f;
        [SerializeField, Min(0f)] private float jumpHeight = 1.25f;

        private CharacterController characterController;
        private float verticalSpeed;
        private float jumpElapsed;
        private float jumpDuration;

        public bool IsGrounded => characterController != null && characterController.isGrounded && !IsJumping;
        public bool IsJumping { get; private set; }
        public float JumpProgress => IsJumping ? Mathf.Clamp01(jumpElapsed / jumpDuration) : 0f;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
        }

        public bool TryJump()
        {
            if (!IsGrounded || jumpHeight <= 0f || gravity <= 0f)
                return false;

            verticalSpeed = Mathf.Sqrt(2f * gravity * jumpHeight);
            jumpDuration = 2f * verticalSpeed / gravity;
            jumpElapsed = 0f;
            IsJumping = true;
            return true;
        }

        public void Move(Vector3 worldDirection, float deltaTime)
        {
            worldDirection.y = 0f;
            MoveWithVelocity(Vector3.ClampMagnitude(worldDirection, 1f) * moveSpeed, deltaTime);
        }

        public void MoveWithVelocity(Vector3 planarVelocity, float deltaTime)
        {
            MovePlanar(planarVelocity, deltaTime, faceDisplacement: true);
        }

        public void MoveWithLockedFacing(Vector3 planarVelocity, float deltaTime)
        {
            MovePlanar(planarVelocity, deltaTime, faceDisplacement: false);
        }

        public void MoveGuarded(Vector3 worldDirection, float speedMultiplier, float deltaTime)
        {
            worldDirection.y = 0f;
            Vector3 velocity = Vector3.ClampMagnitude(worldDirection, 1f) * (moveSpeed * speedMultiplier);
            MoveWithLockedFacing(velocity, deltaTime);
        }

        private void MovePlanar(Vector3 planarVelocity, float deltaTime, bool faceDisplacement)
        {
            if (deltaTime <= 0f)
                return;

            planarVelocity.y = 0f;
            Vector3 previousPosition = transform.position;
            Vector3 displacement = planarVelocity * deltaTime;
            displacement.y = AdvanceVerticalMotion(deltaTime);
            CollisionFlags collisions = characterController.Move(displacement);

            if (IsJumping)
                jumpElapsed += deltaTime;
            if ((collisions & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
                verticalSpeed = 0f;
            if ((collisions & CollisionFlags.Below) != 0 && verticalSpeed <= 0f)
            {
                IsJumping = false;
                verticalSpeed = -groundStickSpeed;
            }

            if (faceDisplacement && planarVelocity.sqrMagnitude > 0f)
                Face(transform.position - previousPosition, deltaTime);
        }

        public void Face(Vector3 direction, float deltaTime)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.000001f)
                return;

            Quaternion facing = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * deltaTime);
        }

        private float AdvanceVerticalMotion(float deltaTime)
        {
            if (IsGrounded)
            {
                verticalSpeed = -groundStickSpeed;
                return verticalSpeed * deltaTime;
            }

            float previousSpeed = verticalSpeed;
            verticalSpeed = Mathf.Max(verticalSpeed - gravity * deltaTime, -maxFallSpeed);
            return 0.5f * (previousSpeed + verticalSpeed) * deltaTime;
        }
    }
}
