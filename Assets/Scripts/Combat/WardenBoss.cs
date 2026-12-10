using System;
using System.Collections.Generic;
using UnityEngine;

namespace ParryKnight
{
    public enum WardenState { Idle, Walk, Attack, Staggered, Broken, Dead }

    public class WardenBoss : Fighter
    {
        [Header("References")]
        public PlayerKnight target;

        [Header("Moves")]
        public AttackData slash;
        public AttackData lunge;
        public AttackData slam;          // unparryable: jump the shockwaves

        [Header("Posture")]
        public float maxPosture = 100f;
        [Tooltip("Frames without posture damage before posture starts to recover.")]
        public int postureRecoverDelay = 100;
        public float postureRecoverPerFrame = 0.22f;
        public int brokenFrames = 150;
        public float brokenDamageMultiplier = 3f;

        [Header("Behaviour")]
        public float walkSpeed = 3f;
        public Vector2Int idleFramesRange = new Vector2Int(28, 60);
        public int staggerFrames = 34;
        [Range(0f, 1f)] public float phaseTwoAt = 0.5f;
        [Tooltip("Telegraphs are this much shorter in phase two.")]
        [Range(0.4f, 1f)] public float phaseTwoTelegraphScale = 0.75f;

        [Header("Shockwave")]
        public float shockwaveSpeed = 10f;
        public int shockwaveLife = 80;
        public Vector2 shockwaveSize = new Vector2(0.9f, 0.9f);

        public WardenState State { get; private set; } = WardenState.Idle;
        public int StateFrame { get; private set; }
        public AttackData CurrentAttack { get; private set; }
        public int TelegraphFrames { get; private set; }
        public float Posture { get; private set; }
        public bool HitThisSwing { get; set; }
        public bool PhaseTwo => Hp <= Mathf.CeilToInt(maxHp * phaseTwoAt);
        public float Hp01 => (float)Hp / maxHp;
        public float Posture01 => Posture / maxPosture;
        public IReadOnlyList<Shockwave> Shockwaves => shockwaves;

        public event Action<AttackData> TelegraphStarted;
        public event Action<AttackData> AttackActive;
        public event Action<bool> GotParried;     // perfect?
        public event Action GuardBroken;
        public event Action<int> Damaged;          // amount
        public event Action Died;
        public event Action SlamLanded;

        public struct Shockwave { public float x; public int dir; public int age; }

        readonly List<Shockwave> shockwaves = new List<Shockwave>();
        System.Random rng = new System.Random(1337);
        int idleLeft = 40;
        int noPostureDamageFrames;
        AttackData lastAttack;
        bool chainPending;

        public void Seed(int seed) => rng = new System.Random(seed);

        public bool IsAttackActive => State == WardenState.Attack && CurrentAttack != null &&
                                      StateFrame >= TelegraphFrames &&
                                      StateFrame < TelegraphFrames + CurrentAttack.active;

        // Frames until the current gold strike reaches the knight: the parry cue the view draws.
        // Slash: the first active frame. Lunge: when the travelling hitbox will meet the knight.
        // -1 when there is no parryable strike coming.
        public int FramesUntilImpact(PlayerKnight k)
        {
            if (State != WardenState.Attack || CurrentAttack == null || !CurrentAttack.parryable || HitThisSwing) return -1;
            var a = CurrentAttack;
            int toActive = TelegraphFrames - StateFrame;
            if (toActive < -a.active) return -1;

            // Only a strike that can actually reach the knight gets a cue: he must be in front of the
            // Warden and within the swing's reach (plus the lunge's travel, plus a step of slack).
            float dx = k.Position.x - Position.x;
            if (Mathf.Abs(dx) > 0.3f && Mathf.Sign(dx) != Facing) return -1;
            float reach = a.hitboxOffset.x + a.hitboxSize.x * 0.5f + k.hurtboxSize.x * 0.5f;
            float gap = Mathf.Abs(dx) - reach;
            float lungeTravel = a.lungeSpeed > 0.5f ? a.lungeSpeed * Arena.Dt * Mathf.Max(0, Mathf.Min(a.active, a.active + toActive)) : 0f;
            if (gap > lungeTravel + cueSlack) return -1;

            int travel = 0;
            if (a.lungeSpeed > 0.5f)
            {
                travel = gap > 0f ? Mathf.CeilToInt(gap / (a.lungeSpeed * Arena.Dt)) : 0;
                travel = Mathf.Min(travel, a.active);
            }
            // Once active, toActive goes negative: only the remaining travel counts.
            int frames = Mathf.Max(toActive, 0) + travel;
            return frames >= 0 ? frames : -1;
        }

