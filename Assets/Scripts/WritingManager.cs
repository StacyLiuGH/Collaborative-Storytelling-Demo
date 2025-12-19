using System.IO;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using System.Linq;
using System.Text;

using System.Collections.Generic;

// centralized logging class for writing data analysis
[System.Serializable]
public class StoryPartInteractionLog
{
    public string partName;
    public int previewWordCount;
    public int fullTextWordCount;
    public int userWrittenWordCount;
    public int readMoreClicks = 0;
    public List<float> readMoreClickTimestamps = new List<float>();
    public float timeSpent = 0f;

    // a history of the part display timestamps
    public List<float> partShownTimestamps = new List<float>();

}

public class WritingManager : MonoBehaviour
{
    //public TMP_InputField inputField; // Drag your UI InputField component here
    public Button submitButton;   // Drag the Submit button here
    private string filePath;
    private string outputPath;
    public Button backButton;
    public Button loadButton;
    public Button emptyButton;
    public TMP_InputField scriptsText;
    //public Text FeedbackText;

    private int currentPromptIndex = 0;
    private TMP_Text[] promptTexts;
    private TMP_InputField[] inputFields;
    public Button nextButton;
    public Button prevButton;

    //private string[] sectionNames = { "Introduction", "Problem", "Turning Point", "Resolution", "Ending" };
    private string[] sectionNames = { "Setting", "Rising action", "Climax", "Falling action", "Resolution" };

    public TMP_Text stepIndicatorText; // step indicator

// updated input areas for writing instructions
    public TMP_Text settingPromptText;
    public TMP_InputField settingField;

    public TMP_Text problemPromptText;
    public TMP_InputField problemField;

    public TMP_Text turningPointPromptText;
    public TMP_InputField turningPointField;

    public TMP_Text resolutionPromptText;
    public TMP_InputField resolutionField;

    public TMP_Text endingPromptText;
    public TMP_InputField endingField;


    public RawImage promptImage; // display captured screenshots
    private Texture2D[] partImages;

    public GameObject storyPanelPrefab; // assign your StoryPartPanel prefab
    public Transform storyPanelContainer; // a vertical layout group in the scroll area

    // for data logging
    private Dictionary<string, StoryPartInteractionLog> partLogs = new Dictionary<string, StoryPartInteractionLog>();
    private float sessionStartTime;
    private float totalWritingTime;
    private string currentPartKey;
    // track the prompt/writing part visit timeline (jump back and forth vs. linear path)
    private List<(string partName, float time)> partSwitchTimeline = new List<(string, float)>();

    private string debugLogPath; //part, duration, current word count

    // to display the final writing
    [SerializeField] private GameObject finalDisplayPopup;
    [SerializeField] private TMPro.TMP_Text finalDisplayText;  


    // add singleton
    public static WritingManager Instance { get; private set; }

    public DropboxUploader uploader;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Debug.LogWarning("Multiple instances of WritingManager found!");
            Destroy(gameObject);
        }
    }

    void Start()
    {
        // Set up file path to the CSV
        filePath = Path.Combine(Application.dataPath, "Resources/Audios/csvTranscription.csv");

        outputPath = Path.Combine(Application.dataPath, "Resources/Writings/storyWriting.csv");

        string debug_filename = $"DebugWritingLog_{System.DateTime.Now:yyyyMMdd_HHmmss}.txt";
        debugLogPath = Path.Combine(Application.dataPath, "Resources/Writings", debug_filename);
        File.WriteAllText(debugLogPath, "Part,Duration,WordCount,Timestamp\n");

        // Load the CSV content into the transcription textField
        LoadCSV();

        // get the word counts for preview/full texts from all prefabs
        LogStaticTextData();

        //start logging the time
        sessionStartTime = Time.time;

        loadButton.onClick.AddListener(LoadCSV);
        emptyButton.onClick.AddListener(EmptyContent);

        // Add listener to the submit button
        submitButton.onClick.AddListener(SaveCSV);
        backButton.onClick.AddListener(LoadCreateStoryScene);
        
        nextButton.onClick.AddListener(ShowNextPrompt);
        prevButton.onClick.AddListener(ShowPrevPrompt);


        //writing prompts
        promptTexts = new TMP_Text[] { settingPromptText, problemPromptText, turningPointPromptText, resolutionPromptText, endingPromptText };
        inputFields = new TMP_InputField[] { settingField, problemField, turningPointField, resolutionField, endingField };

        //FeedbackText.enabled = false;

        //writing images
        partImages = new Texture2D[5];
        string[] keys = { "Setting", "Risingaction", "Climax", "Fallingaction", "Resolution" };

        for (int i = 0; i < keys.Length; i++)
        {
            Texture2D img = Resources.Load<Texture2D>("WritingImages/" + keys[i]);
            partImages[i] = img;
        }

        UpdatePromptVisibility();
    }

