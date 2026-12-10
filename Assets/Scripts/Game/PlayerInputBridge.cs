using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ParryKnight
{
    // Connects the project-wide input actions to the knight and the game loop.
    // Gameplay code never reads a device directly: keyboard, gamepad and the on-screen touch
    // controls (which drive a virtual gamepad) all arrive through these actions.
    public class PlayerInputBridge : MonoBehaviour
    {
        public PlayerKnight knight;
        public GameLoop loop;
        [Tooltip("Seconds after the end screen appears before Attack/Jump can restart (stops accidental mashing).")]
        public float restartGuard = 1.2f;

        InputAction move, jump, attack, parry, pause;

        // Presses from actions that a pointer can fire are recorded in the callback and acted on in
        // Update, where we can check whether that pointer press landed on UI instead of the game.
        bool attackPressed, attackFromPointer, parryPressed, parryFromPointer;

        void OnEnable()
        {
            var actions = InputSystem.actions;
            if (actions == null) { Debug.LogError("No project-wide input actions asset is set."); return; }
            move = actions.FindAction("Player/Move", true);
            jump = actions.FindAction("Player/Jump", true);
            attack = actions.FindAction("Player/Attack", true);
            parry = actions.FindAction("Player/Parry", true);
            pause = actions.FindAction("Player/Pause", true);

            move.performed += OnMove;
            move.canceled += OnMove;
            jump.performed += OnJump;
            jump.canceled += OnJumpReleased;
            attack.performed += OnAttack;
            parry.performed += OnParry;
            pause.performed += OnPause;

            actions.FindActionMap("Player", true).Enable();
        }

        void OnDisable()
        {
            if (move == null) return;
            move.performed -= OnMove;
            move.canceled -= OnMove;
            jump.performed -= OnJump;
            jump.canceled -= OnJumpReleased;
            attack.performed -= OnAttack;
            parry.performed -= OnParry;
            pause.performed -= OnPause;
        }

        void OnMove(InputAction.CallbackContext c) => knight.SetMove(c.ReadValue<Vector2>().x);

        void OnJump(InputAction.CallbackContext c)
        {
            if (RouteToShell()) return;
            knight.PressJump();
        }

        void OnJumpReleased(InputAction.CallbackContext c) => knight.ReleaseJump();

        void OnAttack(InputAction.CallbackContext c)
        {
            attackPressed = true;
            attackFromPointer = c.control.device is Pointer;
        }

        void OnParry(InputAction.CallbackContext c)
        {
            parryPressed = true;
            parryFromPointer = c.control.device is Pointer;
        }

        void OnPause(InputAction.CallbackContext c) => loop.TogglePause();

        void Update()
        {
            bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            if (attackPressed)
            {
                attackPressed = false;
                if (!(attackFromPointer && pointerOverUI) && !RouteToShell()) knight.PressAttack();
            }

            if (parryPressed)
            {
                parryPressed = false;
                if (!(parryFromPointer && pointerOverUI) && loop.State == RunState.Running) knight.PressParry();
            }
        }

        // On the title screen the first Attack/Jump starts the run; on the end screen it restarts.
        bool RouteToShell()
        {
            switch (loop.State)
            {
                case RunState.Ready: loop.StartRun(); return true;
                case RunState.Won:
                case RunState.Lost:
                    if (Time.unscaledTime - loop.EndedAtUnscaled > restartGuard) loop.Restart();
                    return true;
                case RunState.Paused: return true;
                default: return false;
            }
        }
    }
}
