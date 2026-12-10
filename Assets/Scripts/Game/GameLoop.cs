using System;
using System.Collections;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ParryKnight
{
    // Ready = title screen, Running = playing, Won/Lost = end screen. Paused is the shell's addition.
    public enum RunState { Ready, Running, Paused, Won, Lost }

    // The single owner of run state. Screens, feel, audio and stats subscribe to StateChanged
    // instead of reaching into gameplay code.
    [AutoStaticsCleanup]
    public partial class GameLoop : MonoBehaviour
    {
        public RunState State { get; private set; } = RunState.Ready;
        public event Action<RunState> StateChanged;

        [Tooltip("Seconds of slow motion after the final blow.")]
        public float finishSlowMo = 1.1f;

        public float RunSeconds { get; private set; }
        public int Parries { get; set; }
        public int PerfectParries { get; set; }
        public int HitsTaken { get; set; }
        public int Attempt => attempt;
        public float EndedAtUnscaled { get; private set; }

        // Statics survive a scene reload, so they hold only "what to do after the reload" and are
        // consumed in Start. Run state itself lives on this instance and dies with the scene.
        static bool autoStartAfterReload;
        static int attempt;

        public static event Action<string> ReloadRequested; // the shell plays the fade, then reloads

        void Awake()
        {
            Time.timeScale = 1f;
        }

        void Start()
        {
            if (autoStartAfterReload)
            {
                autoStartAfterReload = false;
                StartRun();
            }
        }

        void Update()
        {
            if (State == RunState.Running) RunSeconds += Time.deltaTime;
        }

        public void StartRun()
        {
            if (State != RunState.Ready) return;
            attempt++;
            Set(RunState.Running);
        }

        public void Win()
        {
            if (State != RunState.Running) return;
            Set(RunState.Won);
            StartCoroutine(SlowMo());
        }

        public void Lose()
        {
            if (State != RunState.Running) return;
            Set(RunState.Lost);
            StartCoroutine(SlowMo());
        }

        public void Pause()
        {
            if (State != RunState.Running) return;
            Time.timeScale = 0f;
            Set(RunState.Paused);
        }

        public void Resume()
        {
            if (State != RunState.Paused) return;
            Time.timeScale = 1f;
            Set(RunState.Running);
        }

        public void TogglePause()
        {
            if (State == RunState.Running) Pause();
            else if (State == RunState.Paused) Resume();
        }

        public void Restart() => Reload(true);
        public void BackToTitle() => Reload(false);

        void Reload(bool autoStart)
        {
            autoStartAfterReload = autoStart;
            Time.timeScale = 1f;
            if (ReloadRequested != null) ReloadRequested.Invoke(SceneManager.GetActiveScene().name);
            else SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        IEnumerator SlowMo()
        {
            EndedAtUnscaled = Time.unscaledTime;
            Time.timeScale = 0.3f;
            yield return new WaitForSecondsRealtime(finishSlowMo);
            if (State == RunState.Won || State == RunState.Lost) Time.timeScale = 1f;
        }

        void Set(RunState s)
        {
            State = s;
            StateChanged?.Invoke(s);
        }
    }
}
