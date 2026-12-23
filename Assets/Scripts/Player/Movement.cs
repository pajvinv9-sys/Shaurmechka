using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Movement : MonoBehaviour
{
    public const string RunKeySetting = "RunKey";
    public const string DefaultRunKey = "Left Shift";
    public const float RunModify = 1.3f;

    public static IReadOnlyList<string> RunKeyChoices { get; } = Array.AsReadOnly(new[]
    {
        DefaultRunKey, "Right Shift", "Left Ctrl", "Right Ctrl", "Left Alt", "Caps Lock", "Tab"
    });

    // Скорость перемещения персонажа.
    [field: SerializeField] public float Speed { get; private set; } = 5f;
    public Rigidbody Rigidbody { get; private set; }

    // Действие Input System, отвечающее за ввод направления движения.
    [field: SerializeField] public InputAction MovementKeys { get; private set; }
    [field: SerializeField] public InputAction RunKey { get; private set; }

    private Vector2 _moveInput;
    private bool HasMovementInput => Speed > 0 && _moveInput.sqrMagnitude > 0.0001f;
    public bool IsWalk => HasMovementInput && !RunKey.IsPressed();
    public bool IsRun => HasMovementInput && RunKey.IsPressed();
    public bool IsStay => _moveInput.magnitude < 0.01f;

    public event Action<Vector2> MoveApplied;

    private void Awake()
    {
        if (Rigidbody == null)
        {
            Rigidbody = GetComponent<Rigidbody>();

            if (Rigidbody == null)
            {
                Debug.LogError("Rigidbody не найден");
            }
        }

        if (MovementKeys.bindings.Count == 0)
        {
            Debug.LogError("MovementKeys не назначен");
        }
    }

    private void OnEnable()
    {
        // Подписываемся на изменение ввода и включаем обработку действия.
        MovementKeys.Enable();
        MovementKeys.performed += OnMovement;
        MovementKeys.canceled += OnMovement;

        ApplyRunBinding();
        RunKey.wantsInitialStateCheck = true;
        RunKey.Enable();
        UIController.UpdateParams += ApplyRunBinding;
    }

    private void OnDisable()
    {
        // Удаляем подписки, чтобы избежать повторных вызовов обработчика.
        MovementKeys.performed -= OnMovement;
        MovementKeys.canceled -= OnMovement;
        MovementKeys.Disable();

        UIController.UpdateParams -= ApplyRunBinding;
        RunKey.Disable();

        // Сбрасываем ввод и остаточную скорость, чтобы персонаж не скользил
        // после блокировки управления (например, на время диалога).
        _moveInput = Vector2.zero;
        if (Rigidbody != null)
        {
            Vector3 velocity = Rigidbody.linearVelocity;
            velocity.x = 0f;
            velocity.z = 0f;
            Rigidbody.linearVelocity = velocity;
        }
    }

    private void OnMovement(InputAction.CallbackContext context)
    {
        // Сохраняем направление ввода; нормализация исключает ускорение по диагонали.
        _moveInput = context.ReadValue<Vector2>().normalized;
    }

    private void FixedUpdate()
    {
        Move();
    }

    private void Move()
    {
        float speedNow = IsRun ? Speed * RunModify : Speed;
        // Переводим ввод в направление относительно поворота персонажа.
        Vector3 moveDirection =
            transform.right * _moveInput.x +
            transform.forward * _moveInput.y;

        moveDirection.Normalize();

        // Меняем скорость по горизонтальным осям, сохраняя вертикальную скорость,
        // чтобы не мешать гравитации и прыжкам.
        Vector3 velocity = Rigidbody.linearVelocity;

        velocity.x = moveDirection.x * speedNow;
        velocity.z = moveDirection.z * speedNow;

        Rigidbody.linearVelocity = velocity;

        if (speedNow > 0f && _moveInput != Vector2.zero)
            MoveApplied?.Invoke(_moveInput);
    }

    private void ApplyRunBinding()
    {
        string savedKey = UIController.GetJson("", "settings")[RunKeySetting]?.ToString();
        string selectedKey = DefaultRunKey;
        foreach (string choice in RunKeyChoices)
        {
            if (choice == savedKey)
            {
                selectedKey = choice;
                break;
            }
        }

        string path = "<Keyboard>/" + selectedKey.Replace(" ", "");
        if (!string.Equals(RunKey.bindings[0].effectivePath, path, StringComparison.OrdinalIgnoreCase))
            RunKey.ApplyBindingOverride(0, path);
    }
}
