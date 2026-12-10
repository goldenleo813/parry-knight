using UnityEngine;

namespace ParryKnight
{
    // Shared body for the knight and the boss. Movement is integrated by the CombatDirector's fixed
    // 60 Hz tick (not by Update or the physics engine) so combat timing is frame-exact and repeatable.
    public abstract class Fighter : MonoBehaviour
    {
        [Header("Body")]
        public int maxHp = 5;
        public float halfWidth = 0.4f;
        public Vector2 hurtboxOffset = new Vector2(0f, 0.8f);
        public Vector2 hurtboxSize = new Vector2(0.8f, 1.6f);

        public Vector2 Position;
        public Vector2 Velocity;
        public int Facing = 1;
        public bool Grounded { get; protected set; } = true;
        public int Hp { get; protected set; }
        public bool JustLanded { get; private set; }

        public Rect Hurtbox => Arena.WorldBox(Position, 1, hurtboxOffset, hurtboxSize);

        protected virtual void Awake()
        {
            Position = transform.position;
            Hp = maxHp;
        }

        public abstract void SimTick();

        protected void Integrate(float gravity, float maxFall)
        {
            JustLanded = false;
            if (!Grounded)
                Velocity.y = Mathf.Max(Velocity.y - gravity * Arena.Dt, -maxFall);

            Position += Velocity * Arena.Dt;

            if (Position.y <= Arena.FloorY)
            {
                if (!Grounded && Velocity.y <= 0f) JustLanded = true;
                Position.y = Arena.FloorY;
                if (Velocity.y < 0f) Velocity.y = 0f;
                Grounded = true;
            }
            else
            {
                Grounded = false;
            }

            float min = Arena.MinX + halfWidth, max = Arena.MaxX - halfWidth;
            if (Position.x < min) { Position.x = min; if (Velocity.x < 0f) Velocity.x = 0f; }
            if (Position.x > max) { Position.x = max; if (Velocity.x > 0f) Velocity.x = 0f; }
        }

        protected void LeaveGround() { Grounded = false; }

        protected virtual void LateUpdate()
        {
            transform.position = new Vector3(Position.x, Position.y, transform.position.z);
        }
    }
}
