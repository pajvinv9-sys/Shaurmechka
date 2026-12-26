
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class LightController : MonoBehaviour
{
    [field: SerializeField]
    public List<Light> Lights = new();

    [field: SerializeField]
    public TextMeshPro ActivityScreen;

    public bool IsActive => Lights.Exists(light => light != null && light.enabled);

    private Coroutine blinkingCoroutine;

    private List<bool> initialStates = new();
    private List<Color> initialColors = new();

    public void On()
    {
        if (ActivityScreen != null)
            ActivityScreen.text = "вкл";

        foreach (Light light in Lights)
        {
            if (light != null)
                light.enabled = true;
        }
    }

    public void Off()
    {
        if (ActivityScreen != null)
            ActivityScreen.text = "выкл";

        foreach (Light light in Lights)
        {
            if (light != null)
                light.enabled = false;
        }
    }

    public void Switch()
    {
        foreach (Light light in Lights)
        {
            if (light != null)
                light.enabled = !light.enabled;
        }

        UpdateScreen();
    }

    private void UpdateScreen()
    {
        if (ActivityScreen != null)
            ActivityScreen.text = IsActive ? "вкл" : "выкл";
    }

    public void ChangeColor(Color color)
    {
        foreach (Light light in Lights)
        {
            if (light != null)
                light.color = color;
        }
    }

    public void Blinking(float interval, params Color[] colors)
    {
        if (interval <= 0)
        {
            Debug.LogError("Интервал должен быть положительным", this);
            return;
        }

        if (Lights.Count == 0)
        {
            Debug.LogWarning("Список Lights пуст", this);
            return;
        }

        // Останавливаем предыдущее мигание
        if (blinkingCoroutine != null)
        {
            StopCoroutine(blinkingCoroutine);
            blinkingCoroutine = null;
        }

        // Сохраняем исходное состояние
        SaveInitialState();

        blinkingCoroutine = StartCoroutine(
            BlinkingCoroutine(interval, colors)
        );
    }

    private void SaveInitialState()
    {
        initialStates.Clear();
        initialColors.Clear();

        foreach (Light light in Lights)
        {
            if (light != null)
            {
                initialStates.Add(light.enabled);
                initialColors.Add(light.color);
            }
            else
            {
                initialStates.Add(false);
                initialColors.Add(Color.white);
            }
        }
    }

    private IEnumerator BlinkingCoroutine(
        float interval,
        Color[] colors)
    {
        float blinkTimer = 0f;
        int colorIndex = 0;

        while (true)
        {
            blinkTimer += Time.deltaTime;

            if (blinkTimer >= interval)
            {
                blinkTimer -= interval;

                foreach (Light light in Lights)
                {
                    if (light != null)
                        light.enabled = !light.enabled;
                }

                if (colors != null && colors.Length > 0)
                {
                    foreach (Light light in Lights)
                    {
                        if (light != null)
                            light.color = colors[colorIndex];
                    }

                    colorIndex = (colorIndex + 1) % colors.Length;
                }

                UpdateScreen();
            }

            yield return null;
        }
    }

    public void StopBlinking()
    {
        if (blinkingCoroutine == null)
            return;

        StopCoroutine(blinkingCoroutine);
        blinkingCoroutine = null;

        RestoreInitialState();
    }

    public void StopBlinkingImmediate()
    {
        if (blinkingCoroutine != null)
        {
            StopCoroutine(blinkingCoroutine);
            blinkingCoroutine = null;
        }

        RestoreInitialState();
    }

    private void RestoreInitialState()
    {
        for (int i = 0; i < Lights.Count; i++)
        {
            Light light = Lights[i];

            if (light == null)
                continue;

            if (i < initialStates.Count)
                light.enabled = initialStates[i];

            if (i < initialColors.Count)
                light.color = initialColors[i];
        }

        UpdateScreen();
    }

    private void OnDisable()
    {
        if (blinkingCoroutine != null)
        {
            StopCoroutine(blinkingCoroutine);
            blinkingCoroutine = null;
        }

        RestoreInitialState();
    }
}
