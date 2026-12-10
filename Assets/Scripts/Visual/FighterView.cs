using UnityEngine;

namespace ParryKnight
{
    // Shared view helpers: the fighter's sprite parts, their palette colors, hit flashes and blinks.
    // Views only read gameplay state; they never change it.
    public abstract class FighterView : MonoBehaviour
    {
        public Transform visualRoot;
        public SpriteRenderer[] fills;

        Color[] baseColors;
        float flashUntil;
        Color flashColor;
        protected float squashTimer;

        protected virtual void Awake()
        {
            baseColors = new Color[fills.Length];
            for (int i = 0; i < fills.Length; i++) baseColors[i] = fills[i].color;
        }

        protected void Flash(Color c, float seconds)
        {
            flashColor = c;
            flashUntil = Time.time + seconds;
        }

        protected void ApplyColors(float alpha)
        {
            bool flashing = Time.time < flashUntil;
            for (int i = 0; i < fills.Length; i++)
            {
                var c = flashing ? flashColor : baseColors[i];
                c.a = baseColors[i].a * alpha;
                fills[i].color = c;
            }
        }

        protected void Squash(float seconds = 0.1f) => squashTimer = seconds;

        protected Vector3 SquashScale(int facing)
        {
            float y = 1f, x = 1f;
            if (squashTimer > 0f)
            {
                squashTimer -= Time.deltaTime;
                y = 0.85f;
                x = 1.12f;
            }
            return new Vector3(facing * x, y, 1f);
        }
    }
}
