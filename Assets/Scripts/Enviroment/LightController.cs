using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TMPro;
using UnityEngine;

public class LightController : MonoBehaviour
{
    [field: SerializeField] public List<Light> Lights = new();
    public bool IsActive => Lights.Count > 0 && Lights[0].enabled;
    [field:SerializeField] public TextMeshPro ActivityScreen;
    private bool isBlinking;
    public void On()
    {
        if(ActivityScreen != null) ActivityScreen.text = "вкл";
        foreach (Light light in Lights)
        {
            light.enabled = true;
        }
    }

    public void Off()
    {
        if (ActivityScreen != null) ActivityScreen.text = "выкл";
        foreach (Light light in Lights)
        {
            light.enabled = false;
        }
    }

    public void Switch()
    {
        foreach (Light light in Lights)
        {
            light.enabled = !light.enabled;
        }
        if (ActivityScreen != null)
        {
            if (IsActive) ActivityScreen.text = "вкл";
            else ActivityScreen.text = "выкл";
        }   
    }
    public void ChangeColor(Color color)
    {
        foreach(Light light in Lights)
        {
            light.color = color;
        }
    }


    public void Blinking(float interval, params Color[] colors)
    {
        if (interval <= 0 )
        {
            Debug.LogError("Интервал должен быть положительным", this);
            return;
        }

        StartCoroutine(BlinkingCoroutine(interval, colors));
    }

    private IEnumerator BlinkingCoroutine(
        float interval,
        params Color[] colors)
    {
        float timer = 0f;
        float blinkTimer = 0f;
        int colorIndex = 0;

        List<bool> initialStates = new();
        foreach (Light light in Lights)
            initialStates.Add(light.enabled);
        Color startColor = Lights[0].color;

        isBlinking = true;
        while (isBlinking)
        {
            timer += Time.deltaTime;
            blinkTimer += Time.deltaTime;

            if (blinkTimer >= interval)
            {
                blinkTimer -= interval;

                foreach (Light light in Lights)
                    light.enabled = !light.enabled;

                if (colors != null && colors.Length > 0)
                {
                    foreach (Light light in Lights)
                        light.color = colors[colorIndex];
                    colorIndex = (colorIndex + 1) % colors.Length;
                }
            }

            yield return null;
        }

        for (int i = 0; i < initialStates.Count; i++)
        {
            Lights[i].enabled = initialStates[i];
            Lights[i].color = startColor;
        }
    }
    public void StopBlinking()
    {
        isBlinking = false;
    }
}
