using System;
using System.Collections;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

public class TimeEvent : MonoBehaviour
{
    private enum PreviousWaitMode
    {
        None,
        WaitForStart,
        WaitForEnd
    }
    private enum EventEndMode
    {
        OwnDuration,
        WithStartPrevious,
        WithEndPrevious
    }

    private enum EventState
    {
        Playing,
        Finished,
        Completed,
        Failed
    }

    [SerializeField, Min(0)] private float startTime;

    [SerializeField, Min(0.5f)] private float duration;

    [SerializeField] private bool isRandomDuration;
    [SerializeField, Min(0.5f)] private float minDuration;
    [SerializeField, Min(0.5f)] private float maxDuration;
    [SerializeField] private GameEvent[] gameEvents;

    [SerializeField] private bool isRepeat;
    [SerializeField, Min(0)] private float repeatDelay;
    [SerializeField, Min(0)] private int repeatCount;

    [SerializeField] private bool isRandomDelay;
    [SerializeField, Min(0)] private float minRepeatDelay;
    [SerializeField, Min(0)] private float maxRepeatDelay;

    [SerializeField] private TimeEvent previousEvent;
    [SerializeField] private PreviousWaitMode waitMode;
    [SerializeField] private float startOffset;

    [SerializeField] private EventEndMode endMode;
    [SerializeField] private float endOffset;
    [SerializeField] private bool forceEndOnParent;


    private EventState CurrentState;

    /// <summary>
    /// Запланированное абсолютное время окончания текущего цикла.
    /// </summary>
    public float plannedEndTime { get; private set; }
    
    /// <summary>
    /// Запланированное абсолютное время начала текущего цикла.
    /// </summary>
    public float plannedStartTime { get; private set; }

    public Action AStart;
    public Action AEnd;

    /// <summary>
    /// Указывает, существует ли зависимость от другого события
    /// и выбран ли режим ожидания его начала или окончания.
    /// </summary>
    private bool isDependent => previousEvent != null && waitMode != PreviousWaitMode.None;
    private float repeatCountNow = 0;
    private bool isEventRunning;
    private int plannedCycleVersion;
    private bool hasPlannedCycle;

    private float _currentDuration;
    private float currentDuration
    {
        get
        {
            if (!isRandomDuration) return duration;
            if (_currentDuration <= 0f)
                _currentDuration = UnityEngine.Random.Range(minDuration, maxDuration);
            return _currentDuration;
        }
        set
        {
            if (isRandomDuration)
                _currentDuration = UnityEngine.Random.Range(minDuration, maxDuration);
            else return;
        }
    }

    private float _currentDelay;
    private float currentDelay
    {
        get
        {
            if (!isRandomDelay) return repeatDelay;
            if (_currentDelay <= 0f)
                _currentDelay = UnityEngine.Random.Range(minRepeatDelay, maxRepeatDelay);
            return _currentDelay;
        }
        set
        {
            if (isRandomDelay)
                _currentDelay = UnityEngine.Random.Range(minRepeatDelay, maxRepeatDelay);
            else return;
        }
    }

    /// <summary>
    /// Проверяет корректность настроек события перед его запуском.
    /// Проверяются длительность, список GameEvent, параметры повторений
    /// и ограничения случайной длительности и задержки.
    /// При обнаружении ошибки переводит событие в состояние Failed.
    /// </summary>
    private bool FindErrors()
    {
        bool findError = false;

        if (startTime < 0)
        {
            Debug.LogError("Время начала события не может быть отрицательным!");
            findError = true;
        }
        if (duration < 0)
        {
            Debug.LogError("Длительность события не может быть отрицательной!");
            findError = true;
        }
        if (gameEvents == null || gameEvents.Length == 0)
        {
            Debug.LogError("Событие пустое!");
            findError = true;
        }
        else
        {
            for (int i = 0; i < gameEvents.Length; i++)
            {
                if (gameEvents[i] == null)
                {
                    Debug.LogError($"Элемент gameEvents[{i}] не назначен!");
                    findError = true;
                }
            }
        }
        if (!isRepeat && isRandomDelay)
        {
            Debug.LogError("Несогласованность isRepeat и isRandomRepeat");
            findError = true;
        }
        if (repeatDelay < 0)
        {
            Debug.LogError("Перерыв между событиями не может быть отрицательным!");
            findError = true;
        }
        if (repeatCount < 0)
        {
            Debug.LogError("Количество повторений не может быть отрицательным!");
            findError = true;
        }
        if (isRandomDelay)
        {
            if (maxRepeatDelay < minRepeatDelay || maxRepeatDelay < 0 || minRepeatDelay < 0)
            {
                Debug.LogError("Неверное ограничение рандомного перерыва!");
                findError = true;
            }
        }
        if (isRandomDuration)
        {
            if (maxDuration < minDuration || maxDuration < 0 || minDuration < 0)
            {
                Debug.LogError("Неверное ограничение рандомной длительности!");
                findError = true;
            }
        }
        if (findError)
            CurrentState = EventState.Failed;

        return findError;
    }

