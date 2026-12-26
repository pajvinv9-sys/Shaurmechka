using UnityEngine;

[CreateAssetMenu(
    fileName = "Blinking",
    menuName = "Scriptable Objects/GameEvent/Blinking"
)]
public class Blinking : GameEvent
{
    private LightController light;
    [SerializeField] private float interval;
    [SerializeField] Color[] colors;

    public override void Activate()
    {
        light = FindAnyObjectByType<LightController>();

        if (light == null)
        {
            Debug.LogError("LightController не найден!");
            return;
        }
        
        light.Blinking(
            interval,
            colors
        );
    }

    public override void Deactivate()
    {
        light.StopBlinking();
    }

    public override void DeactivateImmediate()
    {
        light?.StopBlinkingImmediate();
    }
}
