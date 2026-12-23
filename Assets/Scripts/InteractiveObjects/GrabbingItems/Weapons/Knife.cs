using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Реализует поведение ножа, которым можно нарезать подходящие объекты.
///
/// Крепится на: GameObject ножа.
/// Требует: Rigidbody и Collider с включённым Is Trigger.
///
/// Нарезка выполняется при соприкосновении с объектом, реализующим ISliced,
/// если скорость ножа превышает MinCutSpeed.
/// </summary>
public class Knife : GrabbingItem, IActivate
{
    /// <summary>
    /// Минимальная скорость ножа, необходимая для нарезки объекта.
    /// </summary>
    [field: SerializeField] public float MinCutSpeed { get; private set; } = 1f;
    [field: SerializeField] private float Reloading { get; set; } = 0.5f;
    [field: SerializeField] public float ImpactForce { get; private set; } = 10f;
    [field: SerializeField] private float ImpactReloading { get; set; } = 1f;
    private float lastSlice;
    private Coroutine impact;

    public event Action<IngredientTag, IReadOnlyList<GameObject>> IngredientSliced;
    public static event Action<Ingredient> VegetableSliced;

    /// <summary>
    /// Проверяет возможность нарезки объекта при входе в триггер ножа.
    /// </summary>
    /// <param name="other">Коллайдер объекта, вошедшего в триггер.</param>
    private void OnTriggerEnter(Collider other)
    {
        if (Time.time - lastSlice < Reloading) 
            return;

        // Получаем интерфейс, определяющий возможность нарезки объекта.
        ISliced ingredient = other.GetComponent<ISliced>();

        if (ingredient == null) return;

        // Нарезка выполняется только при достаточной скорости ножа.
        if (Rigidbody.linearVelocity.magnitude < MinCutSpeed) return;

        IReadOnlyList<GameObject> pieces = ingredient.Slice();
        if (pieces.Count > 0 && ingredient is Ingredient slicedIngredient)
        {
            lastSlice = Time.time;
            IngredientSliced?.Invoke(slicedIngredient.IngredientTag, pieces);
            VegetableSliced?.Invoke(slicedIngredient);
        }
    }

    public void Activate()
    {
        if (impact != null)
            return;

        impact = StartCoroutine(Impact());
    }

    public void StopActivate()
    {
        
    }

    private IEnumerator Impact()
    {
        Rigidbody.AddForce(-transform.up * ImpactForce);
        Rigidbody.linearDamping = 0.1f;
        yield return new WaitForSeconds(ImpactReloading);

        impact = null;
    }
}
