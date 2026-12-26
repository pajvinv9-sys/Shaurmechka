using System;
using UnityEngine;

/// <summary>
/// Состояния клиента.
/// </summary>
public enum CustomerState
{
    Away,           // Клиента нет на сцене
    WaitingToOrder, // Пришёл, ждёт, пока игрок примет заказ
    Talking,        // Идёт диалог с заказом
    WaitingForDish, // Заказ принят, ждёт блюдо
    Reacting        // Получил блюдо, реагирует и уходит
}

/// <summary>
/// Клиент: появляется, принимает заказ по Е, ждёт блюдо, реагирует и уходит.
/// Не знает, что такое заказ и очки: об этом сообщает событиями.
///
/// Крепится на: корневой объект клиента (он всегда активен).
/// Вся видимая часть лежит в дочернем объекте Visual, который включается и выключается.
/// </summary>
public class Customer : InteractiveObject
{
        [Header("Визуал")]
    [field: SerializeField] public GameObject Visual { get; private set; }

    [Tooltip("Контейнер с эмоциями: он поворачивается к камере.")]
    [field: SerializeField] public Transform Sprites { get; private set; }

    [Header("Эмоции")]
    [field: SerializeField] public GameObject Neutral { get; private set; }
    [field: SerializeField] public GameObject Happy { get; private set; }
    [field: SerializeField] public GameObject Angry { get; private set; }

    public CustomerState State { get; private set; } = CustomerState.Away;

    public string InteractionPrompt =>
        State == CustomerState.WaitingToOrder ? "Принять заказ" : string.Empty;

    /// <summary>Игрок выслушал заказ, клиент ждёт блюдо.</summary>
    public static event Action OrderAccepted;

    /// <summary>Клиент ушёл со сцены.</summary>
    public static event Action<bool> Left;

    private DialogueLine[] orderLines;
    private Camera cam;

    protected override void Awake()
    {
        base.Awake();
        Visual.SetActive(false);
    }

    private void LateUpdate()
    {
        if (State == CustomerState.Away)
            return;

        // Спрайт всегда повёрнут к камере, как в 2D-новелле.
        if (cam == null)
            cam = Camera.main;

        if (cam != null)
            Sprites.rotation = cam.transform.rotation;
    }


    /// <summary>
    /// Показывает один из трёх спрайтов эмоций, остальные скрывает.
    /// </summary>
    private void SetEmotion(GameObject emotion)
    {
        Neutral.SetActive(emotion == Neutral);
        Happy.SetActive(emotion == Happy);
        Angry.SetActive(emotion == Angry);
    }

    /// <summary>
    /// Клиент приходит и ждёт, пока игрок примет заказ.
    /// </summary>
    /// <param name="lines">Реплики с текстом заказа.</param>
    public void Arrive()
    {
        if (Visual == null) Debug.LogError("Customer: не назначен Visual", this);
        if (Neutral == null) Debug.LogError("Customer: не назначен Neutral", this);
        if (Happy == null) Debug.LogError("Customer: не назначен Happy", this);
        if (Angry == null) Debug.LogError("Customer: не назначен Angry", this);

        SetEmotion(Neutral);
        Visual.SetActive(true);
        State = CustomerState.WaitingToOrder;
    }

    public override void ObjectFound()
    {
        base.ObjectFound();

        if (State != CustomerState.WaitingToOrder)
            return;

        var tutorial = TutorialManager.Instance;

        if (tutorial != null &&
            tutorial.IsRunning &&
            OrderSystem.Instance.Customer == this)
        {
            if (DialogueManager.Instance.StartDialogue(
                tutorial.GetOrderDialogue(),
                OnOrderTold,
                this))
            {
                State = CustomerState.Talking;
            }

            return;
        }

        var speaker = LocalizationHelper.GetStringFromJSON(
            "", "dialogs", "client"
        );

        var greeting = LocalizationHelper.GetPhrase("greetings");

        var recipe = OrderSystem.Instance.CurrentRecipe;

        if (recipe == null)
        {
            Debug.LogError("Customer: текущий заказ отсутствует!");
            return;
        }

        orderLines = new[]
        {
        new DialogueLine
        {
            Speaker = speaker,
            Text = greeting
        },
        new DialogueLine
        {
            Speaker = speaker,
            Text = LocalizationHelper.GetPhrase(
                "order_give_me_please",
                $"recipe:{recipe.name.ToLower()}"
            )
        }
    };

        if (DialogueManager.Instance.StartDialogue(
            orderLines,
            OnOrderTold,
            this))
        {
            State = CustomerState.Talking;
        }
    }

    private void OnOrderTold()
    {
        if (State != CustomerState.Talking)
            return;

        State = CustomerState.WaitingForDish;

        OrderAccepted?.Invoke();

        var tutorial = TutorialManager.Instance;

        if (tutorial != null && tutorial.IsRunning)
            return;

        string str = LocalizationHelper.GetItem(
            OrderSystem.CurrentOrder.name
        );

        if (!string.IsNullOrEmpty(str))
        {
            str = char.ToUpper(
                str[0],
                System.Globalization.CultureInfo.CurrentCulture
            ) + str.Substring(1);
        }

        UIMessage.Show("Текущий заказ: " + str, -1);
    }

    /// <summary>
    /// Клиент реагирует на блюдо и уходит.
    /// </summary>
    /// <param name="happy">true, если клиент доволен.</param>

    public void React(bool happy)
    {
        if (State != CustomerState.WaitingForDish)
            return;

        State = CustomerState.Reacting;

        SetEmotion(happy ? Happy : Angry);

        // Сначала клиент уходит.
        Leave();

        // Только после этого сообщаем OrderSystem.
        Left?.Invoke(happy);
    }


    public void SetTutorialEmotion(bool? happy) => SetEmotion(happy == null ? Neutral : happy.Value ? Happy : Angry);
    public void Leave()
    {
        Visual.SetActive(false);
        State = CustomerState.Away;
    }

    public override void ObjectSighted()
    {
        if (State == CustomerState.WaitingToOrder)
        {
            if (TutorialManager.Instance != null && TutorialManager.Instance.IsRunning)
                UIMessage.ShowHelp(LocalizationHelper.Language == "ru" ? "ЛКМ — принять заказ" : "LMB — take the order");
            else
                UIMessage.ShowHelp(HelpTextOnSighted);
        }
    }
}
