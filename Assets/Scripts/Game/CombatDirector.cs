using UnityEngine;

namespace ParryKnight
{
    // Runs the fight on a fixed 60 Hz tick and resolves every hit, in a fixed order, once per tick:
    // knight -> boss -> boss attacks vs knight -> shockwaves vs knight -> knight attacks vs boss.
    // Hit-stop freezes these ticks rather than Time.timeScale, so it never fights pause or slow motion.
    [DefaultExecutionOrder(-50)]
    public class CombatDirector : MonoBehaviour
    {
        public GameLoop loop;
        public PlayerKnight knight;
        public WardenBoss boss;
        public FeelDirector feel;

        [Tooltip("Hit-stop frames for a normal and a perfect parry.")]
        public int parryHitstop = 9;
        public int perfectParryHitstop = 14;
        public int hurtHitstop = 7;
        [Tooltip("Above this height the knight passes over the Warden instead of being pushed.")]
        public float crossOverHeight = 0.5f;
        [Tooltip("A parry pressed within this many frames after a gold strike hit counts as LATE.")]
        public int lateWindow = 20;
        [Tooltip("A gold strike that hits within this many frames after a parry press counts as EARLY.")]
        public int earlyWindow = 45;

        public int Frame { get; private set; }
        public int HitstopLeft { get; private set; }

        float accumulator;
        int lastParryableHitFrame = -999;
        int lastParryPressFrame = -999;

        void Start()
        {
            boss.Seed(1337 + loop.Attempt);
            // Timing coaching, decided when a gold strike lands on the knight: a parry pressed shortly
            // before it was EARLY; one pressed shortly after it is LATE.
            knight.ParryPressed += () =>
            {
                lastParryPressFrame = Frame;
                if (loop.State == RunState.Running && Frame - lastParryableHitFrame <= lateWindow)
                {
                    lastParryableHitFrame = -999;
                    lastParryPressFrame = -999;   // this press was spent on the strike that already landed
                    feel?.Timing(early: false);
                }
            };
        }

        void Update()
        {
            if (loop.State != RunState.Running && loop.State != RunState.Won && loop.State != RunState.Lost) return;

            accumulator += Mathf.Min(Time.deltaTime, 0.1f);
            while (accumulator >= Arena.Dt)
            {
                accumulator -= Arena.Dt;
                Step();
            }
        }

        public void HitStop(int frames) => HitstopLeft = Mathf.Max(HitstopLeft, frames);

        void Step()
        {
            if (HitstopLeft > 0) { HitstopLeft--; return; }
            Frame++;

            knight.HasAttackTarget = boss.State != WardenState.Dead;
            knight.AttackTargetX = boss.Position.x;
            knight.SimTick();
            boss.SimTick();
            SeparateBodies();
            if (loop.State != RunState.Running) return; // after the final blow the bodies settle, nobody gets hit

            ResolveBossAttack();
            ResolveShockwaves();
            ResolveKnightAttack();

            if (boss.Hp <= 0) loop.Win();
            else if (knight.Hp <= 0) { loop.Lose(); boss.StandDown(); }
        }

        void ResolveBossAttack()
        {
            if (!boss.IsAttackActive || boss.HitThisSwing) return;
            var box = boss.AttackHitbox;
            if (!box.Overlaps(knight.Hurtbox)) return;

            var a = boss.CurrentAttack;
            int dirToBoss = boss.Position.x >= knight.Position.x ? 1 : -1;
            bool facingBoss = knight.Facing == dirToBoss;
            boss.HitThisSwing = true;

            if (a.parryable && knight.IsParrying && facingBoss)
            {
                bool perfect = knight.ParryIsPerfect;
                knight.OnParrySuccess(perfect, dirToBoss);
                lastParryPressFrame = -999;
                boss.OnParried(perfect);
                loop.Parries++;
                if (perfect) loop.PerfectParries++;
                HitStop(perfect ? perfectParryHitstop : parryHitstop);
                feel?.Parry(ContactPoint(box, knight.Hurtbox), perfect);
                return;
            }

            if (knight.Invulnerable) return;
            if (a.parryable && loop.State == RunState.Running)
            {
                if (Frame - lastParryPressFrame <= earlyWindow) { feel?.Timing(early: true); lastParryableHitFrame = -999; lastParryPressFrame = -999; }
                else lastParryableHitFrame = Frame;
            }
            knight.TakeHit(a.damage, -dirToBoss, a.knockback);
            loop.HitsTaken++;
            HitStop(hurtHitstop);
            feel?.KnightHurt(ContactPoint(box, knight.Hurtbox));
        }

        void ResolveShockwaves()
        {
            var waves = boss.Shockwaves;
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                var box = boss.ShockwaveBox(waves[i]);
                if (!box.Overlaps(knight.Hurtbox) || knight.Invulnerable) continue;
                knight.TakeHit(boss.slam.damage, waves[i].dir, boss.slam.knockback);
                loop.HitsTaken++;
                boss.ClearShockwave(i);
                HitStop(hurtHitstop);
                feel?.KnightHurt(ContactPoint(box, knight.Hurtbox));
                return;
            }
        }

        void ResolveKnightAttack()
        {
            var a = knight.CurrentAttack;
            if (a == null || knight.HitThisSwing || !a.IsActive(knight.StateFrame)) return;
            var box = knight.AttackHitbox;
            if (!box.Overlaps(boss.Hurtbox)) return;

            knight.HitThisSwing = true;
            bool wasBroken = boss.State == WardenState.Broken;
            boss.TakeHit(a);
            HitStop(wasBroken ? a.hitstop + 3 : a.hitstop);
            feel?.KnightHitBoss(ContactPoint(box, boss.Hurtbox), wasBroken);
        }

        // Bodies don't overlap: the knight is pushed out of the Warden (and, against a wall, the
        // Warden is pushed instead). A broken Warden can be walked through to reposition.
        void SeparateBodies()
        {
            if (boss.State == WardenState.Dead || boss.State == WardenState.Broken || knight.State == KnightState.Dead) return;
            float minDist = knight.halfWidth + boss.halfWidth;
            float dx = knight.Position.x - boss.Position.x;
            if (Mathf.Abs(dx) >= minDist) return;
            // Airborne, the knight vaults over the Warden; the push only applies on the ground, and on
            // landing it resolves toward whichever side the knight is on by then.
            if (knight.Position.y > crossOverHeight) return;

            float dir = Mathf.Approximately(dx, 0f) ? -boss.Facing : Mathf.Sign(dx);
            knight.Position.x += dir * (minDist - Mathf.Abs(dx));
            float min = Arena.MinX + knight.halfWidth, max = Arena.MaxX - knight.halfWidth;
            if (knight.Position.x < min) { boss.Position.x += min - knight.Position.x; knight.Position.x = min; }
            if (knight.Position.x > max) { boss.Position.x -= knight.Position.x - max; knight.Position.x = max; }
        }

        static Vector2 ContactPoint(Rect a, Rect b)
        {
            float xMin = Mathf.Max(a.xMin, b.xMin), xMax = Mathf.Min(a.xMax, b.xMax);
            float yMin = Mathf.Max(a.yMin, b.yMin), yMax = Mathf.Min(a.yMax, b.yMax);
            return new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f);
        }
    }
}