    /// <summary>
    /// Точка входа события после создания объекта.
    /// Проверяет настройки и определяет способ запуска:
    /// независимо по собственному расписанию или с ожиданием
    /// указанного родительского события.
    /// </summary>
    private IEnumerator Start()
    {
        if (FindErrors())
            yield break;

        while (TutorialManager.Instance != null && TutorialManager.Instance.IsRunning)
            yield return null;
        Debug.Log("Ошибок не обнаружено");
        if (!isDependent)
        {
            Debug.Log("Запуск независимого события");
            StartCoroutine(EventCoroutine());
        }
        else
        {
            Debug.Log("Запуск зависимого события");
            DependSet();
        }
    }

    /// <summary>
    /// Основная корутина независимого события.
    /// Планирует первый цикл, ожидает его начала и окончания,
    /// запускает и останавливает GameEvent.
    /// При включённых повторениях рассчитывает время следующего цикла.
    /// </summary>
    private IEnumerator EventCoroutine()
    {
        float nextStart = Time.time + startTime;
        PlanCycle(nextStart);

        while (CurrentState != EventState.Completed)
        {
            yield return WaitUntilTime(plannedStartTime);
            if (CurrentState == EventState.Completed) yield break;

            StartEvent();
            float thisCycleEnd = plannedEndTime;
            yield return WaitUntilTime(thisCycleEnd);
            if (CurrentState == EventState.Completed) yield break;
            EndEvent();

            if (!isRepeat || (repeatCount != 0 && repeatCountNow >= repeatCount))
            {
                CurrentState = EventState.Completed;
                yield break;
            }

            float delay = currentDelay;
            _currentDelay = 0f;
            nextStart = Time.time + delay;
            PlanCycle(nextStart);
        }
    }

    /// <summary>
    /// Корутина зависимого события.
    /// Ожидает появления нового запланированного цикла родителя,
    /// рассчитывает собственное время запуска с учётом startOffset,
    /// выполняет циклы события и контролирует их окончание
    /// относительно временных границ родительского цикла.
    /// </summary>
    private IEnumerator DependEventCoroutine()
    {
        int handledCycle = 0;

        while (CurrentState != EventState.Completed)
        {
            yield return new WaitUntil(() => previousEvent == null ||
                (previousEvent.hasPlannedCycle &&
                 previousEvent.plannedCycleVersion > handledCycle));

            if (previousEvent == null ||
                CurrentState == EventState.Completed)
                yield break;

            handledCycle = previousEvent.plannedCycleVersion;

            float parentCycleStart = previousEvent.plannedStartTime;
            float parentCycleEnd = previousEvent.plannedEndTime;

            float startAnchor = waitMode == PreviousWaitMode.WaitForStart
                ? parentCycleStart
                : parentCycleEnd;

            float targetStart = startAnchor + startOffset + startTime;

            yield return WaitUntilTime(targetStart);

            if (CurrentState == EventState.Completed)
                yield break;

            while (true)
            {
                PlannedOwnCycle();

                StartEvent();

                float targetEnd = plannedEndTime;

                if (endMode != EventEndMode.OwnDuration)
                {
                    float endAnchor = endMode == EventEndMode.WithStartPrevious
                        ? parentCycleStart
                        : parentCycleEnd;

                    float parentTargetEnd = endAnchor + endOffset;

                    if (forceEndOnParent)
                        targetEnd = Mathf.Min(targetEnd, parentTargetEnd);
                }

                yield return WaitUntilTime(targetEnd);

                if (isEventRunning)
                    EndEvent();

                if (!isRepeat ||
                    (repeatCount != 0 &&
                     repeatCountNow >= repeatCount))
                    break;

                float delay = currentDelay;
                _currentDelay = 0f;

                if (Time.time + delay >= parentCycleEnd)
                    break;

                yield return WaitUntilTime(Time.time + delay);

                if (Time.time >= parentCycleEnd)
                    break;
            }

            if (!previousEvent.isRepeat ||
                (previousEvent.repeatCount != 0 &&
                 handledCycle >= previousEvent.repeatCount))
            {
                CurrentState = EventState.Completed;
                yield break;
            }
        }
    }

