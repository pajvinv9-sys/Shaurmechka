
using System;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public class SceneSelectionController : MonoBehaviour
{
    [Serializable]
    public class SceneData
    {
        public string sceneName;
        public string scenePath;
        public Texture2D image;
        public string[] modifiers;
    }

    [SerializeField] private List<SceneData> scenes;

    private ScrollView scroll;
    private Button startButton;
    private int selectedIndex = -1;

    private List<Button> cards = new();

    private void OnEnable()
    {
        var root = GetComponent<UIDocument>().rootVisualElement;

        scroll = root.Q<ScrollView>("SceneScroll");
        startButton = root.Q<Button>("StartButton");

        root.Q<Button>("BackButton").clicked += () =>
        {
            gameObject.SetActive(false);
        };

        startButton.clicked += StartScene;

        CreateCards();
    }

    private void CreateCards()
    {
        scroll.Clear();

        foreach (var scene in scenes)
        {
            int index = scenes.IndexOf(scene);

            var card = new Button();
            card.AddToClassList("scene-card");

            var image = new Image
            {
                image = scene.image,
                scaleMode = ScaleMode.ScaleAndCrop
            };
            image.AddToClassList("scene-image");

            card.Add(image);

            var info = new VisualElement();
            info.AddToClassList("scene-info");

            var title = new Label(scene.sceneName);
            title.AddToClassList("scene-name");
            info.Add(title);

            foreach (var modifier in scene.modifiers)
            {
                var label = new Label(modifier);
                label.AddToClassList("modifier");
                info.Add(label);
            }

            card.Add(info);

            card.clicked += () => SelectScene(index);

            scroll.Add(card);
            cards.Add(card);
        }

        ResizeCards();
    }

    private void ResizeCards()
    {
        float width = scroll.contentViewport.resolvedStyle.width;
        float height = scroll.contentViewport.resolvedStyle.height;

        if (width <= 0 || height <= 0)
            return;

        foreach (var card in cards)
        {
            card.style.width = (width - 24) / 3;
            card.style.height = height * 0.9f;

            card.Q<Image>().style.height = height * 0.45f;
        }
    }

    private void SelectScene(int index)
    {
        selectedIndex = index;

        for (int i = 0; i < cards.Count; i++)
        {
            cards[i].EnableInClassList("selected", i == index);
        }

        startButton.SetEnabled(true);
    }

    private void StartScene()
    {
        if (selectedIndex < 0)
            return;

        SceneManager.LoadScene(scenes[selectedIndex].scenePath);
    }

    private void OnDisable()
    {
        cards.Clear();
    }
}
