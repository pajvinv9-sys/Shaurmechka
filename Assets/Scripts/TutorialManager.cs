using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

public enum TutorialStage
{
    Look, Move, TakeOrder,
    PlaceTomato, SliceTomato, PlaceCucumber, SliceCucumber,
    CookMeat, PlaceLavash, AddSauce, AddFilling, Wrap,
    Rejection, Discard, Remake, Deliver, Finish, Completed
}

[RequireComponent(typeof(OrderSystem))]
public sealed class TutorialManager : MonoBehaviour
{
    public static TutorialManager Instance { get; private set; }
    public TutorialStage CurrentStage { get; private set; } = TutorialStage.Look;
    public bool IsRunning => isActiveAndEnabled && CurrentStage != TutorialStage.Completed;
    public event Action<TutorialStage> StageChanged;

    [SerializeField] private Recipe recipe;
    [SerializeField, Min(1f)] private float requiredLookAngle = 25f;
    [SerializeField, Min(0.1f)] private float requiredMoveTime = 0.5f;

    private OrderSystem orders;
    private Grab grab;
    private Rotate look;
    private Movement movement;
    private TrashBin[] bins;
    private JObject text;
    private BaseIngredient firstDish;
    private BaseIngredient retryDish;
    private BaseIngredient trainingLavash;
    private GrabbingItem lastTakenItem;
    private float lookAngle;
    private float moveTime;
    private string hintLanguage;