    /// <summary>
    /// Настраивает зависимый режим работы.
    /// Проверяет недопустимую зависимость объекта от самого себя
    /// и запускает корутину ожидания родительского события.
    /// </summary>
    private void DependSet()
    {
        if (previousEvent == this)
        {
            Debug.LogError("Событие не может зависеть от самого себя.", this);
            CurrentState = EventState.Failed;
            return;
        }

        if (previousEvent == null || waitMode == PreviousWaitMode.None)
            return;

        StartCoroutine(DependEventCoroutine());
    }

    /// <summary>
    /// Приостанавливает выполнение корутины до наступления
    /// указанного абсолютного времени по шкале Time.time.
    /// Если целевое время уже наступило, продолжает выполнение
    /// без дополнительного ожидания.
    /// </summary>
    private IEnumerator WaitUntilTime(float targetTime)
    {
        float remaining = targetTime - Time.time;
        if (remaining > 0f)
            yield return new WaitForSeconds(remaining);
    }

    /// <summary>
    /// Создаёт новый цикл зависимого события.
    /// Генерирует длительность, фиксирует фактическое время начала,
    /// рассчитывает время окончания и обновляет версию запланированного цикла.
    /// </summary>
    private void PlannedOwnCycle()
    {
        _currentDuration = 0f;
        float cycleDuration = currentDuration;
        plannedStartTime = Time.time;
        plannedEndTime = plannedStartTime + cycleDuration;
        plannedCycleVersion++;
        hasPlannedCycle = true;
    }

    /// <summary>
    /// Планирует цикл независимого события на заданное абсолютное время.
    /// Генерирует длительность с учётом режима случайной длительности,
    /// сохраняет временные границы цикла и уведомляет зависимые события
    /// об обновлении расписания через plannedCycleVersion.
    /// </summary>
    private void PlanCycle(float absoluteStartTime)
    {
        _currentDuration = 0f;
        float cycleDuration = currentDuration;
        plannedStartTime = absoluteStartTime;
        plannedEndTime = absoluteStartTime + cycleDuration;
        plannedCycleVersion++;
        hasPlannedCycle = true;

        Debug.Log($"Создано событие c {gameEvents[0].GetType().ToString()}\n" +
                  $"Запланированное время начала {plannedStartTime}\n" +
                  $"Запланированная длительность {cycleDuration}\n" +
                  $"Запланированное время конца {plannedEndTime}");
    }

    /// <summary>
    /// Активирует все GameEvent, входящие в текущий цикл.
    /// Защищает от повторного запуска уже работающего события
    /// и вызывает пользовательское событие AStart.
    /// </summary>
    private void StartEvent()
    {
        if (CurrentState == EventState.Completed || isEventRunning)
            return;

        foreach (var e in gameEvents)
        {
            Debug.Log($"Событие {e.GetType().ToString()} началось");
            e.Activate();
        }
        CurrentState = EventState.Playing;
        isEventRunning = true;
        AStart?.Invoke();
    }

    /// <summary>
    /// Деактивирует все GameEvent текущего цикла.
    /// Увеличивает счётчик выполненных запусков,
    /// обновляет состояние события и вызывает пользовательское событие AEnd.
    /// </summary>
    private void EndEvent()
    {
        if (!isEventRunning)
            return;

        foreach (var e in gameEvents)
        {
            Debug.Log($"Событие {e.GetType().ToString()} закончилось");
            e.Deactivate();
        }

        repeatCountNow += 1;
        isEventRunning = false;
        CurrentState = EventState.Finished;
        AEnd?.Invoke();
    }