//### display original scripts 
    // void LoadCSV()
    // {
    //     if (File.Exists(filePath))
    //     {
    //         // Read all lines from the CSV file
    //         string[] lines = File.ReadAllLines(filePath);

    //         // Combine all lines into a single string with newlines
    //         string csvContent = string.Join("\n", lines);

    //         // Display the CSV content in the InputField
    //         scriptsText.text = csvContent;
    //         //inputField.text = csvContent;
    //     }
    //     else
    //     {
    //         // If CSV file is not found, show an error message in the InputField
    //         scriptsText.text = "Transcription file not found.. ";
    //         //inputField.text = "CSV file not found at " + filePath;
    //     }
    // }

    void ShowNextPrompt()
    {
        if (currentPromptIndex < promptTexts.Length - 1)
        {
            currentPromptIndex++;
            UpdatePromptVisibility();
        }
    }

    void ShowPrevPrompt()
    {
        if (currentPromptIndex > 0)
        {
            currentPromptIndex--;
            UpdatePromptVisibility();
        }
    }

    void UpdatePromptVisibility()
    {
        for (int i = 0; i < promptTexts.Length; i++)
        {
            bool isCurrent = (i == currentPromptIndex);
            promptTexts[i].gameObject.SetActive(isCurrent);
            inputFields[i].gameObject.SetActive(isCurrent);
        }

        prevButton.interactable = currentPromptIndex > 0;
        nextButton.interactable = currentPromptIndex < sectionNames.Length - 1;

        submitButton.interactable = currentPromptIndex == sectionNames.Length - 1;;

        string prev = currentPromptIndex > 0 ? sectionNames[currentPromptIndex - 1] : "";
        string next = currentPromptIndex < sectionNames.Length - 1 ? sectionNames[currentPromptIndex + 1] : "";
        string current = sectionNames[currentPromptIndex];

        stepIndicatorText.text = $"Step {currentPromptIndex + 1} of {sectionNames.Length}: {current}";

        // Update button labels
        var prevText = prevButton.GetComponentInChildren<TMP_Text>();
        var nextText = nextButton.GetComponentInChildren<TMP_Text>();

        if (prevText != null)
            prevText.text = currentPromptIndex > 0 ? $"← {prev}" : "←";

        if (nextText != null)
            nextText.text = currentPromptIndex < sectionNames.Length - 1 ? $"{next} →" : "→";
        
        if (promptImage != null && partImages[currentPromptIndex] != null)
        {
            promptImage.texture = partImages[currentPromptIndex];
        }

        RecordTimeForCurrentPart(); // End logging writing time for previous part

        LogPromptTimestamp(current); // Record time when new writing prompt is shown

    }


    void LoadCSV()
    {
        string instructionPath = Path.Combine(Application.dataPath, "Resources/Audios/writingInstructions.csv");

        if (File.Exists(instructionPath))
        {
            string[] lines = File.ReadAllLines(instructionPath);

            string displayText = "";
            foreach (string line in lines)
            {
                // skip header
                if (line.StartsWith("Section")) 
                    continue; 
                string[] parts = line.Split(new[] { ',' }, 2);
                if (parts.Length < 2) 
                    continue;

                string label = parts[0].Trim();
                string content = parts[1].Trim();

                // Skip timestamp lines from display & extract audio timestamps
                if (label.StartsWith("Time-"))
                    continue;

                // // Show full instruction in main text area
                // if (!label.StartsWith("Prompt"))
                // {
                //     displayText += $"<b>{label}</b>: {content}\n\n";
                // }

                //expandable story elements
                if (!label.StartsWith("Prompt") && !label.StartsWith("Time-"))
                {
                    GameObject panel = Instantiate(storyPanelPrefab, storyPanelContainer);
                    StoryPartPanel script = panel.GetComponent<StoryPartPanel>();
                    script.Initialize(label, content);
                }

                // Populate prompt input areas
                switch (label)
                {
                    case "Prompt-Setting":
                        settingPromptText.text = content;
                        break;
                    case "Prompt-Rising action":
                        problemPromptText.text = content;
                        break;
                    case "Prompt-Climax":
                        turningPointPromptText.text = content;
                        break;
                    case "Prompt-Falling action":
                        resolutionPromptText.text = content;
                        break;
                    case "Prompt-Resolution":
                        endingPromptText.text = content;
                        break;
                }
            }

            scriptsText.text = displayText;
        }
        else
        {
            scriptsText.text = "Writing instructions file not found...";
        }
    }


    void EmptyContent()
    {
        scriptsText.text = "";
        //inputField.text = "";
    }

