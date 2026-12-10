using UnityEngine;

namespace ParryKnight
{
    // On-screen stick and buttons. They feed a virtual gamepad, so they arrive through the same
    // input actions as everything else. Shown only on touch devices unless switched on.
    public class TouchControls : MonoBehaviour
    {
        public GameObject root;
        public GameLoop loop;

        bool? forced;

        // The one switch: defaults to Application.isMobilePlatform (false in the Editor).
        public bool ShowTouchControls
        {
            get => forced ?? Application.isMobilePlatform;
            set { forced = value; Refresh(); }
        }

        void Start()
        {
            if (loop != null) loop.StateChanged += _ => Refresh();
            Refresh();
        }

        void Refresh()
        {
            bool playing = loop == null || loop.State == RunState.Running;
            if (root != null) root.SetActive(ShowTouchControls && playing);
        }
    }
}
