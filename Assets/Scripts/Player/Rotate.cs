
using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Управляет вращением игрока и камеры от мыши.
/// Скрипт должен находиться на игроке.
/// </summary>
public class Rotate : MonoBehaviour
{
    [field: SerializeField]
    public Transform CameraPivot { get; private set; }

    [field: SerializeField]
    public InputAction MouseDelta { get; private set; }

    [field: SerializeField]
    public float SensitiveX { get; private set; } = 0.1f;

    [field: SerializeField]
    public float SensitiveY { get; private set; } = 0.1f;

    [field: SerializeField]
    public float MinCameraAngle { get; private set; } = -90f;

    [field: SerializeField]
    public float MaxCameraAngle { get; private set; } = 90f;

    [field: SerializeField]
    public float SmoothSpeed { get; private set; } = 20f;

    [field: SerializeField]
    public bool UseSmoothing { get; set; } = false;

    [field: SerializeField]
    public bool FixedCamera { get; set; }

    private float yaw;
    private float pitch;

    private Vector2 mouseInput;
    private Vector2 currentInput;

    public Vector2 Input { get; private set; }

    public event Action<Vector2> LookApplied;

    private void UpdateParams()
    {
        SensitiveX = UIController.LoadFloat(
            "",
            "settings",
            "SensX",
            50f
        );

        SensitiveY = UIController.LoadFloat(
            "",
            "settings",
            "SensY",
            50f
        );
    }

    private void Awake()
    {
        UpdateParams();

        if (CameraPivot == null || MouseDelta == null)
        {
            Debug.LogError(
                "CameraPivot или MouseDelta не назначены.",
                this
            );

            enabled = false;
            return;
        }

        yaw = transform.eulerAngles.y;

        pitch = CameraPivot.localEulerAngles.x;

        if (pitch > 180f)
            pitch -= 360f;

        UIController.UpdateParams += UpdateParams;
    }

    private void OnEnable()
    {
        if (MouseDelta != null)
            MouseDelta.Enable();
    }

    private void OnDisable()
    {
        if (MouseDelta != null)
            MouseDelta.Disable();

        mouseInput = Vector2.zero;
        currentInput = Vector2.zero;
        Input = Vector2.zero;
    }

    private void OnDestroy()
    {
        UIController.UpdateParams -= UpdateParams;
    }

    private void Update()
    {
        if (PauseMenuUI.IsPaused)
        {
            mouseInput = Vector2.zero;
            Input = Vector2.zero;
            return;
        }

        mouseInput = MouseDelta.ReadValue<Vector2>();
        Input = mouseInput;

        if (mouseInput.sqrMagnitude > 0.01f)
        {
            Debug.Log(
                $"Mouse Delta: {mouseInput} | " +
                $"Magnitude: {mouseInput.magnitude}"
            );
        }
    }

    private void LateUpdate()
    {
        if (PauseMenuUI.IsPaused || FixedCamera)
        {
            currentInput = Vector2.zero;
            return;
        }

        // По умолчанию используем прямой ввод,
        // как в Starter Assets.
        if (UseSmoothing)
        {
            currentInput = Vector2.Lerp(
                currentInput,
                mouseInput,
                SmoothSpeed * Time.deltaTime
            );
        }
        else
        {
            currentInput = mouseInput;
        }

        if (currentInput.sqrMagnitude < 0.000001f)
            return;

        float yawDelta = currentInput.x * SensitiveX;

        float previousPitch = pitch;

        // Горизонтальное вращение.
        yaw += yawDelta;

        // Вертикальное вращение.
        pitch -= currentInput.y * SensitiveY;

        pitch = Mathf.Clamp(
            pitch,
            MinCameraAngle,
            MaxCameraAngle
        );

        // Вращение игрока.
        transform.rotation = Quaternion.Euler(
            0f,
            yaw,
            0f
        );

        // Вращение камеры.
        CameraPivot.localRotation = Quaternion.Euler(
            pitch,
            0f,
            0f
        );

        // Сохраняем совместимость с внешними подписчиками.
        Vector2 lookDelta = new Vector2(
            yawDelta,
            pitch - previousPitch
        );

        if (lookDelta != Vector2.zero)
            LookApplied?.Invoke(lookDelta);
    }
}
