
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

public class MainMenuUI : MonoBehaviour
{
    [Serializable]
    public class SceneData
    {
        public string sceneName;
        public string scenePath;
        public Texture2D image;
        public string[] modifiers;
    }

    [Header("Scene Selection")]
    [SerializeField] private List<SceneData> scenes = new();

    private UIController ui;

    private ScrollView sceneScroll;
    private Button startSceneButton;

    private int selectedSceneIndex = -1;

    private readonly List<Button> sceneCards = new();

    private EventCallback<GeometryChangedEvent> resizeCallback;

    // ================================================
    // INITIALIZATION
    // ================================================

    private void Awake()
    {
        UIDocument document = GetComponent<UIDocument>();

        if (document == null)
        {
            Debug.LogError("MainMenuUI: UIDocument не найден!");
            enabled = false;
            return;
        }

        ui = new UIController(document);
    }

    private void OnEnable()
    {
        if (ui == null)
            return;

        RegisterPanels();

        RegisterMainPanel();
        RegisterOptionsPanel();
        RegisterAudioPanel();
        RegisterControlsPanel();
        RegisterScenePanel();

        ui.SetPanel("MainPanel");
    }

    // ================================================
    // PANELS
    // ================================================

    private void RegisterPanels()
    {
        ui.RegisterPanel("MainPanel");
        ui.RegisterPanel("OptionsPanel");
        ui.RegisterPanel("AudioPanel");
        ui.RegisterPanel("ControlsPanel");
        ui.RegisterPanel("ScenesPanel");
    }

    // ================================================
    // MAIN PANEL
    // ================================================

    private void RegisterMainPanel()
    {
        ui.RegisterButton(
            "MainPanel",
            "StartButtonMain",
            OpenSceneSelection
        );

        ui.RegisterButton(
            "MainPanel",
            "OptionsButtonMain",
            () => ui.SetPanel("OptionsPanel")
        );

        ui.RegisterButton(
            "MainPanel",
            "ExitButtonMain",
            ExitGame
        );
    }

    // ================================================
    // OPTIONS PANEL
    // ================================================

    private void RegisterOptionsPanel()
    {
        ui.RegisterDropdown(
            "OptionsPanel",
            Movement.RunKeySetting,
            "",
            "settings",
            Movement.RunKeyChoices,
            Movement.DefaultRunKey
        );

        ui.RegisterButton(
            "OptionsPanel",
            "ToMain",
            () => ui.SetPanel("MainPanel")
        );

        ui.RegisterButton(
            "OptionsPanel",
            "AudioButton",
            () => ui.SetPanel("AudioPanel")
        );

        ui.RegisterButton(
            "OptionsPanel",
            "ControlsButton",
            () => ui.SetPanel("ControlsPanel")
        );

        ui.RegisterSlider(
            "OptionsPanel",
            "SensX",
            "",
            "settings",
            1f,
            10f,
            5f
        );

        ui.RegisterSlider(
            "OptionsPanel",
            "SensY",
            "",
            "settings",
            1f,
            10f,
            5f
        );

        ui.RegisterToggle(
            "OptionsPanel",
            "Fullscreen",
            "",
            "settings",
            true
        );
    }

    // ================================================
    // AUDIO PANEL
    // ================================================

    private void RegisterAudioPanel()
    {
        ui.RegisterButton(
            "AudioPanel",
            "BackButton",
            () => ui.SetPanel("OptionsPanel")
        );

        ui.RegisterSlider(
            "AudioPanel",
            "MasterVolume",
            "",
            "settings",
            0f,
            100f,
            80f
        );
    }

    // ================================================
    // CONTROLS PANEL
    // ================================================

    private void RegisterControlsPanel()
    {
        ui.RegisterButton(
            "ControlsPanel",
            "BackButton",
            () => ui.SetPanel("OptionsPanel")
        );

        ui.RegisterTextField(
            "ControlsPanel",
            "PlayerName",
            "",
            "settings",
            "Player"
        );

        ui.RegisterDropdown(
            "ControlsPanel",
            "Quality",
            "",
            "settings",
            new List<string>
            {
                "Low",
                "Medium",
                "High",
                "Ultra"
            },
            "High"
        );
    }

    // ================================================
    // SCENE SELECTION PANEL
    // ================================================

    private void RegisterScenePanel()
    {
        VisualElement root = GetComponent<UIDocument>()
            .rootVisualElement;

        sceneScroll = root.Q<ScrollView>("SceneScroll");

        Button backButton = root.Q<Button>("BackButton");

        startSceneButton = root.Q<Button>("StartSceneButton");

        if (sceneScroll == null)
        {
            Debug.LogError("SceneScroll не найден!");
            return;
        }

        if (backButton == null)
        {
            Debug.LogError("BackButton не найден!");
            return;
        }

        if (startSceneButton == null)
        {
            Debug.LogError("StartSceneButton не найден!");
            return;
        }

        backButton.clicked += BackToMainMenu;
        startSceneButton.clicked += StartSelectedScene;

        // Сначала нельзя начать игру без выбора сцены.
        selectedSceneIndex = -1;
        startSceneButton.SetEnabled(false);

        // Создаём карточки.
        CreateSceneCards();

        // Изменяем размер карточек при изменении размеров ScrollView.
        resizeCallback = evt => ResizeSceneCards();

        sceneScroll.contentViewport.RegisterCallback(
            resizeCallback
        );

        ResizeSceneCards();
    }

