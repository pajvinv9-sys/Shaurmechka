using UnityEngine;
using TMPro;
using System.Collections;

public class UIMessage : MonoBehaviour
{
    public static UIMessage Instance;

    [SerializeField] private TMP_Text messageText;
    [SerializeField] private TMP_Text helpText;
    private const float HintSpacing = 12f;
    private Coroutine coroutine;
    private bool isInfinityMessage;
    private int messageVersion;
    private bool hasMessage;
    private bool dialogueOpen;
    private bool helpLayoutDirty = true;
    private float lastHelpWidth = -1f;
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public static void Show(string message, float showTime)
    {
        if (Instance == null) return;
        if (Instance.coroutine != null) Instance.StopCoroutine(Instance.coroutine);
        Hide();
        Instance.coroutine = Instance.StartCoroutine(Instance.ShowCoroutine(message, showTime));
    }

    public static void ShowHelp(string message)
    {
        if (Instance == null) return;
        Instance.helpText.text = message;
        Instance.helpText.gameObject.SetActive(!string.IsNullOrEmpty(message));
        Instance.helpLayoutDirty = true;
    }

    private void LateUpdate()
    {
        RectTransform helpRect = helpText.rectTransform;
        float width = helpRect.rect.width;
        if (!helpLayoutDirty && Mathf.Approximately(width, lastHelpWidth))
            return;

        helpLayoutDirty = false;
        lastHelpWidth = width;

        float messageOffset = 0f;
        if (helpText.isActiveAndEnabled && !string.IsNullOrEmpty(helpText.text) && width > 0f)
        {
            // Кнопки предмета могут занимать несколько строк, в том числе после переноса.
            float height = Mathf.Ceil(helpText.GetPreferredValues(helpText.text, width, 0f).y);
            helpRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            messageOffset = height + HintSpacing;
        }

        RectTransform messageRect = messageText.rectTransform;
        Vector2 position = messageRect.anchoredPosition;
        position.y = messageOffset;
        messageRect.anchoredPosition = position;
    }

    public static void SetDialogueOpen(bool isOpen)
    {
        if (Instance == null) return;

        Instance.dialogueOpen = isOpen;
        Instance.RefreshMessageVisibility();
    }

    private void RefreshMessageVisibility()
    {
        messageText.gameObject.SetActive(hasMessage && !dialogueOpen);
    }

    private IEnumerator ShowCoroutine(string message, float showTime)
    {
        if (Instance == null) yield break;

        Instance.messageText.text = message;
        hasMessage = true;
        RefreshMessageVisibility();

        if (showTime >= 0)
        {
            isInfinityMessage = false;
            yield return new WaitForSeconds(showTime);

            Hide();
        }
        else isInfinityMessage = true;
    }

    public static void Hide()
    {
        if (Instance == null) return;

        Instance.messageVersion++;
        Instance.hasMessage = false;
        Instance.RefreshMessageVisibility();
    }

    public static void HideHelp()
    {
        if (Instance == null) return;

        Instance.helpText.gameObject.SetActive(false);
        Instance.helpLayoutDirty = true;
    }

    public static void ShowAndReturn(string message, float time)
    {
        if (Instance == null) return;
        
        Instance.StartCoroutine(Instance.ShowEndReturnCoroutine(message, time));
    }

    private IEnumerator ShowEndReturnCoroutine(string message, float showTime)
    {
        int version = ++messageVersion;
        var nowMessage = Instance.messageText.text;

        if (Instance == null) yield break;

        Instance.messageText.text = message;
        hasMessage = true;
        RefreshMessageVisibility();

        yield return new WaitForSeconds(showTime > 0 ? showTime : 0);

        if (version != messageVersion) yield break;
        Hide();

        if (isInfinityMessage) Show(nowMessage, -1);

    }
}
