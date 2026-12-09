using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using UnityEngine.InputSystem;
using TMPro;
using UnityEngine.Video;

public class StoryboardCinematic : MonoBehaviour
{
    [Header("Contenedores Principales")]
    public GameObject cinematicCanvas;
    public GameObject mainMenuContainer;

    [Header("Elementos de la Cinemática")]
    public GameObject blackBackground;
    public Image storyboardDisplay;
    public Image fadeCurtain;
    public TextMeshProUGUI subtitleText;

    [Header("Secuencia (Imágenes, Audios y Textos)")]
    public Sprite[] storyboardPanels;
    public AudioClip[] narratorClips;

    [TextArea(2, 5)]
    public string[] subtitles;

    [Header("Audio Source (Narrador)")]
    public AudioSource narratorSource;

    [Header("Música (Transición Suave al Menú)")]
    [Tooltip("AudioSource con la música melancólica (afuera de cinematicCanvas).")]
    public AudioSource cinematicMusicSource;
    [Tooltip("AudioSource con la música épica del menú (Loop activado, Play On Awake desactivado).")]
    public AudioSource menuMusicSource;
    [Tooltip("Espera opcional antes de empezar a apagar la música de la cinemática (0 = arranca al instante con la transición).")]
    public float delayInMenuBeforeFade = 0f;
    [Tooltip("Segundos que tarda en apagarse lentamente la música de la cinemática.")]
    public float cinematicFadeOutDuration = 3.5f;
    [Tooltip("Espera opcional antes de que empiece a subir la música nueva (0 = se cruzan desde el principio).")]
    public float menuFadeInDelay = 0f;
    [Tooltip("Segundos que tarda en subir lentamente la música nueva.")]
    public float menuFadeInDuration = 3.5f;

    [Header("Efecto Papiro Quemado")]
    public Material burnMaterial;
    public float burnDuration = 2.5f;

    [Header("Tiempos y Zoom")]
    public float fadeDuration = 2.0f;
    public float minDisplayDuration = 3.5f;
    public float zoomAmount = 1.08f;

    [Header("Efecto del Humo (Video Separado)")]
    [Tooltip("El VideoPlayer que tiene SOLAMENTE el humo.")]
    public VideoPlayer smokeVideoPlayer;
    [Tooltip("Segundo exacto donde hace el 'soplo' épico (Ej: 4.5)")]
    public double smokeStartTime = 0f;
    [Tooltip("Cuántos segundos ANTES de terminar el fuego arranca el humo")]
    public float smokeEarlyStart = 0.5f;

    [Header("Efecto 'Soplo' de Botones")]
    public CanvasGroup menuButtonsGroup;
    public float buttonFadeDelay = 0.5f;
    public float buttonFadeDuration = 1.0f;

    private Coroutine cinematicCoroutine;
    private bool buttonsDone = false;
    private bool isSkipping = false;
    private bool musicTransitionStarted = false;
    private float targetMenuMusicVolume = 1f;

    private void Start()
    {
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;

        if (menuMusicSource != null)
        {
            targetMenuMusicVolume = menuMusicSource.volume;
            menuMusicSource.volume = 0f;
            menuMusicSource.Stop();
        }

        if (storyboardDisplay != null) storyboardDisplay.gameObject.SetActive(true);
        if (fadeCurtain != null) fadeCurtain.gameObject.SetActive(true);

        if (mainMenuContainer != null) mainMenuContainer.SetActive(false);
        if (blackBackground != null) blackBackground.SetActive(true);

        if (menuButtonsGroup != null)
        {
            menuButtonsGroup.alpha = 0f;
            menuButtonsGroup.interactable = false;
            menuButtonsGroup.blocksRaycasts = false;
        }

        SetCurtainAlpha(1f);
        if (subtitleText != null) subtitleText.text = "";

        storyboardDisplay.material = null;
        if (burnMaterial != null) burnMaterial.SetFloat("_BurnAmount", 0f);

        cinematicCoroutine = StartCoroutine(PlaySequence());
    }

    private void Update()
    {
        if (Keyboard.current != null)
        {
            if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
            {
                SkipCinematic();
            }
        }
    }

