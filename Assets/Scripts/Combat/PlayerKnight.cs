using System;
using UnityEngine;

namespace ParryKnight
{
    public enum KnightState { Normal, Attack, Parry, Hurt, Dead }

    public class PlayerKnight : Fighter
    {
        [Header("Run")]
        public float runSpeed = 7.5f;
        public float groundAccel = 90f;
        public float airAccel = 50f;

        [Header("Jump")]
        public float jumpVelocity = 16f;
        public float gravity = 52f;
        public float fallGravityMultiplier = 1.5f;
        public float jumpCutMultiplier = 0.45f;
        public float maxFall = 22f;
        [Tooltip("Frames after leaving the ground in which a jump still works.")]
        public int coyoteFrames = 6;

        [Header("Input buffer")]
        [Tooltip("Frames a press is remembered while the knight is busy (attack/parry/jump).")]
        public int bufferFrames = 8;

        [Header("Attacks")]
        public AttackData[] combo;

        [Header("Parry")]
        [Tooltip("Frames the parry stance catches attacks.")]
        public int parryWindow = 12;
        [Tooltip("The first N frames of the window count as a perfect parry.")]
        public int perfectWindow = 5;
        [Tooltip("Frames of recovery after a parry that caught nothing.")]
        public int whiffRecovery = 22;

        [Header("Getting hit")]
        public int hitstunFrames = 20;
        public int invulnerableFrames = 50;

        public KnightState State { get; private set; } = KnightState.Normal;
        public int StateFrame { get; private set; }
        public int ComboIndex { get; private set; }
        public AttackData CurrentAttack => State == KnightState.Attack ? combo[ComboIndex] : null;
        public bool HitThisSwing { get; set; }
        public bool Invulnerable => invulnLeft > 0 || State == KnightState.Dead;
        public bool IsParrying => State == KnightState.Parry && StateFrame < parryWindow;
        public bool ParryIsPerfect => StateFrame < perfectWindow;
        public float MoveInput => moveX;

        public event Action<int> AttackStarted;          // combo index
        public event Action<bool> Parried;               // perfect?
        public event Action ParryWhiffed;
        public event Action ParryPressed;

        [Tooltip("When the enemy's centre is closer than this, attacks turn to face him.")]
        public float attackAssistRange = 1.6f;
        public bool HasAttackTarget { get; set; }
        public float AttackTargetX { get; set; }
        public event Action Hurt;
        public event Action Died;
        public event Action Jumped;
        public event Action Landed;

        float moveX;
        bool jumpHeld;
        int jumpBuffer, attackBuffer, parryBuffer;
        int coyoteLeft, invulnLeft;
        bool parryCaught;
        bool cutPending;

        // ---- Input surface (called by PlayerInputBridge, touch controls, or eval) ----
        public void SetMove(float x) => moveX = Mathf.Clamp(x, -1f, 1f);
        public void PressJump() { jumpBuffer = bufferFrames; jumpHeld = true; }
        public void ReleaseJump() { jumpHeld = false; cutPending = true; }
        public void PressAttack() => attackBuffer = bufferFrames;
        public void PressParry() { parryBuffer = bufferFrames; ParryPressed?.Invoke(); }

        public override void SimTick()
        {
            StateFrame++;
            if (invulnLeft > 0) invulnLeft--;
            if (jumpBuffer > 0) jumpBuffer--;
            if (attackBuffer > 0) attackBuffer--;
            if (parryBuffer > 0) parryBuffer--;
            coyoteLeft = Grounded ? coyoteFrames : Mathf.Max(0, coyoteLeft - 1);

            switch (State)
            {
                case KnightState.Normal: TickNormal(); break;
                case KnightState.Attack: TickAttack(); break;
                case KnightState.Parry:  TickParry();  break;
                case KnightState.Hurt:   TickHurt();   break;
                case KnightState.Dead:   ApplyFriction(groundAccel); break;
            }

            float g = Velocity.y < 0f ? gravity * fallGravityMultiplier : gravity;
            bool wasGrounded = Grounded;
            Integrate(g, maxFall);
            if (JustLanded && !wasGrounded) Landed?.Invoke();
        }

