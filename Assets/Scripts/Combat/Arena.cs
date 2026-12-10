using UnityEngine;

namespace ParryKnight
{
    public static class Arena
    {
        public const float FloorY = 0f;
        public const float MinX = -11f;
        public const float MaxX = 11f;

        public const int TickRate = 60;
        public const float Dt = 1f / TickRate;

        // Box in facing space -> world rect.
        public static Rect WorldBox(Vector2 position, int facing, Vector2 offset, Vector2 size)
        {
            var center = new Vector2(position.x + offset.x * facing, position.y + offset.y);
            return new Rect(center - size * 0.5f, size);
        }
    }
}