    public void DeactivateImmediate()
    {
        foreach (var e in gameEvents)
            e.DeactivateImmediate();
    }
    public void Deactivate()
    {
        foreach (var e in gameEvents)
            e.Deactivate();
    }
}




#if UNITY_EDITOR
[CustomEditor(typeof(TimeEvent))]
public class TimeEventEditor : Editor
{
    // Основные настройки
    private SerializedProperty startTime;
    private SerializedProperty gameEvents;

    // Длительность
    private SerializedProperty duration;
    private SerializedProperty isRandomDuration;
    private SerializedProperty minDuration;
    private SerializedProperty maxDuration;

    // Повторения
    private SerializedProperty isRepeat;
    private SerializedProperty repeatDelay;
    private SerializedProperty repeatCount;

    // Случайная задержка
    private SerializedProperty isRandomDelay;
    private SerializedProperty minRepeatDelay;
    private SerializedProperty maxRepeatDelay;

    // Зависимость
    private SerializedProperty previousEvent;
    private SerializedProperty waitMode;
    private SerializedProperty startOffset;

    // Окончание
    private SerializedProperty endMode;
    private SerializedProperty endOffset;
    private SerializedProperty forceEndOnParent;

    private void OnEnable()
    {
        startTime = serializedObject.FindProperty("startTime");
        gameEvents = serializedObject.FindProperty("gameEvents");

        duration = serializedObject.FindProperty("duration");
        isRandomDuration = serializedObject.FindProperty("isRandomDuration");
        minDuration = serializedObject.FindProperty("minDuration");
        maxDuration = serializedObject.FindProperty("maxDuration");

        isRepeat = serializedObject.FindProperty("isRepeat");
        repeatDelay = serializedObject.FindProperty("repeatDelay");
        repeatCount = serializedObject.FindProperty("repeatCount");

        isRandomDelay = serializedObject.FindProperty("isRandomDelay");
        minRepeatDelay = serializedObject.FindProperty("minRepeatDelay");
        maxRepeatDelay = serializedObject.FindProperty("maxRepeatDelay");

        previousEvent = serializedObject.FindProperty("previousEvent");
        waitMode = serializedObject.FindProperty("waitMode");
        startOffset = serializedObject.FindProperty("startOffset");

        endMode = serializedObject.FindProperty("endMode");
        endOffset = serializedObject.FindProperty("endOffset");
        forceEndOnParent = serializedObject.FindProperty("forceEndOnParent");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        DrawMainSettings();

        if (gameEvents.arraySize > 0)
        {
            EditorGUILayout.Space(5);

            DrawDurationSettings();

            EditorGUILayout.Space(5);

            DrawRepeatSettings();

            EditorGUILayout.Space(5);

            DrawDependencySettings();

            EditorGUILayout.Space(5);

            DrawEndSettings();
        }
        else
        {
            EditorGUILayout.HelpBox(
                "Список игровых событий пуст. Добавьте хотя бы один GameEvent, чтобы настроить временное событие.",
                MessageType.Warning
            );
        }

        serializedObject.ApplyModifiedProperties();
    }

    // =========================================================
    // ОСНОВНЫЕ НАСТРОЙКИ
    // =========================================================

    private void DrawMainSettings()
    {
        DrawHeader("Основные настройки", "Важные параметры временного события.");

        EditorGUILayout.PropertyField(
            gameEvents,
            new GUIContent(
                "Игровые события",
                "Список GameEvent, которые будут активироваться при запуске цикла и деактивироваться при его завершении."
            ),
            true
        );

        if (gameEvents.arraySize == 0)
            return;

        EditorGUILayout.PropertyField(
            startTime,
            new GUIContent(
                "Время старта события",
                "Время в секундах до первого запуска события. Для зависимого события дополнительно учитывается точка привязки и смещение относительно родителя."
            )
        );
    }

    // =========================================================
    // ДЛИТЕЛЬНОСТЬ
    // =========================================================

