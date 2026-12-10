using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ParryKnight
{
    public class HudView : MonoBehaviour
    {
        public GameLoop loop;
        public PlayerKnight knight;
        public WardenBoss boss;

        public Image[] hearts;
        public Image bossHpFill;
        public Image bossHpTrail;     // lags behind the fill so damage reads as a chunk
        public Image postureFill;
        public TextMeshProUGUI timer;
        public TextMeshProUGUI goal;
        public TextMeshProUGUI phaseLabel;

        float hpShown = 1f, trailShown = 1f, postureShown;
        float[] heartScale;

        void Start()
        {
            heartScale = new float[hearts.Length];
            for (int i = 0; i < heartScale.Length; i++) heartScale[i] = 1f;
            knight.Hurt += PopLostHeart;
            knight.Died += PopLostHeart;
            if (phaseLabel != null) phaseLabel.gameObject.SetActive(false);
        }

        void PopLostHeart()
        {
            int lost = knight.Hp; // index of the heart that just emptied
            if (lost >= 0 && lost < heartScale.Length) heartScale[lost] = 1.6f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // Bars animate, never snap: the fill eases quickly, the trail follows slowly.
            hpShown = Mathf.Lerp(hpShown, boss.Hp01, 1f - Mathf.Exp(-dt * 14f));
            trailShown = trailShown > hpShown ? Mathf.MoveTowards(trailShown, hpShown, dt * 0.35f) : hpShown;
            bossHpFill.fillAmount = hpShown;
            if (bossHpTrail != null) bossHpTrail.fillAmount = trailShown;

            postureShown = Mathf.Lerp(postureShown, boss.Posture01, 1f - Mathf.Exp(-dt * 12f));
            postureFill.fillAmount = postureShown;
            bool broken = boss.State == WardenState.Broken;
            postureFill.color = broken
                ? Color.Lerp(Palette.Accent, Palette.TextLight, Mathf.PingPong(Time.unscaledTime * 4f, 1f))
                : Palette.Accent;

            for (int i = 0; i < hearts.Length; i++)
            {
                bool full = i < knight.Hp;
                hearts[i].color = full ? Palette.KnightPrimary : Palette.WithAlpha(Palette.Shadow, 0.9f);
                heartScale[i] = Mathf.MoveTowards(heartScale[i], 1f, dt * 4f);
                hearts[i].rectTransform.localScale = Vector3.one * heartScale[i];
            }

            int secs = Mathf.FloorToInt(loop.RunSeconds);
            timer.text = $"{secs / 60}:{secs % 60:00}";

            if (phaseLabel != null && boss.PhaseTwo && !phaseLabel.gameObject.activeSelf && loop.State == RunState.Running)
                phaseLabel.gameObject.SetActive(true);
        }
    }
}