    private static readonly IngredientTag[] Filling =
        { IngredientTag.TomatoSlice, IngredientTag.CucumberSlice, IngredientTag.CookedCutlet };

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            enabled = false;
            return;
        }

        Instance = this;
        orders = GetComponent<OrderSystem>();
        try
        {
            text = LocalizationHelper.GetJson("", "tutorial");
        }
        catch (Exception error) when (error is FileNotFoundException || error is JsonException)
        {
            Debug.LogError($"TutorialManager: {error.Message}", this);
            enabled = false;
        }
    }

    private void Start()
    {
        grab = Grab.Instance;
        look = grab != null ? grab.GetComponentInParent<Rotate>() : null;
        movement = grab != null ? grab.GetComponentInParent<Movement>() : null;
        bins = FindObjectsByType<TrashBin>(FindObjectsSortMode.None);

        if (recipe == null || look == null || movement == null || bins.Length == 0 ||
            orders.Customer == null || orders.Zone == null || DialogueManager.Instance == null || UIMessage.Instance == null)
        {
            Debug.LogError("TutorialManager: missing recipe, player, trash bin, customer, delivery zone or UI.", this);
            enabled = false;
            orders.ResumeAfterTutorial();
            return;
        }

        look.LookApplied += OnLook;
        movement.MoveApplied += OnMove;
        grab.ItemTaken += OnItemTaken;
        orders.OrderAccepted += OnOrderAccepted;
        TutorialWorktop.ItemPlaced += OnItemPlaced;
        Knife.VegetableSliced += OnVegetableSliced;
        Cutlet.Cooked += OnMeatCooked;
        BaseIngredient.SauceAdded += OnSauceAdded;
        BaseIngredient.IngredientAdded += OnIngredientAdded;
        BaseIngredient.DishWrapped += OnDishWrapped;
        foreach (var bin in bins)
            bin.ItemEaten += OnItemEaten;

        RefreshHint();
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        Instance = null;
        if (look != null) look.LookApplied -= OnLook;
        if (movement != null) movement.MoveApplied -= OnMove;
        if (grab != null) grab.ItemTaken -= OnItemTaken;
        if (orders != null) orders.OrderAccepted -= OnOrderAccepted;
        TutorialWorktop.ItemPlaced -= OnItemPlaced;
        Knife.VegetableSliced -= OnVegetableSliced;
        Cutlet.Cooked -= OnMeatCooked;
        BaseIngredient.SauceAdded -= OnSauceAdded;
        BaseIngredient.IngredientAdded -= OnIngredientAdded;
        BaseIngredient.DishWrapped -= OnDishWrapped;
        if (bins != null)
            foreach (var bin in bins)
                if (bin != null) bin.ItemEaten -= OnItemEaten;
    }

    private void Update()
    {
        if (!IsRunning || PauseMenuUI.IsPaused)
            return;

        if (hintLanguage != LocalizationHelper.Language)
            RefreshHint();

        // Диалог может быть занят другим окном или только что закрыться в этом кадре.
        if (CurrentStage == TutorialStage.Rejection)
        {
            if (PlayDialogue("rejection", () => SetStage(TutorialStage.Discard)))
                orders.Customer.SetTutorialEmotion(false);
        }
        else if (CurrentStage == TutorialStage.Finish)
        {
            if (PlayDialogue("success", Complete))
                orders.Customer.SetTutorialEmotion(true);
        }
        else if (CurrentStage == TutorialStage.Deliver && (retryDish == null || !retryDish.gameObject.activeInHierarchy))
        {
            SetStage(TutorialStage.Remake);
        }
        else if ((CurrentStage == TutorialStage.AddSauce || CurrentStage == TutorialStage.AddFilling ||
                  CurrentStage == TutorialStage.Wrap) && trainingLavash == null)
        {
            SetStage(TutorialStage.PlaceLavash);
        }
    }

    private void SetStage(TutorialStage stage)
    {
        if (!IsRunning || CurrentStage == stage)
            return;

        CurrentStage = stage;
        orders.Zone.IsAccepting = stage == TutorialStage.Deliver;
        RefreshHint();
        StageChanged?.Invoke(stage);
    }

    private void RefreshHint()
    {
        hintLanguage = LocalizationHelper.Language;
        string hint = Localized(text["hints"]?[CurrentStage.ToString()]);
        if (string.IsNullOrEmpty(hint))
            UIMessage.Hide();
        else
            UIMessage.Show(hint, -1f);
    }

    private static string Localized(JToken entry) =>
        (string)(entry?[LocalizationHelper.Language] ?? entry?["en"]);

    public DialogueLine[] GetOrderDialogue() => GetDialogue("order");

    private DialogueLine[] GetDialogue(string id) => ((JArray)text["dialogues"][id])
        .Select(line => new DialogueLine { Speaker = Localized(text["speaker"]), Text = Localized(line) })
        .ToArray();

    private bool PlayDialogue(string id, Action finished) =>
        !DialogueManager.Instance.IsPlaying &&
        DialogueManager.Instance.StartDialogue(GetDialogue(id), finished, orders.Customer);

    private void OnLook(Vector2 delta)
    {
        if (CurrentStage != TutorialStage.Look)
            return;

        lookAngle += Mathf.Min(delta.magnitude, 180f);
        if (lookAngle >= requiredLookAngle)
            SetStage(TutorialStage.Move);
    }

    private void OnMove(Vector2 input)
    {
        if (CurrentStage != TutorialStage.Move || input.sqrMagnitude < 0.01f)
            return;

        moveTime += Time.fixedDeltaTime;
        if (moveTime >= requiredMoveTime)
        {
            SetStage(TutorialStage.TakeOrder);
            orders.StartTutorialOrder(recipe);
        }
    }

    private void OnOrderAccepted(Recipe accepted)
    {
        if (CurrentStage == TutorialStage.TakeOrder && accepted == recipe)
            SetStage(TutorialStage.PlaceTomato);
    }

    private void OnItemTaken(GrabbingItem item, bool isAutomatic)
    {
        if (!isAutomatic)
            lastTakenItem = item;
    }

    private void OnItemPlaced(GrabbingItem item)
    {
        if (item != lastTakenItem)
            return;

        if (item is Ingredient vegetable &&
            ((CurrentStage == TutorialStage.PlaceTomato && vegetable.IngredientTag == IngredientTag.Tomato) ||
             (CurrentStage == TutorialStage.PlaceCucumber && vegetable.IngredientTag == IngredientTag.Cucumber)))
        {
            SetStage(CurrentStage == TutorialStage.PlaceTomato ? TutorialStage.SliceTomato : TutorialStage.SliceCucumber);
        }
        else if (CurrentStage == TutorialStage.PlaceLavash && item is Lavash lavash && !lavash.IsCooked)
        {
            trainingLavash = lavash;
            SetStage(TutorialStage.AddSauce);
            AdvanceFilling(lavash);
        }
    }

    private void OnVegetableSliced(Ingredient vegetable)
    {
        if (CurrentStage == TutorialStage.SliceTomato && vegetable.IngredientTag == IngredientTag.Tomato)
            SetStage(TutorialStage.PlaceCucumber);
        else if (CurrentStage == TutorialStage.SliceCucumber && vegetable.IngredientTag == IngredientTag.Cucumber)
            SetStage(TutorialStage.CookMeat);
    }

    private void OnMeatCooked(Cutlet cutlet)
    {
        if (CurrentStage == TutorialStage.CookMeat)
            SetStage(TutorialStage.PlaceLavash);
    }

    private void OnSauceAdded(BaseIngredient lavash, SouseBottle bottle, IngredientTag sauce) => AdvanceFilling(lavash);

    private void OnIngredientAdded(BaseIngredient lavash, IngredientTag ingredient) => AdvanceFilling(lavash);

    private void AdvanceFilling(BaseIngredient lavash)
    {
        // Разрешаем взять другой лаваш, если заготовку потеряли или налили не тот соус.
        if (lavash.BaseTag != recipe.BaseIngredient || !lavash.ingredientsInside.Contains(IngredientTag.Ketchup))
            return;

        if (CurrentStage == TutorialStage.AddSauce || CurrentStage == TutorialStage.AddFilling)
        {
            trainingLavash = lavash;
            SetStage(Filling.All(lavash.ingredientsInside.Contains) ? TutorialStage.Wrap : TutorialStage.AddFilling);
        }
    }

    private bool MatchesRecipe(BaseIngredient dish) =>
        dish.BaseTag == recipe.BaseIngredient &&
        dish.ingredientsInside.Count == recipe.OtherIngredients.Count &&
        recipe.OtherIngredients.All(dish.ingredientsInside.Contains);

    private void OnDishWrapped(BaseIngredient source, BaseIngredient dish)
    {
        if (CurrentStage == TutorialStage.Wrap && MatchesRecipe(dish))
        {
            firstDish = dish;
            SetStage(TutorialStage.Rejection);
        }
        else if (CurrentStage == TutorialStage.Remake && MatchesRecipe(dish))
        {
            retryDish = dish;
            SetStage(TutorialStage.Deliver);
        }
        else if (CurrentStage == TutorialStage.Discard && (firstDish == null || !firstDish.gameObject.activeInHierarchy))
        {
            firstDish = dish;
        }
        else if (source == trainingLavash && (CurrentStage == TutorialStage.AddSauce ||
                 CurrentStage == TutorialStage.AddFilling || CurrentStage == TutorialStage.Wrap))
        {
            trainingLavash = null;
            SetStage(TutorialStage.PlaceLavash);
        }
    }

    private void OnItemEaten(GrabbingItem item)
    {
        if (item == firstDish && CurrentStage == TutorialStage.Discard)
        {
            firstDish = null;
            orders.Customer.SetTutorialEmotion(null);
            SetStage(TutorialStage.Remake);
        }
    }

    public bool CanDeliver(BaseIngredient dish) =>
        CurrentStage == TutorialStage.Deliver && dish != null && dish == retryDish;

    public bool CanDiscard(GrabbingItem item) => item != firstDish || CurrentStage == TutorialStage.Discard;

    public void OnDelivered(BaseIngredient dish)
    {
        if (CanDeliver(dish))
            SetStage(TutorialStage.Finish);
    }

    private void Complete()
    {
        SetStage(TutorialStage.Completed);
        orders.Customer.Leave();
    }
}
