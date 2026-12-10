using UnityEngine;

namespace ParryKnight
{
    public class KnightView : FighterView
    {
        public PlayerKnight knight;
        public Transform body;
        public Transform head;
        public Transform cape;
        public Transform swordPivot;
        public SpriteRenderer parryGlint;

        [Header("Sword angles (degrees, facing right)")]
        public float restAngle = -25f;
        public float windupAngle = 110f;
        public float swingEndAngle = -75f;
        public float guardAngle = 80f;

        Vector3 bodyBase, headBase, capeBase;

        protected override void Awake()
        {
            base.Awake();
            bodyBase = body.localPosition;
            headBase = head.localPosition;
            capeBase = cape.localPosition;
        }

        void Start()
        {
            knight.Landed += () => Squash();
            knight.Hurt += () => Flash(Palette.TextLight, 0.08f);
            knight.Parried += perfect => Flash(Palette.Accent, perfect ? 0.12f : 0.07f);
        }

        void Update()
        {
            float t = Time.time;
            int facing = knight.Facing;
            float speed01 = Mathf.Clamp01(Mathf.Abs(knight.Velocity.x) / knight.runSpeed);

            visualRoot.localScale = SquashScale(facing);

            float lean = 0f;
            if (knight.State == KnightState.Normal && knight.Grounded) lean = -facing * speed01 * 8f;
            if (knight.State == KnightState.Hurt) lean = facing * 14f;
            float deadTilt = knight.State == KnightState.Dead ? Mathf.Min(90f, knight.StateFrame * 3f) * facing : 0f;
            visualRoot.localRotation = Quaternion.Euler(0f, 0f, lean + deadTilt);

            // Idle breathing bob, quicker step bob while running.
            float bob = knight.Grounded
                ? (speed01 > 0.1f ? Mathf.Abs(Mathf.Sin(t * 14f)) * 0.07f : Mathf.Sin(t * Mathf.PI) * 0.025f)
                : 0f;
            body.localPosition = bodyBase + Vector3.up * bob;
            head.localPosition = headBase + Vector3.up * bob * 1.2f;
            cape.localPosition = capeBase + Vector3.up * bob * 0.6f;
            cape.localRotation = Quaternion.Euler(0f, 0f, speed01 * 18f + (knight.Grounded ? 0f : -knight.Velocity.y * 0.8f));

            swordPivot.localRotation = Quaternion.Euler(0f, 0f, SwordAngle());

            bool guarding = knight.State == KnightState.Parry && knight.IsParrying;
            parryGlint.enabled = guarding;
            if (guarding) parryGlint.color = Palette.WithAlpha(Palette.Accent, knight.ParryIsPerfect ? 1f : 0.55f);

            // Blink while invulnerable after a hit.
            bool blink = knight.Invulnerable && knight.State != KnightState.Dead && knight.State != KnightState.Parry
                         && (Mathf.FloorToInt(t * 15f) % 2 == 0);
            ApplyColors(blink ? 0.35f : 1f);
        }

        float SwordAngle()
        {
            switch (knight.State)
            {
                case KnightState.Attack:
                {
                    var a = knight.CurrentAttack;
                    int f = knight.StateFrame;
                    if (f < a.startup) return Mathf.Lerp(restAngle, windupAngle, Ease.OutCubic((float)f / a.startup));
                    if (f < a.startup + a.active) return Mathf.Lerp(windupAngle, swingEndAngle, Ease.OutCubic((float)(f - a.startup + 1) / a.active));
                    return Mathf.Lerp(swingEndAngle, restAngle, Ease.OutCubic((float)(f - a.startup - a.active) / Mathf.Max(1, a.recovery)));
                }
                case KnightState.Parry:
                    return knight.IsParrying ? guardAngle : Mathf.Lerp(guardAngle, restAngle, (knight.StateFrame - knight.parryWindow) / (float)knight.whiffRecovery);
                case KnightState.Hurt:
                    return restAngle - 30f;
                default:
                    return restAngle;
            }
        }
    }
}