        public Rect AttackHitbox => Arena.WorldBox(Position, Facing, CurrentAttack.hitboxOffset, CurrentAttack.hitboxSize);

        public Rect ShockwaveBox(Shockwave s) =>
            new Rect(new Vector2(s.x - shockwaveSize.x * 0.5f, Arena.FloorY), shockwaveSize);

        // After the knight falls the Warden stops fighting: no new attacks, swings and shockwaves cancelled.
        [Tooltip("How far out of reach (units) the knight can be and still see the parry cue.")]
        public float cueSlack = 0.6f;
        public bool StandingDown { get; private set; }
        public void StandDown()
        {
            StandingDown = true;
            shockwaves.Clear();
            chainPending = false;
            if (State == WardenState.Attack || State == WardenState.Walk) SetState(WardenState.Idle);
        }

        public override void SimTick()
        {
            StateFrame++;
            if (StandingDown && State != WardenState.Dead)
            {
                if (State == WardenState.Attack || State == WardenState.Walk) SetState(WardenState.Idle);
                shockwaves.Clear();
                Brake();
                Integrate(60f, 30f);
                return;
            }
            TickPosture();
            TickShockwaves();

            switch (State)
            {
                case WardenState.Idle:      TickIdle(); break;
                case WardenState.Walk:      TickWalk(); break;
                case WardenState.Attack:    TickAttack(); break;
                case WardenState.Staggered: Brake(); if (StateFrame >= staggerFrames) ToIdle(18); break;
                case WardenState.Broken:    Brake(); if (StateFrame >= brokenFrames) { Posture = 0f; ToIdle(20); } break;
                case WardenState.Dead:      Brake(); break;
            }

            Integrate(60f, 30f);
        }

        void TickPosture()
        {
            if (State == WardenState.Broken || State == WardenState.Dead) return;
            noPostureDamageFrames++;
            if (noPostureDamageFrames > postureRecoverDelay)
                Posture = Mathf.Max(0f, Posture - postureRecoverPerFrame);
        }

        void TickShockwaves()
        {
            for (int i = shockwaves.Count - 1; i >= 0; i--)
            {
                var s = shockwaves[i];
                s.x += s.dir * shockwaveSpeed * Arena.Dt;
                s.age++;
                if (s.age > shockwaveLife || s.x < Arena.MinX - 1f || s.x > Arena.MaxX + 1f) shockwaves.RemoveAt(i);
                else shockwaves[i] = s;
            }
        }

        public void ClearShockwave(int index) { if (index >= 0 && index < shockwaves.Count) shockwaves.RemoveAt(index); }

        void TickIdle()
        {
            Brake();
            FaceTarget();
            if (--idleLeft > 0) return;
            Decide();
        }

        void Decide()
        {
            float dist = Mathf.Abs(target.Position.x - Position.x);

            if (chainPending)
            {
                chainPending = false;
                StartAttack(slash);
                return;
            }

            if (dist > 6.5f)
            {
                if (rng.NextDouble() < 0.45 && dist < 10f) { StartAttack(lunge); return; }
                SetState(WardenState.Walk);
                return;
            }

            // Weighted pick; no slam twice in a row so the fight keeps its parry rhythm.
            float wSlash = 50f, wLunge = dist > 2.5f ? 20f : 0f, wSlam = lastAttack == slam ? 0f : (PhaseTwo ? 32f : 24f);
            float roll = (float)rng.NextDouble() * (wSlash + wLunge + wSlam);
            if (roll < wSlash)
            {
                if (dist > 3.2f) { SetState(WardenState.Walk); return; }
                StartAttack(slash);
                chainPending = PhaseTwo && rng.NextDouble() < 0.6;
            }
            else if (roll < wSlash + wLunge) StartAttack(lunge);
            else StartAttack(slam);
        }