    private void DrawDurationSettings()
    {
        DrawHeader(
            "Длительность",
            "Настройки продолжительности одного цикла."
        );

        EditorGUILayout.PropertyField(
            isRandomDuration,
            new GUIContent(
                "Случайная длительность",
                "Если включено, длительность каждого нового цикла выбирается случайно в заданном диапазоне."
            )
        );

        if (isRandomDuration.boolValue)
        {
            EditorGUI.indentLevel++;

            EditorGUILayout.PropertyField(
                minDuration,
                new GUIContent(
                    "Минимальная длительность",
                    "Минимальное время выполнения одного цикла."
                )
            );

            EditorGUILayout.PropertyField(
                maxDuration,
                new GUIContent(
                    "Максимальная длительность",
                    "Максимальное время выполнения одного цикла."
                )
            );

            EditorGUI.indentLevel--;

            DrawRangeWarning(
                minDuration,
                maxDuration,
                "Максимальная длительность не может быть меньше минимальной."
            );
        }
        else
        {
            EditorGUILayout.PropertyField(
                duration,
                new GUIContent(
                    "Длительность",
                    "Продолжительность одного цикла события в секундах."
                )
            );
        }
    }

    // =========================================================
    // ПОВТОРЕНИЯ
    // =========================================================

    private void DrawRepeatSettings()
    {
        DrawHeader(
            "Повторения",
            "Настройки повторного выполнения события."
        );

        EditorGUILayout.PropertyField(
            isRepeat,
            new GUIContent(
                "Повторять событие",
                "Разрешает повторный запуск события после завершения предыдущего цикла."
            )
        );

        if (!isRepeat.boolValue)
            return;

        EditorGUI.indentLevel++;

        EditorGUILayout.PropertyField(
            repeatCount,
            new GUIContent(
                "Количество запусков",
                "Общее количество выполненных циклов, включая первый запуск. Значение 0 означает бесконечное повторение."
            )
        );

        if (repeatCount.intValue == 0)
        {
            EditorGUILayout.HelpBox(
                "Событие будет повторяться бесконечно, пока не будет остановлено внешней логикой или завершено вместе с родительским событием.",
                MessageType.Info
            );
        }

        EditorGUILayout.Space(3);

        EditorGUILayout.LabelField(
            "Интервал между запусками",
            EditorStyles.boldLabel
        );

        EditorGUILayout.PropertyField(
            isRandomDelay,
            new GUIContent(
                "Случайная задержка",
                "Если включено, интервал перед каждым следующим запуском выбирается случайно."
            )
        );

        if (isRandomDelay.boolValue)
        {
            EditorGUI.indentLevel++;

            EditorGUILayout.PropertyField(
                minRepeatDelay,
                new GUIContent(
                    "Минимальная задержка",
                    "Минимальный интервал между циклами в секундах."
                )
            );

            EditorGUILayout.PropertyField(
                maxRepeatDelay,
                new GUIContent(
                    "Максимальная задержка",
                    "Максимальный интервал между циклами в секундах."
                )
            );

            EditorGUI.indentLevel--;

            DrawRangeWarning(
                minRepeatDelay,
                maxRepeatDelay,
                "Максимальная задержка не может быть меньше минимальной."
            );
        }
        else
        {
            EditorGUILayout.PropertyField(
                repeatDelay,
                new GUIContent(
                    "Задержка повторения",
                    "Постоянное время ожидания между завершением одного цикла и запуском следующего."
                )
            );
        }

        EditorGUI.indentLevel--;
    }

    // =========================================================
    // ЗАВИСИМОСТЬ ОТ ПРЕДЫДУЩЕГО СОБЫТИЯ
    // =========================================================

    private void DrawDependencySettings()
    {
        DrawHeader(
            "Зависимость от другого события",
            "Позволяет привязать запуск текущего события к расписанию другого TimeEvent."
        );

        EditorGUILayout.PropertyField(
            previousEvent,
            new GUIContent(
                "Предыдущее событие",
                "TimeEvent, относительно временных границ которого будет запускаться текущее событие."
            )
        );

        if (previousEvent.objectReferenceValue == null)
        {
            EditorGUILayout.HelpBox(
                "Родительское событие не назначено. Текущее событие работает независимо, используя собственное расписание.",
                MessageType.Info
            );

            return;
        }

        if (previousEvent.objectReferenceValue == target)
        {
            EditorGUILayout.HelpBox(
                "Ошибка: событие не может зависеть от самого себя.",
                MessageType.Error
            );

            return;
        }

        EditorGUILayout.Space(3);

        DrawLocalizedEnum(
            waitMode,
            "Ожидание запуска",
            new[]
            {
                "Нет зависимости",
                "Начало родительского события",
                "Окончание родительского события"
            },
            "Определяет точку родительского цикла, относительно которой рассчитывается запуск текущего события."
        );

        if (waitMode.enumValueIndex == 0)
        {
            EditorGUILayout.HelpBox(
                "Режим ожидания отключён. Событие будет работать независимо от назначенного родителя.",
                MessageType.Info
            );

            return;
        }

        EditorGUILayout.PropertyField(
            startOffset,
            new GUIContent(
                "Смещение запуска",
                "Дополнительное смещение в секундах относительно выбранной точки родительского события. Может быть отрицательным."
            )
        );

        EditorGUILayout.HelpBox(
            "Формула запуска:\n" +
            "Точка родителя + Смещение запуска + Собственная задержка запуска.",
            MessageType.None
        );
    }

