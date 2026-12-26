using UnityEngine;

public abstract class GameEvent : ScriptableObject
{
    public abstract void Activate();
    public abstract void Deactivate();

    public abstract void DeactivateImmediate();
    public bool IsActive { get; protected set; } = false;
}
