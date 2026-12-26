
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Управляет циклом заказов.
/// Singleton.
/// </summary>
public class OrderSystem : MonoBehaviour
{
    public static OrderSystem Instance { get; private set; }

    [Header("Ссылки")]
    [field: SerializeField] public Customer Customer { get; private set; }
    [field: SerializeField] public DeliveryZone Zone { get; private set; }

    [Header("Появление клиентов")]
    [field: SerializeField, Min(0f)]
    public float MinDelay { get; private set; } = 5f;

    [field: SerializeField, Min(0f)]
    public float MaxDelay { get; private set; } = 15f;

    [Header("Реакция клиента")]
    [field: SerializeField, Range(0f, 1f)]
    public float HappyThreshold { get; private set; } = 1f;

    public Recipe CurrentRecipe { get; private set; }

    public event Action<int> PointsAwarded;
    public event Action<Recipe> OrderAccepted;

    private float startTime;
    private Coroutine arrivalCoroutine;
    private bool orderCompleted;

    public static Recipe CurrentOrder =>
        Instance != null ? Instance.CurrentRecipe : null;

    private bool IsTutorialRunning =>
        TryGetComponent(out TutorialManager tutorial) &&
        tutorial.IsRunning;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnEnable()
    {
        if (Customer != null)
        {
            Customer.OrderAccepted += OnOrderAccepted;
            Customer.Left += OnCustomerLeft;
        }

        if (Zone != null)
        {
            Zone.Delivered += OnDelivered;
            Zone.DeliveredIngredient += OnDelivered;
        }
    }

    private void OnDisable()
    {
        if (Customer != null)
        {
            Customer.OrderAccepted -= OnOrderAccepted;
            Customer.Left -= OnCustomerLeft;
        }

        if (Zone != null)
        {
            Zone.Delivered -= OnDelivered;
            Zone.DeliveredIngredient -= OnDelivered;
        }

        StopArrivalCoroutine();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        if (Zone == null || Customer == null)
        {
            Debug.LogError("OrderSystem: не назначены ссылки!", this);
            enabled = false;
            return;
        }

        Zone.IsAccepting = false;

        if (!IsTutorialRunning)
            ResumeAfterTutorial();
    }

    // --------------------------------------------------
    // Появление клиентов
    // --------------------------------------------------

    public void ResumeAfterTutorial()
    {
        if (Customer == null || Zone == null)
            return;

        if (Customer.State != CustomerState.Away ||
            CurrentRecipe != null)
            return;

        ScheduleNextCustomer();
    }

    private void ScheduleNextCustomer()
    {
        Debug.Log($"ScheduleNextCustomer: {Customer.State}");

        if (IsTutorialRunning)
            return;

        if (arrivalCoroutine != null)
            return;

        if (Customer.State != CustomerState.Away)
            return;

        Zone.IsAccepting = false;

        arrivalCoroutine = StartCoroutine(CustomerArrivesAfterDelay());
    }

    private void StopArrivalCoroutine()
    {
        if (arrivalCoroutine == null)
            return;

        StopCoroutine(arrivalCoroutine);
        arrivalCoroutine = null;
    }

    private IEnumerator CustomerArrivesAfterDelay()
    {
        Debug.Log("Ожидание следующего клиента...");

        float delay = UnityEngine.Random.Range(
            MinDelay,
            Mathf.Max(MinDelay, MaxDelay)
        );

        yield return new WaitForSeconds(delay);

        arrivalCoroutine = null;

        Debug.Log("Время появления клиента!");

        if (IsTutorialRunning ||
            Customer.State != CustomerState.Away)
            yield break;

        GenerateOrder();

        if (CurrentRecipe == null)
            yield break;

        orderCompleted = false;
        Customer.Arrive();
    }

    private void GenerateOrder()
    {
        CurrentRecipe = RecipesInGame.GetRandomRecipe();

        if (CurrentRecipe == null)
        {
            Debug.LogError("OrderSystem: RecipesInGame вернул null!");
            return;
        }

        Debug.Log($"Новый заказ: {CurrentRecipe.name}");
    }

    // --------------------------------------------------
    // Принятие заказа
    // --------------------------------------------------

