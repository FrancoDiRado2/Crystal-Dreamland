using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class MainHUDView : MonoBehaviour
{
    public static MainHUDView Instance;

    private PlayerViewModel _playerVM;

    [Header("Contenedor General de Juego")]
    [SerializeField] private GameObject _hudGameplayPanel;

    [Header("Cartel de Inicio (Centro)")]
    [SerializeField] private GameObject _namePopupPanel;
    [SerializeField] private TMP_InputField _popupNameInput;

    [Header("Panel Jugador (Arriba Izquierda)")]
    [SerializeField] private TextMeshProUGUI _hudNameText;
    [SerializeField] private TextMeshProUGUI _nameShadow;

    [SerializeField] private TextMeshProUGUI _levelText;
    [SerializeField] private TextMeshProUGUI _levelShadow;

    [SerializeField] private TextMeshProUGUI _powerText;
    [SerializeField] private TextMeshProUGUI _powerShadow;

    [Header("Misiones (Cristal Progresivo)")]
    [SerializeField] private Image _crystalFillImage;
    [SerializeField] private RectTransform _crystalVisualRoot;
    [SerializeField] private int _totalCrystalsRequired = 4;
    [SerializeField] private TextMeshProUGUI _crystalsText;
    [SerializeField] private TextMeshProUGUI _crystalCountShadow;

    [Header("Avisos en Pantalla")]
    public TextMeshProUGUI warningText;

    [Header("Check Boss (Portal Radial)")]
    [SerializeField] private Image _portalFillImage;
    [SerializeField] private RectTransform _portalIconTransform;
    [SerializeField] private Color _portalChargingColor = new Color(0.35f, 0.78f, 1f, 1f);
    [SerializeField] private Color _portalReadyColor = new Color(1f, 0.85f, 0.3f, 1f);
    [SerializeField] private TextMeshProUGUI _bossCheckText;
    [SerializeField] private TextMeshProUGUI _bossCheckShadow;
    [SerializeField] private int _basePower = 15;
    [SerializeField] private int _bossRequiredPower = 25;

    [Header("Feedback Portal al 100%")]
    [SerializeField] private Image _portalGlowImage;
    [SerializeField] private float _portalPulseSpeed = 3.2f;
    [SerializeField] private float _portalPulseAmount = 0.05f;
    [SerializeField] private float _portalSweepSpeed = 1.1f;
    [SerializeField] private float _portalSweepPause = 0.2f;
    [SerializeField] private AudioSource _uiAudioSource;
    [SerializeField] private AudioClip _portalReadySfx;
    [Range(0f, 1f)] [SerializeField] private float _portalReadyVolume = 0.45f;

    [Header("Controles Visuales (Antorcha y Movimiento)")]
    [SerializeField] private Image _torchIconImage;
    [SerializeField] private Color _torchOnColor = new Color(1f, 0.62f, 0.26f, 1f);
    [SerializeField] private Color _torchOffColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
    [SerializeField] private CanvasGroup _movementHintsGroup;
    [SerializeField] private float _movementHintsVisibleSeconds = 7f;

    public bool HasSetPlayerName { get; private set; } = false;

    private static string _savedPlayerName = "";

    private Coroutine _warningCoroutine;
    private Coroutine _crystalPulseCoroutine;
    private Coroutine _movementFadeCoroutine;
    private int _lastCrystalCount = -1;

    private bool _isPortalReady = false;
    private bool _hasPlayedPortalReadySfx = false;
    private bool _hasInitializedPower = false;
    private Vector3 _portalIconBaseScale = Vector3.one;
    private float _portalReadyTimer = 0f;

    private void Awake()
    {
        if (Instance == null) Instance = this;

        if (_portalIconTransform != null)
            _portalIconBaseScale = _portalIconTransform.localScale;

        SetupPortalGlowImage();
        if (_portalGlowImage != null && !_isPortalReady)
            _portalGlowImage.gameObject.SetActive(false);
    }

    private void SetupPortalGlowImage()
    {
        if (_portalGlowImage == null) return;

        _portalGlowImage.rectTransform.localRotation = Quaternion.identity;
        _portalGlowImage.type = Image.Type.Filled;
        _portalGlowImage.fillMethod = Image.FillMethod.Radial360;
        _portalGlowImage.fillOrigin = (int)Image.Origin360.Top;
        _portalGlowImage.fillClockwise = true;
        _portalGlowImage.fillAmount = 0f;
    }

    public void Initialize(PlayerViewModel playerVM)
    {
        _playerVM = playerVM;
        _playerVM.OnPowerChanged += UpdatePowerUI;
        _playerVM.OnCrystalsChanged += UpdateCrystalUI;

        UpdatePowerUI(_playerVM.GetCurrentPower());
        UpdateCrystalUI(_playerVM.CrystalsCollected);
    }

    private void OnEnable()
    {
        if (_popupNameInput != null) _popupNameInput.onEndEdit.AddListener(OnNameInputFinished);
    }

    private void OnDisable()
    {
        if (_popupNameInput != null) _popupNameInput.onEndEdit.RemoveAllListeners();
    }

    private void OnDestroy()
    {
        if (_playerVM != null)
        {
            _playerVM.OnPowerChanged -= UpdatePowerUI;
            _playerVM.OnCrystalsChanged -= UpdateCrystalUI;
        }
    }

    private void Start()
    {
        if (_levelText != null)
        {
            _levelText.text = "LV 1";
            if (_levelShadow != null) _levelShadow.text = _levelText.text;
        }

        if (warningText != null) warningText.gameObject.SetActive(false);

        UpdateTorchUI(false);

        if (!string.IsNullOrEmpty(_savedPlayerName))
        {
            if (_hudNameText != null)
            {
                _hudNameText.text = _savedPlayerName;
                if (_nameShadow != null) _nameShadow.text = _savedPlayerName;
            }

            if (_namePopupPanel != null) _namePopupPanel.SetActive(false);
            if (_hudGameplayPanel != null) _hudGameplayPanel.SetActive(true);

            HasSetPlayerName = true;
            Time.timeScale = 1f;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            StartMovementHintsFade();
        }
        else
        {
            if (_hudGameplayPanel != null) _hudGameplayPanel.SetActive(false);
            if (_namePopupPanel != null) _namePopupPanel.SetActive(true);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Time.timeScale = 0f;
        }
    }

    private void Update()
    {
        if (!_isPortalReady) return;

        _portalReadyTimer += Time.deltaTime;

        // Pulso sutil opcional (dejá Portal Icon Transform vacío si no lo querés)
        if (_portalIconTransform != null)
        {
            float pulse = 1f + Mathf.Sin(_portalReadyTimer * _portalPulseSpeed) * _portalPulseAmount;
            _portalIconTransform.localScale = _portalIconBaseScale * pulse;
        }

        // Barrido de brillo por la silueta exacta sin rotar la imagen
        if (_portalGlowImage != null)
        {
            float speed = Mathf.Max(0.1f, _portalSweepSpeed);
            float totalCycle = 2f + Mathf.Max(0f, _portalSweepPause);
            float cycle = (_portalReadyTimer * speed) % totalCycle;

            if (cycle < 1f)
            {
                _portalGlowImage.fillClockwise = true;
                _portalGlowImage.fillAmount = Mathf.SmoothStep(0f, 1f, cycle);
            }
            else if (cycle < 2f)
            {
                _portalGlowImage.fillClockwise = false;
                _portalGlowImage.fillAmount = Mathf.SmoothStep(1f, 0f, cycle - 1f);
            }
            else
            {
                _portalGlowImage.fillAmount = 0f;
            }
        }
    }

    private void OnNameInputFinished(string playerName)
    {
        if (!string.IsNullOrEmpty(playerName))
        {
            _savedPlayerName = playerName;

            if (_hudNameText != null)
            {
                _hudNameText.text = playerName;
                if (_nameShadow != null) _nameShadow.text = _hudNameText.text;
            }

            if (_namePopupPanel != null) _namePopupPanel.SetActive(false);
            if (_hudGameplayPanel != null) _hudGameplayPanel.SetActive(true);

            HasSetPlayerName = true;
            Time.timeScale = 1f;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            StartMovementHintsFade();
        }
    }

    private void UpdateCrystalUI(int currentCrystals)
    {
        float ratio = _totalCrystalsRequired > 0
            ? Mathf.Clamp01((float)currentCrystals / _totalCrystalsRequired)
            : 1f;

        if (_crystalFillImage != null)
        {
            _crystalFillImage.fillAmount = ratio;
        }

        if (_crystalsText != null)
        {
            _crystalsText.text = $"{currentCrystals}/{_totalCrystalsRequired}";
            if (_crystalCountShadow != null) _crystalCountShadow.text = _crystalsText.text;
        }

        if (_lastCrystalCount >= 0 && currentCrystals > _lastCrystalCount && _crystalVisualRoot != null)
        {
            if (_crystalPulseCoroutine != null) StopCoroutine(_crystalPulseCoroutine);
            _crystalPulseCoroutine = StartCoroutine(PulseCrystalRoutine());
        }

        _lastCrystalCount = currentCrystals;
    }

    private void UpdatePowerUI(int currentPower)
    {
        if (_powerText != null)
        {
            _powerText.text = currentPower.ToString();
            if (_powerShadow != null) _powerShadow.text = _powerText.text;
        }

        float denominator = _bossRequiredPower - _basePower;
        float ratio = denominator > 0f
            ? Mathf.Clamp01(Mathf.InverseLerp(_basePower, _bossRequiredPower, currentPower))
            : 1f;

        int percentage = Mathf.RoundToInt(ratio * 100f);
        bool isReady = currentPower >= _bossRequiredPower;

        if (_portalFillImage != null)
        {
            _portalFillImage.fillAmount = ratio;
            _portalFillImage.color = isReady ? _portalReadyColor : _portalChargingColor;
        }

        if (_bossCheckText != null)
        {
            _bossCheckText.text = isReady ? "100%" : $"{percentage}%";
            _bossCheckText.color = isReady ? _portalReadyColor : Color.white;
            if (_bossCheckShadow != null) _bossCheckShadow.text = _bossCheckText.text;
        }

        bool wasReady = _isPortalReady;
        _isPortalReady = isReady;

        if (_portalGlowImage != null)
        {
            if (isReady && !wasReady)
            {
                SetupPortalGlowImage();
            }
            _portalGlowImage.gameObject.SetActive(isReady);
        }

        if (isReady && !wasReady)
        {
            _portalReadyTimer = 0f;

            if (_hasInitializedPower && !_hasPlayedPortalReadySfx)
            {
                _hasPlayedPortalReadySfx = true;
                PlayPortalReadySound();
            }
        }
        else if (!isReady && _portalIconTransform != null)
        {
            _portalIconTransform.localScale = _portalIconBaseScale;
        }

        _hasInitializedPower = true;
    }

    private void PlayPortalReadySound()
    {
        if (_portalReadySfx == null) return;

        if (_uiAudioSource == null)
        {
            _uiAudioSource = GetComponent<AudioSource>();
            if (_uiAudioSource == null)
            {
                _uiAudioSource = gameObject.AddComponent<AudioSource>();
                _uiAudioSource.playOnAwake = false;
                _uiAudioSource.spatialBlend = 0f;
            }
        }

        _uiAudioSource.PlayOneShot(_portalReadySfx, _portalReadyVolume);
    }

    public void UpdateTorchUI(bool isActive)
    {
        if (_torchIconImage != null)
        {
            _torchIconImage.color = isActive ? _torchOnColor : _torchOffColor;
        }
    }

    private void StartMovementHintsFade()
    {
        if (_movementHintsGroup == null) return;

        if (_movementFadeCoroutine != null) StopCoroutine(_movementFadeCoroutine);
        _movementFadeCoroutine = StartCoroutine(FadeOutMovementHintsRoutine());
    }

    private IEnumerator FadeOutMovementHintsRoutine()
    {
        _movementHintsGroup.gameObject.SetActive(true);
        _movementHintsGroup.alpha = 1f;

        yield return new WaitForSeconds(_movementHintsVisibleSeconds);

        float duration = 1.2f;
        float t = 0f;
        while (t < duration && _movementHintsGroup != null)
        {
            t += Time.deltaTime;
            _movementHintsGroup.alpha = Mathf.Lerp(1f, 0f, t / duration);
            yield return null;
        }

        if (_movementHintsGroup != null)
        {
            _movementHintsGroup.alpha = 0f;
            _movementHintsGroup.gameObject.SetActive(false);
        }
    }

    private IEnumerator PulseCrystalRoutine()
    {
        Vector3 baseScale = Vector3.one;
        Vector3 peakScale = Vector3.one * 1.25f;
        float halfDuration = 0.14f;

        float t = 0f;
        while (t < halfDuration)
        {
            t += Time.deltaTime;
            _crystalVisualRoot.localScale = Vector3.Lerp(baseScale, peakScale, t / halfDuration);
            yield return null;
        }

        t = 0f;
        while (t < halfDuration)
        {
            t += Time.deltaTime;
            _crystalVisualRoot.localScale = Vector3.Lerp(peakScale, baseScale, t / halfDuration);
            yield return null;
        }

        _crystalVisualRoot.localScale = baseScale;
    }

    public void ShowWarning(string mensaje)
    {
        if (warningText != null)
        {
            if (_warningCoroutine != null) StopCoroutine(_warningCoroutine);
            _warningCoroutine = StartCoroutine(CartelRoutine(mensaje));
        }
    }

    private IEnumerator CartelRoutine(string mensaje)
    {
        warningText.text = mensaje;
        warningText.gameObject.SetActive(true);
        yield return new WaitForSeconds(2f);
        warningText.gameObject.SetActive(false);
    }
}