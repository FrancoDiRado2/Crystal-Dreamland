using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CombatCameraController : MonoBehaviour
{
    [Header("Spots de Cámara")]
    public Transform spotIntro;
    public Transform spotOverview;
    public Transform spotAmanTurn;
    public Transform spotBossTurn;

    [Header("Velocidad de Planos")]
    public float introSweepSpeed = 2.2f;
    public float turnTransitionSpeed = 3.5f;

    [Header("Respiración Sutil (Idle Sway)")]
    public float swayAmount = 0.06f;
    public float swaySpeed = 1.2f;

    [Header("Impacto (Shake + Mini Zoom)")]
    public float fovReturnSpeed = 6f;

    private Camera _cam;
    private float _baseFov = 60f;

    private Transform _targetSpot;
    private float _currentMoveSpeed = 3.5f;

    private Vector3 _basePosition;
    private Quaternion _baseRotation;

    private float _swayTimer = 0f;
    private float _shakeTimeRemaining = 0f;
    private float _shakeDuration = 0.2f;
    private float _shakeIntensity = 0f;

    private void Awake()
    {
        _cam = GetComponent<Camera>();
        if (_cam != null) _baseFov = _cam.fieldOfView;

        _basePosition = transform.position;
        _baseRotation = transform.rotation;
    }

    // Ubica la cámara al instante en Spot_Intro antes de sacar la foto del remolino
    public void SnapToIntro()
    {
        Transform startSpot = spotIntro != null ? spotIntro : spotOverview;
        if (startSpot == null) return;

        _basePosition = startSpot.position;
        _baseRotation = startSpot.rotation;
        transform.position = _basePosition;
        transform.rotation = _baseRotation;

        _targetSpot = startSpot;
        _shakeTimeRemaining = 0f;

        if (_cam != null) _cam.fieldOfView = _baseFov;
    }

    public void StartIntroSweep()
    {
        SetTarget(spotOverview, introSweepSpeed);
    }

    public void GoToOverview()
    {
        SetTarget(spotOverview, turnTransitionSpeed);
    }

    public void GoToAmanTurn()
    {
        SetTarget(spotAmanTurn != null ? spotAmanTurn : spotOverview, turnTransitionSpeed);
    }

    public void GoToBossTurn()
    {
        SetTarget(spotBossTurn != null ? spotBossTurn : spotOverview, turnTransitionSpeed);
    }

    public void TriggerImpact(float intensity = 0.18f, float duration = 0.22f, float fovPunch = 4f)
    {
        _shakeIntensity = intensity;
        _shakeDuration = Mathf.Max(0.01f, duration);
        _shakeTimeRemaining = _shakeDuration;

        if (_cam != null)
        {
            _cam.fieldOfView = Mathf.Max(25f, _baseFov - fovPunch);
        }
    }

    private void SetTarget(Transform spot, float speed)
    {
        if (spot == null) return;
        _targetSpot = spot;
        _currentMoveSpeed = speed;
    }

    private void LateUpdate()
    {
        // Si el juego está en pausa (timeScale == 0), congelamos la cámara.
        // En cámara lenta (0.2 / 0.3), sigue moviéndose fluido con unscaledDeltaTime.
        if (Time.timeScale <= 0f) return;

        float dt = Time.unscaledDeltaTime;

        if (_targetSpot != null)
        {
            float t = 1f - Mathf.Exp(-_currentMoveSpeed * dt);
            _basePosition = Vector3.Lerp(_basePosition, _targetSpot.position, t);
            _baseRotation = Quaternion.Slerp(_baseRotation, _targetSpot.rotation, t);
        }

        // Respiración suave (Idle Sway)
        _swayTimer += dt * swaySpeed;
        Vector3 right = _baseRotation * Vector3.right;
        Vector3 up = _baseRotation * Vector3.up;
        Vector3 swayOffset = (right * Mathf.Sin(_swayTimer) + up * Mathf.Cos(_swayTimer * 0.7f)) * swayAmount;

        // Sacudón de golpe (Camera Shake)
        Vector3 shakeOffset = Vector3.zero;
        if (_shakeTimeRemaining > 0f)
        {
            _shakeTimeRemaining -= dt;
            float decay = Mathf.Clamp01(_shakeTimeRemaining / _shakeDuration);
            shakeOffset = Random.insideUnitSphere * (_shakeIntensity * decay);
        }

        transform.position = _basePosition + swayOffset + shakeOffset;
        transform.rotation = _baseRotation;

        // Vuelta suave del FOV tras el mini zoom de impacto
        if (_cam != null && Mathf.Abs(_cam.fieldOfView - _baseFov) > 0.01f)
        {
            float fovT = 1f - Mathf.Exp(-fovReturnSpeed * dt);
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, _baseFov, fovT);
        }
    }
}