    private IEnumerator PlaySequence()
    {
        Color displayColor = storyboardDisplay.color;
        displayColor.a = 1f;
        storyboardDisplay.color = displayColor;

        for (int i = 0; i < storyboardPanels.Length; i++)
        {
            SetCurtainAlpha(1f);
            storyboardDisplay.sprite = storyboardPanels[i];
            storyboardDisplay.transform.localScale = Vector3.one;

            float waitTime = minDisplayDuration;
            if (narratorClips.Length > i && narratorClips[i] != null && narratorSource != null)
            {
                waitTime = Mathf.Max(minDisplayDuration, narratorClips[i].length + 0.5f);
            }

            bool isLastPanel = (i == storyboardPanels.Length - 1);
            float currentOutDuration = (isLastPanel && burnMaterial != null) ? burnDuration : fadeDuration;

            float totalSlideDuration = fadeDuration + waitTime + currentOutDuration;
            StartCoroutine(ZoomImage(totalSlideDuration));

            yield return FadeCurtainAlpha(1f, 0f, fadeDuration);

            if (subtitles.Length > i && subtitleText != null) subtitleText.text = subtitles[i];

            if (narratorClips.Length > i && narratorClips[i] != null && narratorSource != null)
            {
                narratorSource.clip = narratorClips[i];
                narratorSource.Play();
            }

            yield return new WaitForSeconds(waitTime);

            if (subtitleText != null) subtitleText.text = "";

            if (isLastPanel && burnMaterial != null)
            {
                if (mainMenuContainer != null) mainMenuContainer.SetActive(true);
                if (blackBackground != null) blackBackground.SetActive(false);

                // Arrancamos el crossfade musical en el instante exacto en que se empieza a revelar el menú
                StartSmoothMusicTransition();

                if (smokeVideoPlayer != null) smokeVideoPlayer.Prepare();

                yield return BurnImage(burnDuration);

                if (storyboardDisplay != null) storyboardDisplay.gameObject.SetActive(false);
                yield return new WaitUntil(() => buttonsDone);
            }
            else
            {
                yield return FadeCurtainAlpha(0f, 1f, fadeDuration);
            }
        }

        EndCinematic();
    }

    private IEnumerator FadeInButtonsRoutine()
    {
        buttonsDone = false;
        if (menuButtonsGroup != null)
        {
            menuButtonsGroup.alpha = 0f;
            menuButtonsGroup.interactable = false;
            menuButtonsGroup.blocksRaycasts = false;

            yield return new WaitForSeconds(buttonFadeDelay);

            float t = 0f;
            while (t < buttonFadeDuration)
            {
                t += Time.deltaTime;
                menuButtonsGroup.alpha = Mathf.Lerp(0f, 1f, t / buttonFadeDuration);
                yield return null;
            }

            menuButtonsGroup.alpha = 1f;
            menuButtonsGroup.interactable = true;
            menuButtonsGroup.blocksRaycasts = true;
        }
        buttonsDone = true;
    }

    private IEnumerator ZoomImage(float duration)
    {
        float t = 0f;
        Vector3 startScale = Vector3.one;
        Vector3 endScale = new Vector3(zoomAmount, zoomAmount, 1f);

        while (t < duration)
        {
            t += Time.deltaTime;
            storyboardDisplay.transform.localScale = Vector3.Lerp(startScale, endScale, t / duration);
            yield return null;
        }
    }

    private IEnumerator BurnImage(float duration)
    {
        storyboardDisplay.material = burnMaterial;
        float t = 0f;
        bool elementsPreloaded = false;

        float timeToStartElements = Mathf.Max(0f, duration - smokeEarlyStart);

        while (t < duration)
        {
            t += Time.deltaTime;

            if (!elementsPreloaded && t >= timeToStartElements)
            {
                if (smokeVideoPlayer != null && !isSkipping)
                {
                    smokeVideoPlayer.time = smokeStartTime;
                    smokeVideoPlayer.Play();
                }
                StartCoroutine(FadeInButtonsRoutine());
                elementsPreloaded = true;
            }

            float burnValue = Mathf.Lerp(0f, 1f, t / duration);
            burnMaterial.SetFloat("_BurnAmount", burnValue);
            yield return null;
        }

        burnMaterial.SetFloat("_BurnAmount", 1f);

        if (!elementsPreloaded)
        {
            if (smokeVideoPlayer != null && !isSkipping)
            {
                smokeVideoPlayer.time = smokeStartTime;
                smokeVideoPlayer.Play();
            }
            StartCoroutine(FadeInButtonsRoutine());
        }
    }

    private IEnumerator FadeCurtainAlpha(float startAlpha, float endAlpha, float duration)
    {
        if (fadeCurtain == null) yield break;

        float t = 0f;
        Color color = fadeCurtain.color;

        while (t < duration)
        {
            t += Time.deltaTime;
            color.a = Mathf.Lerp(startAlpha, endAlpha, t / duration);
            fadeCurtain.color = color;
            yield return null;
        }

        color.a = endAlpha;
        fadeCurtain.color = color;
    }

    private void SetCurtainAlpha(float alpha)
    {
        if (fadeCurtain != null)
        {
            Color c = fadeCurtain.color;
            c.a = alpha;
            fadeCurtain.color = c;
        }
    }

