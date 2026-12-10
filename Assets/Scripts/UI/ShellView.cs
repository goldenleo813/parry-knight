using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ParryKnight
{
    // Title, pause and end screens. Every screen change crosses a 0.3 s fade, and every choice is a
    // button a pointer can press (keys only duplicate them).
    public class ShellView : MonoBehaviour
    {
        public GameLoop loop;
        public AudioDirector audioDirector;

        [Header("Screens")]
        public CanvasGroup hud;
        public CanvasGroup title;
        public CanvasGroup pause;
        public CanvasGroup end;
        public Image fade;

        [Header("Title")]
        public TextMeshProUGUI titlePrompt;
        public Button startButton;

        [Header("Pause")]
        public Button pauseButton;
        public Button resumeButton;
        public Button pauseRestartButton;
        public Button pauseTitleButton;
        public Slider musicSlider;
        public Slider sfxSlider;

        [Header("End")]
        public TextMeshProUGUI endBanner;
        public TextMeshProUGUI endStats;
        public Button endRestartButton;
        public Button endTitleButton;

        public float fadeSeconds = 0.3f;

        bool reloading;

        void Awake()
        {
            startButton.onClick.AddListener(() => { audioDirector.Click(); loop.StartRun(); });
            pauseButton.onClick.AddListener(() => { audioDirector.Click(); loop.Pause(); });
            resumeButton.onClick.AddListener(() => { audioDirector.Click(); loop.Resume(); });
            pauseRestartButton.onClick.AddListener(() => { audioDirector.Click(); loop.Restart(); });
            pauseTitleButton.onClick.AddListener(() => { audioDirector.Click(); loop.BackToTitle(); });
            endRestartButton.onClick.AddListener(() => { audioDirector.Click(); loop.Restart(); });
            endTitleButton.onClick.AddListener(() => { audioDirector.Click(); loop.BackToTitle(); });

            musicSlider.SetValueWithoutNotify(AudioGain.Music);
            sfxSlider.SetValueWithoutNotify(AudioGain.Sfx);
            musicSlider.onValueChanged.AddListener(v => AudioGain.Music = v);
            sfxSlider.onValueChanged.AddListener(v => { AudioGain.Sfx = v; audioDirector.Click(); });

            GameLoop.ReloadRequested += OnReloadRequested;
        }

        void OnDestroy() => GameLoop.ReloadRequested -= OnReloadRequested;

        void Start()
        {
            loop.StateChanged += OnState;
            Show(title, loop.State == RunState.Ready);
            Show(hud, loop.State != RunState.Ready);
            Show(pause, false);
            Show(end, false);
            // Fade in from black on every scene load.
            fade.color = Palette.Shadow;
            StartCoroutine(Ease.Tween(fadeSeconds * 1.5f, t => fade.color = Palette.WithAlpha(Palette.Shadow, 1f - t), Ease.OutCubic));
        }

        void Update()
        {
            if (title.alpha > 0f && titlePrompt != null)
                titlePrompt.alpha = Mathf.Lerp(0.5f, 1f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.6f));
        }

        void OnState(RunState s)
        {
            switch (s)
            {
                case RunState.Running:
                    if (title.gameObject.activeSelf) StartCoroutine(Swap(title, hud));
                    else if (pause.gameObject.activeSelf) StartCoroutine(Swap(pause, null));
                    break;
                case RunState.Paused:
                    StartCoroutine(Swap(null, pause));
                    break;
                case RunState.Won:
                case RunState.Lost:
                    StartCoroutine(ShowEnd(s == RunState.Won));
                    break;
            }
        }

        IEnumerator Swap(CanvasGroup from, CanvasGroup to)
        {
            if (from != null)
                yield return Ease.Tween(fadeSeconds * 0.5f, t => from.alpha = 1f - t, Ease.OutCubic);
            if (from != null) Show(from, false);
            if (to == null) yield break;
            to.gameObject.SetActive(true);
            to.interactable = to.blocksRaycasts = true;
            yield return Ease.Tween(fadeSeconds * 0.5f, t => to.alpha = t, Ease.OutCubic);
        }

        IEnumerator ShowEnd(bool won)
        {
            endBanner.text = won ? "VICTORY" : "FALLEN";
            endBanner.color = won ? Palette.Accent : Palette.Danger;
            int secs = Mathf.FloorToInt(loop.RunSeconds);
            endStats.text = $"TIME  {secs / 60}:{secs % 60:00}     PARRIES  {loop.Parries}     PERFECT  {loop.PerfectParries}     HITS TAKEN  {loop.HitsTaken}";

            yield return new WaitForSecondsRealtime(0.9f); // let the slow-motion finish land first
            Show(hud, false);
            end.gameObject.SetActive(true);
            end.interactable = end.blocksRaycasts = true;
            StartCoroutine(Ease.Tween(fadeSeconds, t => end.alpha = t, Ease.OutCubic));
            var rt = endBanner.rectTransform;
            yield return Ease.Tween(0.35f, t => rt.localScale = Vector3.one * Mathf.LerpUnclamped(0f, 1f, t), Ease.OutBack);
        }

        void OnReloadRequested(string sceneName)
        {
            if (reloading) return;
            reloading = true;
            StartCoroutine(FadeAndReload(sceneName));
        }

        IEnumerator FadeAndReload(string sceneName)
        {
            yield return Ease.Tween(fadeSeconds, t => fade.color = Palette.WithAlpha(Palette.Shadow, t), Ease.OutCubic);
            SceneManager.LoadScene(sceneName);
        }

        static void Show(CanvasGroup g, bool on)
        {
            g.alpha = on ? 1f : 0f;
            g.interactable = g.blocksRaycasts = on;
            g.gameObject.SetActive(on);
        }
    }
}