    public void StartTutorialOrder(Recipe recipe)
    {
        if (recipe == null)
        {
            Debug.LogError("OrderSystem: рецепт обучения равен null!");
            return;
        }

        StopArrivalCoroutine();

        CurrentRecipe = recipe;
        orderCompleted = false;

        Zone.IsAccepting = false;

        Customer.Arrive();
    }

    private void OnOrderAccepted()
    {
        if (CurrentRecipe == null)
            return;

        if (orderCompleted)
            return;

        startTime = Time.time;

        Zone.IsAccepting = !IsTutorialRunning;

        OrderAccepted?.Invoke(CurrentRecipe);
    }

    private void OnCustomerLeft(bool isHappy)
    {
        if (IsTutorialRunning)
            return;

        CurrentRecipe = null;
        Zone.IsAccepting = false;

        ScheduleNextCustomer();
    }

    // --------------------------------------------------
    // Доставка
    // --------------------------------------------------

    private void OnDelivered(BaseIngredient dish)
    {
        if (IsTutorialRunning)
        {
            TutorialManager.Instance.OnDelivered(dish);
            return;
        }

        if (!CanProcessDelivery())
            return;

        if (dish == null || !dish.IsCooked)
            return;

        int matched = CountMatchedIngredients(dish);

        int required = CurrentRecipe.OtherIngredients.Count;

        float fraction = required == 0
            ? 1f
            : Mathf.Clamp01((float)matched / required);

        float timeFactor = GetTimeFactor();

        float points = Mathf.Lerp(
            -CurrentRecipe.FailPenalty,
            CurrentRecipe.MaxPoints,
            fraction
        );

        points += CurrentRecipe.MaxSpeedBonus *
                  fraction *
                  timeFactor;

        int total = Mathf.RoundToInt(points);

        bool isHappy = matched > 0 &&
                       fraction >= HappyThreshold;

        CompleteOrder(total, isHappy, dish.ingredientsInside, matched);
    }

    private void OnDelivered(Ingredient ingredient)
    {
        if (IsTutorialRunning)
            return;

        if (!CanProcessDelivery())
            return;

        if (ingredient == null)
            return;

        bool matched = CurrentRecipe.OtherIngredients.Contains(
            ingredient.IngredientTag
        );

        float timeFactor = GetTimeFactor();

        int total;

        if (matched)
        {
            float points = CurrentRecipe.MaxPoints +
                           CurrentRecipe.MaxSpeedBonus * timeFactor;

            total = Mathf.RoundToInt(points);
        }
        else
        {
            total = -CurrentRecipe.FailPenalty;
        }

        CompleteOrder(
            total,
            matched,
            new List<IngredientTag> { ingredient.IngredientTag },
            matched ? 1 : 0
        );
    }

    private bool CanProcessDelivery()
    {
        if (CurrentRecipe == null)
            return false;

        if (orderCompleted)
            return false;

        if (Customer.State != CustomerState.WaitingForDish)
            return false;

        return true;
    }

    private int CountMatchedIngredients(BaseIngredient dish)
    {
        List<IngredientTag> remaining =
            new List<IngredientTag>(CurrentRecipe.OtherIngredients);

        int matched = 0;

        foreach (IngredientTag ingredient in dish.ingredientsInside)
        {
            if (remaining.Remove(ingredient))
                matched++;
        }

        return matched;
    }

    private float GetTimeFactor()
    {
        if (CurrentRecipe.BonusTime <= 0f)
            return 0f;

        return 1f - Mathf.Clamp01(
            (Time.time - startTime) / CurrentRecipe.BonusTime
        );
    }

    private void CompleteOrder(
        int points,
        bool isHappy,
        IEnumerable<IngredientTag> ingredients,
        int matched)
    {
        if (orderCompleted)
            return;

        orderCompleted = true;
        Zone.IsAccepting = false;

        string composition = string.Join(", ", ingredients);

        UIMessage.Show(
            $"Заказ: {CurrentRecipe.name}\n" +
            $"| состав: {composition}\n" +
            $"| совпадений: {matched}\n" +
            $"| очки: {points}",
            2
        );

        PointsAwarded?.Invoke(points);

        Customer.React(isHappy);
    }
}
