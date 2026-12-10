using Unity.Cinemachine;
using UnityEngine;

namespace ParryKnight
{
    // Title screen: the camera follows a slow drifting focus (a parallax pan over the rampart).
    // In the fight: it frames the knight and the Warden together through a target group.
    public class CameraRig : MonoBehaviour
    {
        public GameLoop loop;
        public CinemachineCamera cinemachineCamera;
        public Transform titleFocus;
        public Transform fightGroup;
        public float titlePanSpeed = 0.5f;
        public float titlePanRange = 4f;

        void Start()
        {
            loop.StateChanged += OnState;
            OnState(loop.State);
        }

        void OnState(RunState s)
        {
            cinemachineCamera.Target.TrackingTarget = s == RunState.Ready ? titleFocus : fightGroup;
        }

        void Update()
        {
            if (loop.State != RunState.Ready || titleFocus == null) return;
            // Ping-pong pan at ~0.5 units/s on unscaled time.
            float x = Mathf.PingPong(Time.unscaledTime * titlePanSpeed, titlePanRange * 2f) - titlePanRange;
            titleFocus.position = new Vector3(x, titleFocus.position.y, 0f);
        }
    }
}
