using UnityEngine;

namespace ParryKnight
{
    // Frame data for one attack. All timings are in simulation frames (60 per second), never seconds,
    // so the windows stay identical whatever the display's frame rate is.
    [CreateAssetMenu(menuName = "Parry Knight/Attack Data", fileName = "Attack")]
    public class AttackData : ScriptableObject
    {
        [Header("Timing (frames @60Hz)")]
        [Min(1)] public int startup = 6;    // for the boss this is the telegraph
        [Min(1)] public int active = 4;
        [Min(0)] public int recovery = 12;
        [Tooltip("Frame (from the start of the attack) after which the next combo input may cancel. -1 = no cancel.")]
        public int cancelFrom = -1;

        [Header("Hitbox (local, facing right)")]
        public Vector2 hitboxOffset = new Vector2(1f, 1f);
        public Vector2 hitboxSize = new Vector2(1.5f, 1f);

        [Header("Effect")]
        public int damage = 1;
        [Tooltip("Posture added to the target on hit.")]
        public float postureDamage = 0f;
        [Tooltip("Can the defender parry this attack? Unparryable attacks telegraph in red.")]
        public bool parryable = true;
        [Tooltip("Posture the ATTACKER takes when this attack is parried.")]
        public float postureOnParry = 25f;
        [Tooltip("Forward speed (units/s) during the active frames.")]
        public float lungeSpeed = 0f;
        public float knockback = 6f;
        [Tooltip("Hit-stop frames when this attack connects.")]
        public int hitstop = 4;

        public int Total => startup + active + recovery;
        public bool IsActive(int frame) => frame >= startup && frame < startup + active;
        public bool InStartup(int frame) => frame < startup;
    }
}
