
using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class DeliveryZone : MonoBehaviour
{
    public event Action<BaseIngredient> Delivered;
    public event Action<Ingredient> DeliveredIngredient;

    public bool IsAccepting { get; set; } = true;

    private readonly HashSet<int> processedObjects = new();

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        TryDeliver(other);
    }

    private void OnTriggerStay(Collider other)
    {
        var tutorial = TutorialManager.Instance;

        if (tutorial != null && tutorial.IsRunning && IsAccepting)
            TryDeliver(other);
    }

    private void TryDeliver(Collider other)
    {
        if (!IsAccepting)
            return;

        BaseIngredient dish =
            other.GetComponentInParent<BaseIngredient>();

        Ingredient ingredient =
            other.GetComponentInParent<Ingredient>();

        var tutorial = TutorialManager.Instance;

        if (tutorial != null && tutorial.IsRunning)
        {
            if (!tutorial.CanDeliver(dish))
                return;
        }

        if (dish != null && dish.IsCooked)
        {
            if (!TryMarkProcessed(dish.gameObject))
                return;

            StopGrab(dish);

            Delivered?.Invoke(dish);

            dish.gameObject.SetActive(false);
        }
        else if (ingredient != null)
        {
            if (!TryMarkProcessed(ingredient.gameObject))
                return;

            StopGrab(ingredient);

            DeliveredIngredient?.Invoke(ingredient);

            Destroy(ingredient.gameObject);
        }
    }

    private bool TryMarkProcessed(GameObject target)
    {
        return processedObjects.Add(target.GetInstanceID());
    }

    private void StopGrab(Component target)
    {
        Grab grab = Grab.Instance;

        if (grab == null || grab.Item == null)
            return;

        if (grab.Item.GetComponentInParent(target.GetType()) == target)
            grab.StopTake();
    }
}