        void TickWalk()
        {
            FaceTarget();
            float dist = Mathf.Abs(target.Position.x - Position.x);
            Velocity.x = Facing * walkSpeed;
            if (dist < 2.8f || StateFrame > 100) { Velocity.x = 0f; Decide(); }
        }

        void StartAttack(AttackData a)
        {
            FaceTarget();
            CurrentAttack = a;
            lastAttack = a;
            TelegraphFrames = PhaseTwo ? Mathf.Max(8, Mathf.RoundToInt(a.startup * phaseTwoTelegraphScale)) : a.startup;
            HitThisSwing = false;
            SetState(WardenState.Attack);
            TelegraphStarted?.Invoke(a);
        }

        void TickAttack()
        {
            var a = CurrentAttack;
            int f = StateFrame;

            if (f == TelegraphFrames)
            {
                AttackActive?.Invoke(a);
                if (a == slam)
                {
                    shockwaves.Add(new Shockwave { x = Position.x + 1.2f, dir = 1 });
                    shockwaves.Add(new Shockwave { x = Position.x - 1.2f, dir = -1 });
                    SlamLanded?.Invoke();
                }
            }

            bool active = f >= TelegraphFrames && f < TelegraphFrames + a.active;
            Velocity.x = active ? a.lungeSpeed * Facing : Mathf.MoveTowards(Velocity.x, 0f, 40f * Arena.Dt);

            if (f >= TelegraphFrames + a.active + a.recovery)
                ToIdle(chainPending ? 6 : rng.Next(idleFramesRange.x, idleFramesRange.y));
        }

        void ToIdle(int frames) { idleLeft = frames; SetState(WardenState.Idle); }

        void Brake() => Velocity.x = Mathf.MoveTowards(Velocity.x, 0f, 40f * Arena.Dt);

        void FaceTarget()
        {
            if (target == null) return;
            Facing = target.Position.x >= Position.x ? 1 : -1;
        }

        void SetState(WardenState s) { State = s; StateFrame = 0; }

        // ---- Called by the CombatDirector ----
        public void OnParried(bool perfect)
        {
            float amount = CurrentAttack.postureOnParry * (perfect ? 1.5f : 1f);
            chainPending = false;
            Velocity.x = -Facing * (perfect ? 7f : 4f);
            GotParried?.Invoke(perfect);
            AddPosture(amount);
            if (State != WardenState.Broken) SetState(WardenState.Staggered);
        }

        public void TakeHit(AttackData a)
        {
            if (State == WardenState.Dead) return;
            bool broken = State == WardenState.Broken;
            int dmg = broken ? Mathf.RoundToInt(a.damage * brokenDamageMultiplier) : a.damage;
            Hp = Mathf.Max(0, Hp - dmg);
            Damaged?.Invoke(dmg);
            if (Hp <= 0)
            {
                shockwaves.Clear();
                SetState(WardenState.Dead);
                Died?.Invoke();
                return;
            }
            if (!broken) AddPosture(a.postureDamage);
        }

        void AddPosture(float amount)
        {
            if (State == WardenState.Broken || State == WardenState.Dead) return;
            noPostureDamageFrames = 0;
            Posture = Mathf.Min(maxPosture, Posture + amount);
            if (Posture >= maxPosture)
            {
                chainPending = false;
                CurrentAttack = null;
                SetState(WardenState.Broken);
                GuardBroken?.Invoke();
            }
        }
    }
}