        void TickNormal()
        {
            // Buffered actions, in priority order: parry beats attack beats jump.
            if (parryBuffer > 0) { StartParry(); return; }
            if (attackBuffer > 0) { StartAttack(0); return; }

            float target = moveX * runSpeed;
            float accel = Grounded ? groundAccel : airAccel;
            Velocity.x = Mathf.MoveTowards(Velocity.x, target, accel * Arena.Dt);
            if (Mathf.Abs(moveX) > 0.2f) Facing = moveX > 0f ? 1 : -1;

            if (jumpBuffer > 0 && coyoteLeft > 0)
            {
                jumpBuffer = 0;
                coyoteLeft = 0;
                Velocity.y = jumpVelocity;
                cutPending = !jumpHeld;
                LeaveGround();
                Jumped?.Invoke();
            }

            // Variable jump height: releasing early cuts the rise.
            if (cutPending && !Grounded && Velocity.y > 0f)
            {
                Velocity.y *= jumpCutMultiplier;
                cutPending = false;
            }
            if (Grounded) cutPending = false;
        }

        void StartAttack(int index)
        {
            attackBuffer = 0;
            ComboIndex = Mathf.Clamp(index, 0, combo.Length - 1);
            SetState(KnightState.Attack);
            HitThisSwing = false;
            if (Mathf.Abs(moveX) > 0.2f) Facing = moveX > 0f ? 1 : -1; // last chance to turn
            // Standing inside the enemy (e.g. a guard-broken Warden), always swing toward him.
            if (HasAttackTarget && Mathf.Abs(AttackTargetX - Position.x) < attackAssistRange)
                Facing = AttackTargetX >= Position.x ? 1 : -1;
            AttackStarted?.Invoke(ComboIndex);
        }

        void TickAttack()
        {
            var a = combo[ComboIndex];
            int f = StateFrame;
            Velocity.x = a.IsActive(f) ? a.lungeSpeed * Facing : Mathf.MoveTowards(Velocity.x, 0f, groundAccel * Arena.Dt);

            // Parry can cancel recovery: defense always beats offense once the swing is out.
            if (parryBuffer > 0 && f >= a.startup + a.active) { StartParry(); return; }

            bool canCancel = a.cancelFrom >= 0 && f >= a.cancelFrom && ComboIndex + 1 < combo.Length;
            if (canCancel && attackBuffer > 0) { StartAttack(ComboIndex + 1); return; }

            if (f >= a.Total) SetState(KnightState.Normal);
        }

        void StartParry()
        {
            parryBuffer = 0;
            parryCaught = false;
            SetState(KnightState.Parry);
            ApplyFriction(groundAccel * 4f);
        }

        void TickParry()
        {
            ApplyFriction(groundAccel);
            if (parryCaught)
            {
                // A successful parry hands control straight back (a riposte opening).
                SetState(KnightState.Normal);
                return;
            }
            if (StateFrame == parryWindow) ParryWhiffed?.Invoke();
            if (StateFrame >= parryWindow + whiffRecovery) SetState(KnightState.Normal);
        }

        void TickHurt()
        {
            ApplyFriction(groundAccel * 0.5f);
            if (StateFrame >= hitstunFrames) SetState(KnightState.Normal);
        }

        void ApplyFriction(float accel) => Velocity.x = Mathf.MoveTowards(Velocity.x, 0f, accel * Arena.Dt);

        void SetState(KnightState s) { State = s; StateFrame = 0; }

        // ---- Called by the CombatDirector ----
        public void OnParrySuccess(bool perfect, int attackerDir)
        {
            parryCaught = true;
            Facing = attackerDir;
            invulnLeft = Mathf.Max(invulnLeft, 12);
            Velocity.x = -attackerDir * (perfect ? 2f : 4f); // a small push back
            Parried?.Invoke(perfect);
        }

        public void TakeHit(int damage, int fromDir, float knockback)
        {
            if (Invulnerable) return;
            Hp = Mathf.Max(0, Hp - damage);
            Facing = -fromDir;
            Velocity = new Vector2(fromDir * knockback, 6f);
            LeaveGround();
            invulnLeft = invulnerableFrames;
            if (Hp <= 0) { SetState(KnightState.Dead); Died?.Invoke(); }
            else { SetState(KnightState.Hurt); Hurt?.Invoke(); }
        }

        public Rect AttackHitbox
        {
            get
            {
                var a = combo[ComboIndex];
                return Arena.WorldBox(Position, Facing, a.hitboxOffset, a.hitboxSize);
            }
        }
    }
}
