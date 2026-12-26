
using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class GameTimeUI : MonoBehaviour
{
    [Header("UI элементы")]
    [SerializeField] private TMP_Text timeText;
    [SerializeField] private Image timeBar;

    [Header("Настройки")]
    [SerializeField] private bool showLabel = true;

    private GameClock clock;

    private void Start()
    {
        clock = GameClock.Instance;

        if (clock == null)
        {
            Debug.LogError("GameClock не найден!");
            enabled = false;
            return;
        }

        UpdateUI();
    }

    private void Update()
    {
        if (clock == null)
            return;

        UpdateUI();
    }

    private void UpdateUI()
    {
        float remainingHours = Mathf.Max(
            0f,
            clock.EndHour - clock.CurrentHour
        );

        // Переводим оставшееся игровое время в минуты
        int totalMinutes = Mathf.CeilToInt(remainingHours * 60f);

        int hours = totalMinutes / 60;
        int minutes = totalMinutes % 60;

        // Выводим оставшееся время
        if (timeText != null)
        {
            if (hours > 0)
                timeText.text = $"{hours:00}:{minutes:00}";
            else
                timeText.text = $"{minutes:00} мин.";
        }

        // Обновляем полоску времени
        if (timeBar != null)
        {
            float totalDuration = clock.EndHour - clock.StartHour;

            timeBar.fillAmount = totalDuration > 0
                ? remainingHours / totalDuration
                : 0f;
        }
    }
}
