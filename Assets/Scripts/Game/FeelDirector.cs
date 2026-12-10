using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

namespace ParryKnight
{
    // Every player-visible event gets a visible + audible answer here, through one place, so
    // shake, hit-stop, sparks and sounds never fight each other.
    public class FeelDirector : MonoBehaviour
    {
        [Header("References")]
        public GameLoop loop;
        public CombatDirector combat;
        public PlayerKnight knight;
        public WardenBoss boss;
        public AudioDirector audioDirector;
        public CinemachineImpulseSource impulse;
        public ParticleSystem sparks;
        public ParticleSystem dust;
        public Image flashOverlay;
        public TextMeshProUGUI callout;

        [Header("Tunables")]
        public float parryShake = 0.35f;
        public float perfectParryShake = 0.6f;
        public float hitShake = 0.18f;
        public float hurtShake = 0.5f;
        public float slamShake = 0.7f;
        public int parrySparkCount = 18;
        public int perfectSparkCount = 34;

        Coroutine flashRoutine, calloutRoutine;

        void Start()
        {
            knight.Jumped += () => { audioDirector.Play(audioDirector.jump, 0.6f); Dust(knight.Position, 6); };
            knight.Landed += () => { audioDirector.Play(audioDirector.land, 0.7f); Dust(knight.Position, 8); };
            knight.AttackStarted += _ => audioDirector.Play(audioDirector.swing, 0.8f, 0.1f);
            knight.ParryWhiffed += () => audioDirector.Play(audioDirector.swing, 0.35f, 0.02f);

            boss.TelegraphStarted += a =>
            {
                if (loop.State != RunState.Running) return;
                if (a.parryable) audioDirector.Play(audioDirector.glint, 0.8f, 0.03f);
                else audioDirector.Play(audioDirector.growl, 0.9f, 0.02f);
            };
            boss.AttackActive += a => { if (a.parryable) audioDirector.Play(audioDirector.swing, 1f, 0.05f); };
            boss.SlamLanded += () =>
            {
                audioDirector.Play(audioDirector.boom, 1f, 0.03f);
                Shake(slamShake);
                Dust(boss.Position + Vector2.right * 1.2f, 14);
                Dust(boss.Position + Vector2.left * 1.2f, 14);
            };
            boss.GuardBroken += () =>
            {
                audioDirector.Play(audioDirector.guardBreak, 1f, 0f);
                Flash(Palette.Accent, 0.45f, 0.18f);
                Callout("GUARD BROKEN", Palette.Accent);
                Sparks(boss.Position + Vector2.up * 2f, 40, Palette.Accent);
            };

            loop.StateChanged += OnState;
        }

        void OnState(RunState s)
        {
            if (s == RunState.Won)
            {
                audioDirector.Play(audioDirector.win, 1f, 0f);
                Flash(Palette.Accent, 0.6f, 0.1f);
                Shake(0.9f);
                Sparks(boss.Position + Vector2.up * 1.6f, 60, Palette.Accent);
            }
            else if (s == RunState.Lost)
            {
                audioDirector.Play(audioDirector.lose, 1f, 0f);
                Flash(Palette.Danger, 0.45f, 0.12f);
            }
        }

        public void Parry(Vector2 point, bool perfect)
        {
            audioDirector.Play(perfect ? audioDirector.clangPerfect : audioDirector.clang, 1f, 0.04f);
            Shake(perfect ? perfectParryShake : parryShake);
            Sparks(point, perfect ? perfectSparkCount : parrySparkCount, Palette.Accent);
            Flash(Palette.Accent, perfect ? 0.35f : 0.18f, 0.1f);
            if (perfect) Callout("PERFECT", Palette.Accent);
        }

        public void KnightHitBoss(Vector2 point, bool broken)
        {
            audioDirector.Play(audioDirector.hit, broken ? 1f : 0.8f, 0.08f);
            Shake(broken ? hitShake * 2f : hitShake);
            Sparks(point, broken ? 16 : 8, broken ? Palette.Accent : Palette.KnightPrimary);
        }

        public void KnightHurt(Vector2 point)
        {
            audioDirector.Play(audioDirector.hurt, 1f, 0.05f);
            Shake(hurtShake);
            Sparks(point, 12, Palette.Danger);
            Flash(Palette.Danger, 0.25f, 0.12f);
        }

        public void Timing(bool early)
        {
            audioDirector.Play(audioDirector.click, 0.9f, 0f);
            Callout(early ? "EARLY" : "LATE", early ? Palette.KnightCape : Palette.Danger);
        }

        void Shake(float force)
        {
            if (impulse != null) impulse.GenerateImpulseWithForce(force);
        }

        void Sparks(Vector2 point, int count, Color color)
        {
            if (sparks == null) return;
            var p = new ParticleSystem.EmitParams
            {
                position = new Vector3(point.x, point.y, 0f),
                startColor = color,
                applyShapeToPosition = true
            };
            sparks.Emit(p, count);
        }

        void Dust(Vector2 point, int count)
        {
            if (dust == null) return;
            var p = new ParticleSystem.EmitParams
            {
                position = new Vector3(point.x, point.y + 0.05f, 0f),
                startColor = Palette.WithAlpha(Palette.FloorEdge, 0.8f),
                applyShapeToPosition = true
            };
            dust.Emit(p, count);
        }

        void Flash(Color c, float alpha, float seconds)
        {
            if (flashOverlay == null) return;
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(Ease.Tween(seconds, t => flashOverlay.color = Palette.WithAlpha(c, alpha * (1f - t)), Ease.OutCubic));
        }

        void Callout(string text, Color color)
        {
            if (callout == null) return;
            if (calloutRoutine != null) StopCoroutine(calloutRoutine);
            calloutRoutine = StartCoroutine(CalloutRoutine(text, color));
        }

        IEnumerator CalloutRoutine(string text, Color color)
        {
            callout.text = text;
            callout.color = color;
            callout.gameObject.SetActive(true);
            var rt = callout.rectTransform;
            yield return Ease.Tween(0.3f, t => rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.4f, 1f, t), Ease.OutBack);
            yield return new WaitForSecondsRealtime(0.55f);
            yield return Ease.Tween(0.2f, t => callout.alpha = 1f - t, Ease.OutCubic);
            callout.gameObject.SetActive(false);
            callout.alpha = 1f;
        }
    }
}
