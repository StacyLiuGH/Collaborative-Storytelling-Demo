using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StoryPartPanel : MonoBehaviour
{
    public TMP_Text titleText;
    public TMP_Text previewText;
    public TMP_Text fullText;
    public Button readMoreButton;

    private bool isExpanded = false;

    void Start()
    {
        //readMoreButton.onClick.AddListener(ToggleText);

        readMoreButton.onClick.AddListener(OnReadMoreButtonClicked);
    }

    void ToggleText()
    {
        isExpanded = !isExpanded;
        fullText.gameObject.SetActive(isExpanded);
        previewText.gameObject.SetActive(!isExpanded);
        readMoreButton.GetComponentInChildren<TMP_Text>().text = isExpanded ? "Read Less" : "Read More";
    }

    public void OnReadMoreButtonClicked()
    {
        // normalize the button text
        bool isExpanding = readMoreButton.GetComponentInChildren<TMP_Text>().text.ToLower() == "read more";

        ToggleText(); // Your existing method to toggle preview/full

        if (isExpanding)
        {
            // track read more button clicks, Only log if expanding (not collapsing)
            WritingManager.Instance?.LogReadMoreClick(titleText.text);
        }
    }

    public void Initialize(string title, string fullContent)
    {
        titleText.text = title;
        fullText.text = fullContent;

        // Use the first 1–2 sentences for preview
        string[] sentences = fullContent.Split(new[] { ". ", "? ", "! " }, System.StringSplitOptions.None);
        previewText.text = string.Join(". ", sentences.Length > 2 ? sentences[..2] : sentences) + "...";

        fullText.gameObject.SetActive(false);
        previewText.gameObject.SetActive(true);
        readMoreButton.GetComponentInChildren<TMP_Text>().text = "Read More";
    }
}