//### save whole input text
    // void SaveCSV()
    // {
    //     // Get the updated content from the InputField
    //     string updatedContent = inputField.text;

    //     // Split the content into lines to save them back into the CSV file
    //     string[] lines = updatedContent.Split(new[] { '\n' }, System.StringSplitOptions.None);

    //     // Write the updated content back to the CSV file
    //     File.WriteAllLines(outputPath, lines);

    //     FeedbackText.enabled = true;

    //     // Log confirmation
    //     Debug.Log("CSV file saved with updated content at " + outputPath);
    // }

/***
    // explicitly save 5 input fields on one page
    void SaveCSV()
    {
        string[] lines =
        {
            "Section,Response",
            $"Setting,{settingField.text}",
            $"Problem,{problemField.text}",
            $"Turning Point,{turningPointField.text}",
            $"Resolution,{resolutionField.text}",
            $"Ending,{endingField.text}"
        };

        File.WriteAllLines(outputPath, lines);
        FeedbackText.enabled = true;
        Debug.Log("CSV file saved with writing responses at " + outputPath);
    }
***/

    void SaveCSV()
    {
        string[] lines = new string[inputFields.Length + 1];
        lines[0] = "Section,Response";

        for (int i = 0; i < inputFields.Length; i++)
        {
            string section = sectionNames[i];
            //string response = inputFields[i].text.Replace(",", " "); // Remove commas to avoid CSV issues
            string response = inputFields[i].text;
            lines[i + 1] = $"{section}#{response}";

            // Word count logging
            if (partLogs.TryGetValue(section, out var log))
            {
                int wordCount = response.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Length;
                log.userWrittenWordCount = wordCount;
            }
        }

        File.WriteAllLines(outputPath, lines);
        //FeedbackText.enabled = true;
        Debug.Log("CSV file saved with writing responses at " + outputPath);

        // track the overall writing time
        RecordTimeForCurrentPart();  // one last time
        totalWritingTime = Time.time - sessionStartTime;

        // export writing logs 
        ExportLogToCSV();

        // Build readable preview of what was saved
        StringBuilder preview = new StringBuilder();
        for (int i = 0; i < inputFields.Length; i++)
        {
            string section  = sectionNames[i];
            string response = inputFields[i].text ?? string.Empty;
            preview.AppendLine($"[{section}]: {response}");
            
            preview.AppendLine();
        }

        // Show the pop-up
        ShowPopup(preview.ToString());
    }

    public void ShowPopup(string message)
    {
        if (finalDisplayText != null)
            finalDisplayText.text = message;

        if (finalDisplayPopup != null)
            finalDisplayPopup.SetActive(true);
    }

    public void ClosePopup()
    {
        if (finalDisplayPopup != null)
            finalDisplayPopup.SetActive(false);
    }


    // getting the word count for preview/full texts for each part
    private void LogStaticTextData()
    {
        foreach (Transform child in storyPanelContainer)
        {
            StoryPartPanel panel = child.GetComponent<StoryPartPanel>();
            if (panel == null) continue;

            string partName = panel.titleText.text;

            if (!partLogs.ContainsKey(partName))
            {
                partLogs[partName] = new StoryPartInteractionLog
                {
                    partName = partName,
                    previewWordCount = panel.previewText.text.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Length,
                    fullTextWordCount = panel.fullText.text.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Length
                };
            }
        }
    }


    //log timestamps for each writing part
    private void LogPromptTimestamp(string partName)
    {
        if (!partLogs.ContainsKey(partName))
        {
            partLogs[partName] = new StoryPartInteractionLog
            {
                partName = partName
            };
        }

        // Add the relative timestamp (since session start)
        float timeSinceStart = Time.time - sessionStartTime;
        partLogs[partName].partShownTimestamps.Add(timeSinceStart);

        // add new line for writing part visit
        partSwitchTimeline.Add((partName, timeSinceStart));

        // For tracking which part is current (used by RecordTimeForCurrentPart)
        currentPartKey = partName;
    }

    //track read more button clicks
    public void LogReadMoreClick(string partName)
    {
        if (partLogs.ContainsKey(partName))
        {
            partLogs[partName].readMoreClicks++;
            partLogs[partName].readMoreClickTimestamps.Add(Time.time - sessionStartTime);
        }
    }

    //track writing time & word count per part - previous one
    private void RecordTimeForCurrentPart()
    {
        if (string.IsNullOrEmpty(currentPartKey)) return; // skip the first display

        if (partLogs.TryGetValue(currentPartKey, out var log) &&
            log.partShownTimestamps.Count > 0 && currentPromptIndex >= 0 && currentPromptIndex < inputFields.Length)
        {
            // Time spent calculation
            float enterTime = log.partShownTimestamps.Last();        // last time user entered this part, rely on using System.Linq;
            //float enterTime = log.partShownTimestamps[log.partShownTimestamps.Count - 1];
            float exitTime = Time.time - sessionStartTime;           // current time since scene started
            float duration = exitTime - enterTime;

            log.timeSpent += duration;

            string logLine = $"{currentPartKey},{duration:F2},{Time.time - sessionStartTime:F2}";
            File.AppendAllText(debugLogPath, logLine + "\n");
            // Optional debug
            Debug.Log($"[Log] {currentPartKey}: {duration:F2}s spent.");
        }
    }



    public void ExportLogToCSV()
    {
        string path = Path.Combine(Application.dataPath, "Resources/Writings/InteractionLog.csv");

        using (StreamWriter sw = new StreamWriter(path))
        {
            // Header
            sw.WriteLine("PartName,PreviewWords,FullWords,UserWrittenWords,ReadMoreClicks,ReadMoreClickTimestamps,PromptVisitTimestamps,TimeSpentSeconds");

            // Per-part logs
            foreach (var log in partLogs.Values)
            {
                //string readMoreClicks = string.Join(";", log.readMoreClickTimestamps.Select(t => t.ToString("F2")));
                //string promptVisits = string.Join(";", log.partShownTimestamps.Select(t => t.ToString("F2")));

                //avoid the chance of no read more/prompt change clicking
                string readMoreClicks = log.readMoreClickTimestamps != null && log.readMoreClickTimestamps.Count > 0
                    ? string.Join(";", log.readMoreClickTimestamps.Select(t => t.ToString("F2")))
                    : "";

                string promptVisits = log.partShownTimestamps != null && log.partShownTimestamps.Count > 0
                    ? string.Join(";", log.partShownTimestamps.Select(t => t.ToString("F2")))
                    : "";

                sw.WriteLine($"{log.partName},{log.previewWordCount},{log.fullTextWordCount},{log.userWrittenWordCount},{log.readMoreClicks},{readMoreClicks},{promptVisits},{log.timeSpent:F2}");
            }

            // Write total time
            sw.WriteLine($"\nTotalWritingTimeSeconds,{totalWritingTime:F2}");

            // Part switch chronological timeline for user navigation behavior
            sw.WriteLine("\nPartSwitchSequence");
            foreach (var entry in partSwitchTimeline)
            {
                sw.WriteLine($"{entry.time:F2},{entry.partName}");
            }
        }

        Debug.Log($"[Log] Interaction log saved to: {path}");
    }


    void LoadCreateStoryScene()
    {
        SceneManager.LoadScene(5);
    }
}
