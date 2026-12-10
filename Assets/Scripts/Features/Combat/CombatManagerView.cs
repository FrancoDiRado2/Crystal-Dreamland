using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;
using TMPro;

public class CombatManagerView : MonoBehaviour
{
    [Header("Exploración")]
    public GameObject mainCamera;
    public GameObject mainHUD;
    public PlayerView playerView;
    public Transform playerCombatSpot;
    public Animator playerAnimator;

    [Header("Combate")]
    public GameObject combatCamera;
    public CombatCameraController combatCameraController;
    public GameObject combatCanvas;

    [Header("Inmersión Combate")]
    public GameObject groundTorch;
    private bool _playerHadTorch = false;

    [Header("Transición Estilo Pokémon")]
    public RawImage transitionScreen;
    public Material swirlMaterial;

    [Header("UI Victoria Combate")]
    public GameObject victoryPanel;

    [Header("Game Over / Victoria")]
    public GameObject gameOverCanvas;
    public RawImage bloodScreen;
    public CanvasGroup gameOverUIGroup;

    public GameObject garmanarModel;
    public GameObject muroInvisible;

    [Header("Efectos Final Jefe (Implosión)")]
    public ParticleSystem garmanarDeathParticles;

    [Header("Textos")]
    public TextMeshProUGUI portalStatusText;
    public TextMeshProUGUI portalStatusShadow;
    public TextMeshProUGUI powerStatusText;
    public TextMeshProUGUI powerStatusShadow;
    public GameObject objectiveText;

    [Header("AUDIO - Combate")]
    public AudioSource globalMusicSource;
    public AudioSource combatBgmSource;
    public AudioSource sfxSource;

    public AudioClip combatMusic;
    public AudioClip transitionSfx;
    public AudioClip victoryMusicSfx;
    public AudioClip defeatMusicSfx;
    public AudioClip enemyDeathSfx;

    private EnemyViewModel _enemyViewModel;
    private CombatViewModel _combatViewModel;
    private PlayerViewModel _playerViewModel;
    private CombatCanvasView _combatCanvasView;

    private bool _combatActive = false;
    private bool _wasPlayerTurn = true;
    private bool _waitingForBossTurn = false;
    private int _lastEnemyHealth = int.MaxValue;

    public void Initialize(EnemyViewModel enemyViewModel, CombatViewModel combatViewModel)
    {
        _enemyViewModel = enemyViewModel;
        _combatViewModel = combatViewModel;

        _enemyViewModel.OnCombatStarted += StartCombatTransition;
        _enemyViewModel.OnAttackAnim += HandleBossAttackAnim;
        _enemyViewModel.OnHealthChanged += HandleBossDamaged;

        _combatViewModel.OnCombatEnded += EndCombatTransition;
        _combatViewModel.OnTurnMessageChanged += HandleTurnMessageChanged;

        if (globalMusicSource != null)
        {
            globalMusicSource.volume = 0.8f;
        }
    }

    private void StartCombatTransition()
    {
        StartCoroutine(StartCombatRoutine());
    }

    private IEnumerator StartCombatRoutine()
    {
        if (LevelNarrator.Instance != null) LevelNarrator.Instance.CortarNarracion();

        if (transitionScreen != null) transitionScreen.raycastTarget = true;
        if (sfxSource != null && transitionSfx != null) sfxSource.PlayOneShot(transitionSfx);

        if (globalMusicSource != null) StartCoroutine(FadeOutMusic(globalMusicSource, 1f));

        Time.timeScale = 0f;

        if (playerView != null)
        {
            if (_playerViewModel == null && playerView.ViewModel != null)
            {
                _playerViewModel = playerView.ViewModel;
                _playerViewModel.OnTakeDamageFlinch += HandlePlayerDamaged;
            }

            _playerHadTorch = playerView.IsTorchActive;
            if (_playerHadTorch) playerView.ForceTorchState(false);

            playerView.enabled = false;
            if (playerCombatSpot != null) playerView.TeleportTo(playerCombatSpot);
            if (playerAnimator != null) playerAnimator.SetFloat("Speed", 0f);
        }

        if (mainHUD != null) mainHUD.SetActive(false);

        RenderTexture snapshot = new RenderTexture(Screen.width, Screen.height, 24);
        Camera activeCam = Camera.main;
        if (activeCam != null)
        {
            activeCam.targetTexture = snapshot;
            activeCam.Render();
            activeCam.targetTexture = null;
        }

        transitionScreen.texture = snapshot;
        transitionScreen.material = swirlMaterial;
        transitionScreen.gameObject.SetActive(true);

        float elapsed = 0f;
        float duration = 1.2f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float str = Mathf.Lerp(0f, 15f, elapsed / duration);
            swirlMaterial.SetFloat("_SwirlStrength", str);
            yield return null;
        }
        swirlMaterial.SetFloat("_SwirlStrength", 15f);