    // =========================================================
    // ОКОНЧАНИЕ СОБЫТИЯ
    // =========================================================

    private void DrawEndSettings()
    {
        if (previousEvent.objectReferenceValue == null ||
            waitMode.enumValueIndex == 0)
            return;

        DrawHeader(
            "Завершение события",
            "Настройки ограничения продолжительности зависимого события."
        );

        DrawLocalizedEnum(
            endMode,
            "Способ расчёта окончания",
            new[]
            {
                "Собственная длительность",
                "Относительно начала родителя",
                "Относительно окончания родителя"
            },
            "Выбирает временную точку родителя, которая используется для расчёта ограничения окончания текущего события."
        );

        if (endMode.enumValueIndex == 0)
        {
            EditorGUILayout.HelpBox(
                "Событие завершится по собственной запланированной длительности. Временная граница родителя не используется.",
                MessageType.Info
            );

            return;
        }

        EditorGUILayout.PropertyField(
            endOffset,
            new GUIContent(
                "Смещение окончания",
                "Смещение в секундах относительно выбранной точки родительского события."
            )
        );

        EditorGUILayout.PropertyField(
            forceEndOnParent,
            new GUIContent(
                "Принудительное завершение",
                "Если включено, окончание текущего цикла ограничивается рассчитанным временем родителя. Если выключено, цикл завершается по собственной длительности."
            )
        );

        if (forceEndOnParent.boolValue)
        {
            EditorGUILayout.HelpBox(
                "Время окончания будет ограничено родительской временной границей, если она наступит раньше собственного окончания события.",
                MessageType.Info
            );
        }
        else
        {
            EditorGUILayout.HelpBox(
                "Родительская временная граница не будет принудительно завершать текущий цикл. Событие сможет закончиться позже родителя.",
                MessageType.Info
            );
        }
    }

    // =========================================================
    // ВСПОМОГАТЕЛЬНЫЕ МЕТОДЫ ИНСПЕКТОРА
    // =========================================================

    /// <summary>
    /// Рисует заголовок раздела с дополнительной подсказкой.
    /// </summary>
    private static void DrawHeader(string title, string tooltip)
    {
        EditorGUILayout.Space(6);

        EditorGUILayout.LabelField(
            new GUIContent(title, tooltip),
            EditorStyles.boldLabel
        );

        EditorGUILayout.Space(2);
    }

    /// <summary>
    /// Отображает предупреждение, если верхняя граница диапазона
    /// меньше нижней.
    /// </summary>
    private static void DrawRangeWarning(
        SerializedProperty min,
        SerializedProperty max,
        string message)
    {
        if (max.floatValue < min.floatValue)
        {
            EditorGUILayout.HelpBox(
                message,
                MessageType.Warning
            );

            if (max.serializedObject.isEditingMultipleObjects)
                return;

            max.floatValue = min.floatValue;
        }
    }

    /// <summary>
    /// Отображает enum с русскими названиями вариантов,
    /// сохраняя исходные индексы перечисления.
    /// </summary>
    private static void DrawLocalizedEnum(
        SerializedProperty property,
        string label,
        string[] options,
        string tooltip)
    {
        EditorGUI.BeginChangeCheck();

        int selected = EditorGUILayout.Popup(
            new GUIContent(label, tooltip),
            property.enumValueIndex,
            options
        );

        if (EditorGUI.EndChangeCheck())
            property.enumValueIndex = selected;
    }
}
#endif
