
using UnityEngine;
using UnityEngine.Audio;

[CreateAssetMenu(
    fileName = "VacuumSound",
    menuName = "Scriptable Objects/GameEvent/VacuumSound"
)]
public class VacuumSound : GameEvent
{
    [Header("Audio Mixer")]
    [SerializeField] private AudioMixerSnapshot normalSnapshot;
    [SerializeField] private AudioMixerSnapshot vacuumSnapshot;

    [Header("Transition")]
    [SerializeField, Min(0f)]
    private float transitionTime = 2f;

    public override void Activate()
    {
        if (IsActive)
            return;

        if (normalSnapshot == null || vacuumSnapshot == null)
        {
            Debug.LogError("Snapshots не назначены!");
            return;
        }

        Debug.Log("Vacuum activated");

        IsActive = true;
        vacuumSnapshot.TransitionTo(transitionTime);
    }

    public override void Deactivate()
    {
        if (!IsActive)
            return;

        if (normalSnapshot == null)
        {
            Debug.LogError("Normal Snapshot не назначен!");
            return;
        }

        Debug.Log("Vacuum deactivated");

        IsActive = false;
        normalSnapshot.TransitionTo(transitionTime);
    }

    public override void DeactivateImmediate()
    {
        normalSnapshot.TransitionTo(0);
    }
}