        if (mainCamera != null) mainCamera.SetActive(false);
        if (combatCamera != null) combatCamera.SetActive(true);

        if (combatCameraController == null && combatCamera != null)
            combatCameraController = combatCamera.GetComponent<CombatCameraController>();

        // Arranca en Spot_Intro antes de sacar la foto del desenrollado
        if (combatCameraController != null) combatCameraController.SnapToIntro();

        if (groundTorch != null) groundTorch.SetActive(_playerHadTorch);

        Camera cCam = combatCamera.GetComponent<Camera>();
        if (cCam != null)
        {
            cCam.targetTexture = snapshot;
            cCam.Render();
            cCam.targetTexture = null;
        }
        transitionScreen.texture = snapshot;

        elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float str = Mathf.Lerp(15f, 0f, elapsed / duration);
            swirlMaterial.SetFloat("_SwirlStrength", str);
            yield return null;
        }
        swirlMaterial.SetFloat("_SwirlStrength", 0f);

        transitionScreen.gameObject.SetActive(false);
        snapshot.Release();

        if (combatCanvas != null) combatCanvas.SetActive(true);
        SetCombatButtonsVisible(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (combatBgmSource != null && combatMusic != null)
        {
            combatBgmSource.pitch = 1f;
            combatBgmSource.volume = 0.6f;
            combatBgmSource.clip = combatMusic;
            combatBgmSource.Play();
        }

        _combatActive = true;
        _wasPlayerTurn = true;
        _waitingForBossTurn = false;
        _lastEnemyHealth = int.MaxValue;

        Time.timeScale = 1f;

        // Barrido suave desde Spot_Intro hacia Spot_Overview
        if (combatCameraController != null) combatCameraController.StartIntroSweep();
    }

    private void HandleTurnMessageChanged(string message)
    {
        if (!_combatActive || _combatViewModel == null) return;
        if (string.IsNullOrEmpty(message)) return;

        if (_combatViewModel.IsPlayerTurn)
        {
            _wasPlayerTurn = true;
            _waitingForBossTurn = false;
            SetCombatButtonsVisible(true);
            if (combatCameraController != null) combatCameraController.GoToOverview();
        }
        else if (_wasPlayerTurn)
        {
            _wasPlayerTurn = false;
            _waitingForBossTurn = true;
            SetCombatButtonsVisible(false);
            if (combatCameraController != null) combatCameraController.GoToAmanTurn();
        }
        else if (_waitingForBossTurn)
        {
            _waitingForBossTurn = false;
            SetCombatButtonsVisible(false);
            if (combatCameraController != null) combatCameraController.GoToBossTurn();
        }
    }

    private void HandleBossAttackAnim()
    {
        if (!_combatActive) return;
        SetCombatButtonsVisible(false);
        if (combatCameraController != null) combatCameraController.GoToBossTurn();
    }

    private void SetCombatButtonsVisible(bool isVisible)
    {
        if (_combatCanvasView == null && combatCanvas != null)
            _combatCanvasView = combatCanvas.GetComponentInChildren<CombatCanvasView>(true);

        if (_combatCanvasView == null) return;

        if (_combatCanvasView.attackButton != null)
            _combatCanvasView.attackButton.gameObject.SetActive(isVisible);

        if (_combatCanvasView.healButton != null)
            _combatCanvasView.healButton.gameObject.SetActive(isVisible);
    }

    private void HandleBossDamaged(int newHealth)
    {
        if (!_combatActive || combatCameraController == null)
        {
            _lastEnemyHealth = newHealth;
            return;
        }

        if (newHealth < _lastEnemyHealth)
        {
            bool isCrit = IsCurrentMessageCritical();
            combatCameraController.TriggerImpact(
                isCrit ? 0.28f : 0.16f,
                isCrit ? 0.28f : 0.20f,
                isCrit ? 6f : 3.5f
            );
        }

        _lastEnemyHealth = newHealth;
    }

    private void HandlePlayerDamaged()
    {
        if (!_combatActive || combatCameraController == null) return;

        bool isCrit = IsCurrentMessageCritical();
        combatCameraController.TriggerImpact(
            isCrit ? 0.30f : 0.20f,
            isCrit ? 0.30f : 0.24f,
            isCrit ? 6.5f : 4f
        );
    }

    private bool IsCurrentMessageCritical()
    {
        if (_combatViewModel == null || string.IsNullOrEmpty(_combatViewModel.CurrentTurnMessage))
            return false;

        string msg = _combatViewModel.CurrentTurnMessage;
        return msg.IndexOf("CRIT", StringComparison.OrdinalIgnoreCase) >= 0
            || msg.IndexOf("CRÍT", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void EndCombatTransition(bool playerWon)
    {
        _combatActive = false;
        StartCoroutine(EndCombatRoutine(playerWon));
    }

    private IEnumerator EndCombatRoutine(bool playerWon)
    {
        if (combatCanvas != null) combatCanvas.SetActive(false);
        if (groundTorch != null) groundTorch.SetActive(false);

        if (playerWon)
        {
            // --- VICTORIA ---
            Time.timeScale = 0.2f;
            if (combatCameraController != null) combatCameraController.GoToBossTurn();

            if (sfxSource != null && victoryMusicSfx != null) sfxSource.PlayOneShot(victoryMusicSfx);
            if (sfxSource != null && enemyDeathSfx != null) sfxSource.PlayOneShot(enemyDeathSfx);
            if (combatBgmSource != null) combatBgmSource.Stop();

            if (victoryPanel != null) victoryPanel.SetActive(true);

            if (garmanarModel != null)
            {
                Vector3 originalPos = garmanarModel.transform.position;
                float shakeTime = 0f;
                while (shakeTime < 1.5f)
                {
                    shakeTime += Time.unscaledDeltaTime;
                    garmanarModel.transform.position = originalPos + (UnityEngine.Random.insideUnitSphere * 0.25f);
                    yield return null;
                }
                garmanarModel.transform.position = originalPos;

                if (garmanarDeathParticles != null)
                {
                    garmanarDeathParticles.transform.SetParent(null);
                    garmanarDeathParticles.Play();
                }

                // Sacudón fuerte justo cuando explota Garmanar
                if (combatCameraController != null)
                    combatCameraController.TriggerImpact(0.35f, 0.4f, 7f);

                Renderer[] renderers = garmanarModel.GetComponentsInChildren<Renderer>();
                foreach (var r in renderers) r.enabled = false;

                Collider[] colliders = garmanarModel.GetComponentsInChildren<Collider>();
                foreach (var c in colliders) c.enabled = false;
            }

            yield return new WaitForSecondsRealtime(2f);

            if (victoryPanel != null) victoryPanel.SetActive(false);

            Time.timeScale = 1f;
            if (globalMusicSource != null)
            {
                globalMusicSource.UnPause();
                globalMusicSource.volume = 0.8f;
            }

            if (combatCamera != null) combatCamera.SetActive(false);
            if (mainCamera != null) mainCamera.SetActive(true);
            if (mainHUD != null) mainHUD.SetActive(true);

            if (playerView != null)
            {
                playerView.enabled = true;
                if (_playerHadTorch) playerView.ForceTorchState(true);

                if (playerAnimator != null)
                {
                    playerAnimator.SetFloat("Speed", 0f);
                    playerAnimator.Play("Idle");
                }
            }

            if (muroInvisible != null) muroInvisible.SetActive(true);

            if (portalStatusText != null)
            {
                portalStatusText.text = "¡Cross the Gate!";
                if (portalStatusShadow != null) portalStatusShadow.text = portalStatusText.text;
            }
            if (powerStatusText != null)
            {
                powerStatusText.text = "Free Way";
                if (powerStatusShadow != null) powerStatusShadow.text = powerStatusText.text;
            }
            if (objectiveText != null) objectiveText.SetActive(false);
            if (_combatViewModel != null) _combatViewModel.ClearTurnMessage();

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            // --- GAME OVER ---
            if (combatCameraController != null)
            {
                combatCameraController.GoToAmanTurn();
                combatCameraController.TriggerImpact(0.28f, 0.35f, 5f);
            }

            if (playerView != null) playerView.PlayDeathAnimation();
            if (sfxSource != null && defeatMusicSfx != null) sfxSource.PlayOneShot(defeatMusicSfx);

            Time.timeScale = 0.3f;
            if (combatBgmSource != null) StartCoroutine(DistortMusic(combatBgmSource));

            if (playerView != null)
            {
                StartCoroutine(HierarchyCollapsePlayer(playerView.transform, 1.5f));
            }

            if (gameOverCanvas != null) gameOverCanvas.SetActive(true);

            if (gameOverUIGroup != null)
            {
                gameOverUIGroup.alpha = 0f;
                gameOverUIGroup.interactable = false;
                gameOverUIGroup.blocksRaycasts = false;
            }

            if (bloodScreen != null)
            {
                bloodScreen.color = new Color(0.5f, 0f, 0f, 0f);
                StartCoroutine(FadeBloodBackground(2.5f));
            }

            yield return new WaitForSecondsRealtime(2f);

            Time.timeScale = 0f;

            if (gameOverUIGroup != null)
            {
                StartCoroutine(FadeInGameOverMenu(gameOverUIGroup, 1.5f));
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private IEnumerator DistortMusic(AudioSource source)
    {
        float t = 0f;
        while (t < 2f)
        {
            t += Time.unscaledDeltaTime;
            source.pitch = Mathf.Lerp(1f, 0.4f, t / 2f);
            source.volume = Mathf.Lerp(0.6f, 0.1f, t / 2f);
            yield return null;
        }
        source.Stop();
    }

    private IEnumerator FadeBloodBackground(float duration)
    {
        if (bloodScreen == null) yield break;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float alpha = Mathf.Lerp(0f, 0.75f, t / duration);
            bloodScreen.color = new Color(0.5f, 0f, 0f, alpha);
            yield return null;
        }
    }

    private IEnumerator FadeInGameOverMenu(CanvasGroup cg, float duration)
    {
        cg.alpha = 0f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            cg.alpha = Mathf.Lerp(0f, 1f, t / duration);
            yield return null;
        }
        cg.alpha = 1f;
        cg.interactable = true;
        cg.blocksRaycasts = true;
    }

    private IEnumerator HierarchyCollapsePlayer(Transform playerTransform, float duration)
    {
        if (playerAnimator != null) playerAnimator.enabled = false;
        CharacterController cc = playerTransform.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        GameObject pivotGO = new GameObject("DeathPivot_Feet");
        pivotGO.transform.position = playerTransform.position + Vector3.down * 1f;
        pivotGO.transform.rotation = playerTransform.rotation;

        playerTransform.SetParent(pivotGO.transform);

        Quaternion startRot = pivotGO.transform.rotation;
        Quaternion endRot = startRot * Quaternion.Euler(-90f, 0f, 0f);

        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            pivotGO.transform.rotation = Quaternion.Slerp(startRot, endRot, t / duration);
            yield return null;
        }
    }

    private IEnumerator FadeOutMusic(AudioSource source, float duration)
    {
        float startVolume = source.volume;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            source.volume = Mathf.Lerp(startVolume, 0f, t / duration);
            yield return null;
        }
        source.Pause();
    }

    public void RestartLevel()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void OnDestroy()
    {
        if (_enemyViewModel != null)
        {
            _enemyViewModel.OnCombatStarted -= StartCombatTransition;
            _enemyViewModel.OnAttackAnim -= HandleBossAttackAnim;
            _enemyViewModel.OnHealthChanged -= HandleBossDamaged;
        }

        if (_combatViewModel != null)
        {
            _combatViewModel.OnCombatEnded -= EndCombatTransition;
            _combatViewModel.OnTurnMessageChanged -= HandleTurnMessageChanged;
        }

        if (_playerViewModel != null)
        {
            _playerViewModel.OnTakeDamageFlinch -= HandlePlayerDamaged;
        }
    }
}