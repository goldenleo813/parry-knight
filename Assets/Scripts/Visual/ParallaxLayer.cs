using UnityEngine;

namespace ParryKnight
{
    // Moves a background layer by a fraction of the camera's movement (1 = glued to the camera).
    [DefaultExecutionOrder(1000)]
    public class ParallaxLayer : MonoBehaviour
    {
        [Range(0f, 1f)] public float factor = 0.5f;
        public Transform cameraTransform;

        Vector3 start;

        void Awake() => start = transform.position;

        void LateUpdate()
        {
            if (cameraTransform == null) return;
            var c = cameraTransform.position;
            transform.position = new Vector3(start.x + c.x * factor, start.y + c.y * factor, start.z);
        }
    }
}
