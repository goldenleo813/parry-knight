using UnityEngine;

namespace ParryKnight
{
    public class WardenView : FighterView
    {
        public WardenBoss boss;
        public Transform body;
        public Transform head;
        public Transform swordPivot;
        public SpriteRenderer swordGlint;     // gold: you can parry this
        public SpriteRenderer dangerAura;     // red: you can't
        public Transform[] dizzyStars;
        public SpriteRenderer[] shockwaves;   // pooled views of boss.Shockwaves
        public PlayerKnight knight;
        [Tooltip("Ring that shrinks onto the blade and closes exactly when a gold strike lands.")]
        public SpriteRenderer timingRing;
        public float ringStartScale = 4.5f;
        public float ringEndScale = 0.9f;
        [Tooltip("The ring starts closing this many frames before impact.")]
        public int ringLeadFrames = 30;

        [Header("Sword angles (degrees, facing right)")]
        public float restAngle = -35f;
        public float raiseAngle = 120f;
        public float swingEndAngle = -95f;
        public float lungeAngle = 0f;

        Vector3 bodyBase, headBase;

        protected override void Awake()
        {
            base.Awake();
            bodyBase = body.localPosition;
            headBase = head.localPosition;
        }

        void Start()
        {
            boss.Damaged += _ => Flash(Palette.TextLight, 0.07f);
            boss.GotParried += _ => Flash(Palette.Accent, 0.1f);
            boss.SlamLanded += () => Squash(0.15f);
        }

        void Update()
        {
            float t = Time.time;
            int facing = boss.Facing;
            visualRoot.localScale = SquashScale(facing);

            float lean = 0f, lift = 0f;
            var a = boss.CurrentAttack;
            bool telegraph = boss.State == WardenState.Attack && a != null && boss.StateFrame < boss.TelegraphFrames;
            float tele01 = telegraph ? (float)boss.StateFrame / boss.TelegraphFrames : 0f;

            switch (boss.State)
            {
                case WardenState.Walk: lean = -facing * 5f; break;
                case WardenState.Staggered: lean = facing * Mathf.Lerp(18f, 0f, boss.StateFrame / (float)boss.staggerFrames); break;
                case WardenState.Broken: lean = -facing * 14f; break;
                case WardenState.Dead: lean = -facing * Mathf.Min(85f, boss.StateFrame * 2f); break;
                case WardenState.Attack:
                    if (a == boss.slam && telegraph) lift = Mathf.Sin(tele01 * Mathf.PI * 0.5f) * 1.2f;   // rises, then slams
                    if (a == boss.lunge && telegraph) lean = facing * 10f * tele01;                       // coils back
                    break;
            }
            visualRoot.localRotation = Quaternion.Euler(0f, 0f, lean);
            visualRoot.localPosition = new Vector3(0f, lift, 0f);

            float breathe = boss.State == WardenState.Idle ? Mathf.Sin(t * 2.2f) * 0.04f : 0f;
            float slump = boss.State == WardenState.Broken ? -0.25f : 0f;
            body.localPosition = bodyBase + Vector3.up * (breathe + slump);
            head.localPosition = headBase + Vector3.up * (breathe * 1.3f + slump * 1.4f);

            swordPivot.localRotation = Quaternion.Euler(0f, 0f, SwordAngle(a, telegraph, tele01));

            // Telegraph language: a gold glint on the blade = parry it; a red pulse on the body = jump it.
            bool parryTell = telegraph && a.parryable;
            swordGlint.enabled = parryTell;
            if (parryTell) swordGlint.color = Palette.WithAlpha(Palette.Accent, 0.4f + 0.6f * tele01);
            bool dangerTell = telegraph && !a.parryable;
            dangerAura.enabled = dangerTell;
            if (dangerTell) dangerAura.color = Palette.WithAlpha(Palette.Danger, 0.25f + 0.35f * Mathf.Abs(Mathf.Sin(t * 18f)));

            bool dizzy = boss.State == WardenState.Broken;
            for (int i = 0; i < dizzyStars.Length; i++)
            {
                dizzyStars[i].gameObject.SetActive(dizzy);
                if (!dizzy) continue;
                float ang = t * 4f + i * Mathf.PI * 2f / dizzyStars.Length;
                dizzyStars[i].localPosition = new Vector3(Mathf.Cos(ang) * 0.8f, 3.6f + Mathf.Sin(ang) * 0.2f, 0f);
                dizzyStars[i].localRotation = Quaternion.Euler(0f, 0f, t * 200f);
            }

            UpdateTimingRing();
            UpdateShockwaves();
            ApplyColors(1f);
        }

        float SwordAngle(AttackData a, bool telegraph, float tele01)
        {
            if (boss.State != WardenState.Attack || a == null)
                return boss.State == WardenState.Broken ? swingEndAngle : restAngle;

            int f = boss.StateFrame - boss.TelegraphFrames;
            if (a == boss.lunge)
                return telegraph ? Mathf.Lerp(restAngle, lungeAngle + 20f, tele01) : lungeAngle;
            if (telegraph) return Mathf.Lerp(restAngle, raiseAngle, Ease.OutCubic(tele01));
            if (f < a.active) return Mathf.Lerp(raiseAngle, swingEndAngle, Ease.OutCubic((f + 1f) / a.active));
            return Mathf.Lerp(swingEndAngle, restAngle, (float)(f - a.active) / Mathf.Max(1, a.recovery));
        }

        void UpdateTimingRing()
        {
            if (timingRing == null || knight == null) return;
            int frames = boss.FramesUntilImpact(knight);
            bool show = frames >= 0 && frames <= ringLeadFrames && knight.State != KnightState.Dead;
            timingRing.enabled = show;
            if (!show) return;

            float t = frames / (float)ringLeadFrames;             // 1 -> 0 as the strike arrives
            float s = Mathf.Lerp(ringEndScale, ringStartScale, t);
            timingRing.transform.localScale = new Vector3(s, s, 1f);
            // It sits where the blow will land: between the Warden and the knight, at chest height.
            float x = Mathf.Lerp(boss.Position.x, knight.Position.x, 0.6f);
            timingRing.transform.position = new Vector3(x, 1.3f, 0f);
            // Brightens once a press now would be caught by the parry window.
            bool inWindow = frames < knight.parryWindow;
            timingRing.color = inWindow ? Palette.TextLight : Palette.WithAlpha(Palette.Accent, 0.55f + 0.45f * (1f - t));
        }

        void UpdateShockwaves()
        {
            var waves = boss.Shockwaves;
            for (int i = 0; i < shockwaves.Length; i++)
            {
                bool on = i < waves.Count;
                shockwaves[i].gameObject.SetActive(on);
                if (!on) continue;
                var w = waves[i];
                float h = boss.shockwaveSize.y; // the view matches the hitbox exactly: what you see is what hits
                var tr = shockwaves[i].transform;
                tr.position = new Vector3(w.x, Arena.FloorY + h * 0.5f, 0f);
                tr.localScale = new Vector3(boss.shockwaveSize.x * (0.9f + 0.1f * Mathf.Sin(Time.time * 30f)), h, 1f);
            }
        }
    }
}