    private void SkipCinematic()
    {
        if (isSkipping) return;
        isSkipping = true;

        StopAllCoroutines();
        if (narratorSource != null) narratorSource.Stop();
        if (subtitleText != null) subtitleText.text = "";

        EndCinematic();
    }

    private void EndCinematic()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        if (cinematicMusicSource != null && cinematicCanvas != null)
        {
            if (cinematicMusicSource.transform.IsChildOf(cinematicCanvas.transform))
            {
                cinematicMusicSource.transform.SetParent(null);
            }
        }

        storyboardDisplay.material = null;
        if (burnMaterial != null) burnMaterial.SetFloat("_BurnAmount", 0f);

        if (storyboardDisplay != null) storyboardDisplay.gameObject.SetActive(false);
        if (fadeCurtain != null) fadeCurtain.gameObject.SetActive(false);
        if (blackBackground != null) blackBackground.SetActive(false);
        if (cinematicCanvas != null) cinematicCanvas.SetActive(false);

        if (mainMenuContainer != null) mainMenuContainer.SetActive(true);

        if (smokeVideoPlayer != null)
        {
            if (isSkipping)
            {
                smokeVideoPlayer.time = 0f;
            }
            smokeVideoPlayer.Play();
        }

        if (menuButtonsGroup != null)
        {
            menuButtonsGroup.alpha = 1f;
            menuButtonsGroup.interactable = true;
            menuButtonsGroup.blocksRaycasts = true;
        }

        // Si se skipeó (o no había burnMaterial), dispara el crossfade ahora
        StartSmoothMusicTransition();
    }

    private void StartSmoothMusicTransition()
    {
        if (musicTransitionStarted) return;
        musicTransitionStarted = true;

        GameObject runnerObj = new GameObject("MusicTransitionRunner");
        MusicFadeRunner runner = runnerObj.AddComponent<MusicFadeRunner>();

        float initialDelay = isSkipping ? 0f : delayInMenuBeforeFade;
        float fadeOut = isSkipping ? Mathf.Min(cinematicFadeOutDuration, 2.0f) : cinematicFadeOutDuration;
        float fadeInDelay = isSkipping ? 0f : menuFadeInDelay;
        float fadeIn = isSkipping ? Mathf.Min(menuFadeInDuration, 2.0f) : menuFadeInDuration;

        runner.Begin(
            cinematicMusicSource,
            menuMusicSource,
            targetMenuMusicVolume,
            initialDelay,
            fadeOut,
            fadeInDelay,
            fadeIn
        );
    }
}

public class MusicFadeRunner : MonoBehaviour
{
    public void Begin(
        AudioSource fadeOutSource,
        AudioSource fadeInSource,
        float targetInVolume,
        float initialDelay,
        float fadeOutDuration,
        float fadeInDelay,
        float fadeInDuration)
    {
        StartCoroutine(TransitionRoutine(
            fadeOutSource,
            fadeInSource,
            targetInVolume,
            initialDelay,
            fadeOutDuration,
            fadeInDelay,
            fadeInDuration
        ));
    }

    private IEnumerator TransitionRoutine(
        AudioSource fadeOutSource,
        AudioSource fadeInSource,
        float targetInVolume,
        float initialDelay,
        float fadeOutDuration,
        float fadeInDelay,
        float fadeInDuration)
    {
        if (initialDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(initialDelay);
        }

        Coroutine outCo = null;
        if (fadeOutSource != null && fadeOutSource.isPlaying)
        {
            outCo = StartCoroutine(FadeOutRoutine(fadeOutSource, fadeOutDuration));
        }

        if (fadeInDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(fadeInDelay);
        }

        Coroutine inCo = null;
        if (fadeInSource != null)
        {
            inCo = StartCoroutine(FadeInRoutine(fadeInSource, targetInVolume, fadeInDuration));
        }

        if (outCo != null) yield return outCo;
        if (inCo != null) yield return inCo;

        Destroy(gameObject);
    }

    private IEnumerator FadeOutRoutine(AudioSource source, float duration)
    {
        float startVolume = source.volume;
        if (duration <= 0f)
        {
            source.volume = 0f;
            source.Stop();
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration && source != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            source.volume = Mathf.SmoothStep(startVolume, 0f, t);
            yield return null;
        }

        if (source != null)
        {
            source.volume = 0f;
            source.Stop();
        }
    }

    private IEnumerator FadeInRoutine(AudioSource source, float targetVolume, float duration)
    {
        source.volume = 0f;
        if (!source.isPlaying)
        {
            source.Play();
        }

        if (duration <= 0f)
        {
            source.volume = targetVolume;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration && source != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            source.volume = Mathf.SmoothStep(0f, targetVolume, t);
            yield return null;
        }

        if (source != null)
        {
            source.volume = targetVolume;
        }
    }
}