    // ================================================
    // OPEN / CLOSE
    // ================================================

    private void OpenSceneSelection()
    {
        ui.SetPanel("ScenesPanel");
    }

    private void BackToMainMenu()
    {
        ui.SetPanel("MainPanel");
    }

    // ================================================
    // CREATE SCENE CARDS
    // ================================================

    private void CreateSceneCards()
    {
        sceneScroll.Clear();
        sceneCards.Clear();

        for (int i = 0; i < scenes.Count; i++)
        {
            int index = i;

            SceneData scene = scenes[index];

            Button card = new Button();

            card.AddToClassList("scene-card");

            card.style.flexShrink = 0;
            card.style.flexDirection = FlexDirection.Column;
            card.style.marginRight = 12;
            card.style.paddingLeft = 0;
            card.style.paddingRight = 0;
            card.style.paddingTop = 0;
            card.style.paddingBottom = 0;

            // ----------------------------------------
            // IMAGE
            // ----------------------------------------

            Image image = new Image
            {
                image = scene.image,
                scaleMode = ScaleMode.ScaleAndCrop
            };

            image.AddToClassList("scene-image");

            image.style.width = Length.Percent(100);
            image.style.height = Length.Percent(45);
            image.style.flexShrink = 0;

            card.Add(image);

            // ----------------------------------------
            // INFO
            // ----------------------------------------

            VisualElement info = new VisualElement();

            info.AddToClassList("scene-info");

            info.style.flexGrow = 1;
            info.style.paddingLeft = 15;
            info.style.paddingRight = 15;
            info.style.paddingTop = 15;
            info.style.paddingBottom = 15;

            Label title = new Label(scene.sceneName);

            title.AddToClassList("scene-name");

            title.style.fontSize = 25;
            title.style.unityFontStyleAndWeight =
                FontStyle.Bold;

            info.Add(title);

            // ----------------------------------------
            // MODIFIERS
            // ----------------------------------------

            if (scene.modifiers != null)
            {
                foreach (string modifier in scene.modifiers)
                {
                    Label label = new Label(modifier);

                    label.AddToClassList("modifier");

                    label.style.fontSize = 18;

                    info.Add(label);
                }
            }

            card.Add(info);

            // ----------------------------------------
            // CLICK
            // ----------------------------------------

            card.clicked += () => SelectScene(index);

            sceneScroll.Add(card);

            sceneCards.Add(card);
        }
    }

    // ================================================
    // RESIZE CARDS
    // ================================================

    private void ResizeSceneCards()
    {
        if (sceneScroll == null)
            return;

        float width = sceneScroll.contentViewport.resolvedStyle.width;
        float height = sceneScroll.contentViewport.resolvedStyle.height;

        if (width <= 0 || height <= 0)
            return;

        // Показываем три карточки одновременно.
        float cardWidth = (width - 48) / 3;

        foreach (Button card in sceneCards)
        {
            card.style.width = cardWidth;
            card.style.height = height * 0.9f;
        }
    }

    // ================================================
    // SELECT SCENE
    // ================================================

    private void SelectScene(int index)
    {
        if (index < 0 || index >= scenes.Count)
            return;

        selectedSceneIndex = index;

        for (int i = 0; i < sceneCards.Count; i++)
        {
            sceneCards[i].EnableInClassList(
                "selected",
                i == index
            );
        }

        startSceneButton.SetEnabled(true);

        Label selectedLabel =
            GetComponent<UIDocument>()
            .rootVisualElement
            .Q<Label>("SelectedSceneLabel");

        if (selectedLabel != null)
        {
            selectedLabel.text =
                "Выбрана сцена: " + scenes[index].sceneName;
        }
    }

    // ================================================
    // START SCENE
    // ================================================

    private void StartSelectedScene()
    {
        if (selectedSceneIndex < 0 ||
            selectedSceneIndex >= scenes.Count)
        {
            Debug.LogWarning("Сначала выберите сцену!");
            return;
        }

        SceneData scene = scenes[selectedSceneIndex];

        string targetScene = string.IsNullOrEmpty(scene.scenePath)
            ? scene.sceneName
            : scene.scenePath;

        if (string.IsNullOrEmpty(targetScene))
        {
            Debug.LogError("Имя сцены не задано!");
            return;
        }

        SceneManager.LoadScene(targetScene);
    }

    // ================================================
    // EXIT
    // ================================================

    private void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ================================================
    // CLEANUP
    // ================================================

    private void OnDisable()
    {
        if (sceneScroll != null && resizeCallback != null)
        {
            sceneScroll.contentViewport.UnregisterCallback(
                resizeCallback
            );
        }

        ui?.Clear();

        sceneCards.Clear();

        sceneScroll = null;
        startSceneButton = null;
        resizeCallback = null;
    }

    private void OnDestroy()
    {
        ui?.Clear();
    }
}
