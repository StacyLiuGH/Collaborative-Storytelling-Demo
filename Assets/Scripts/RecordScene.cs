using UnityEngine;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Input;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.IO;
using System.Collections;


public class RecordScene : MonoBehaviour
{
    public Button startButton;
    public Button stopButton;
    public Button createStoryButton;
    public Text timerText;
    public Text messageText;            //time is up message
    private RecorderController recorderController;
    private int recordingCounter = 0;
    private float timeRemaining = 120;
    private bool timerIsRunning = false;

    void Start()
    {
        startButton.onClick.AddListener(StartNewRecording);
        //stopButton.onClick.AddListener(StopRecording);
        //stopButton.onClick.RemoveAllListeners();
        stopButton.onClick.AddListener(() => StartCoroutine(StopRecordingAsync()));
        createStoryButton.onClick.AddListener(LoadCreateStoryScene);
        stopButton.interactable = false; // Disable stop button initially

        startButton.onClick.AddListener(StartTimer);
        timerIsRunning = false;
        messageText.text = "";  // Empty message text at the start
        DisplayTime(timeRemaining);
    }

    void Update()
    {
        // Check if the timer is running
        if (timerIsRunning)
        {
            if (timeRemaining > 0)
            {
                timeRemaining -= Time.deltaTime;
                DisplayTime(timeRemaining);

                if (timeRemaining <= 3)
                {
                    ShowTimeUpMessage();
                }
            }
            else
            {
                // Time is up
                timeRemaining = 0;
                timerIsRunning = false;
                stopButton.onClick.Invoke();
                /*
                if (recorderController != null && recorderController.IsRecording())
                {
                    //StopRecording();
                    StartCoroutine(StopRecordingAsync());
                }
                */
            }
        }
    }

    void StartNewRecording()
    {
        var controllerSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        recorderController = new RecorderController(controllerSettings);

        recordingCounter = GetFilesCount(Application.dataPath + "/Resources/Videos") + 1; 

        var movieRecorderSettings = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movieRecorderSettings.name = recordingCounter.ToString();
        movieRecorderSettings.Enabled = true;
        //movieRecorderSettings.OutputFile = "/SceneRecordings/Recording_" + recordingCounter; // Specify the output directory and file name
        movieRecorderSettings.OutputFile = Application.dataPath + "/Resources/Videos/" + recordingCounter; // Specify the output directory and file name
        movieRecorderSettings.OutputFormat = MovieRecorderSettings.VideoRecorderOutputFormat.MP4;
        //movieRecorderSettings.VideoBitRateMode = VideoBitrateMode.High;
        movieRecorderSettings.ImageInputSettings = new GameViewInputSettings
        {
            OutputWidth = 1920,
            OutputHeight = 1080
        };
        movieRecorderSettings.AudioInputSettings.PreserveAudio = false;

        controllerSettings.AddRecorderSettings(movieRecorderSettings);
        controllerSettings.SetRecordModeToManual();
        controllerSettings.FrameRate = 30.0f;

        recorderController.PrepareRecording();
        recorderController.StartRecording();

        //recordingCounter++;

        startButton.interactable = false; // Disable start button
        stopButton.interactable = true;  // Enable stop button

        createStoryButton.enabled = false;

        Debug.Log("Scene recording started.");
    }

     int GetFilesCount(string path)
    {
        int totalFile = 0;
        if (Directory.Exists(path))
        {
            DirectoryInfo dirInfo = new DirectoryInfo(path);
            totalFile += dirInfo.GetFiles("*.mp4").Length;
        }
        return totalFile;
    }

    IEnumerator StopRecordingAsync()
    {
        // Let all render/audio for this frame finish before stopping
        yield return new WaitForEndOfFrame();
        // Tiny realtime delay helps ensure the last audio buffers are flushed
        yield return new WaitForSecondsRealtime(0.05f);

        if (recorderController != null && recorderController.IsRecording())
        {
            recorderController.StopRecording();  // synchronous finalize
        }

        // Optional-ensure coroutine behavior: wait a few frames to be extra safe for file finalize
        yield return null;
        yield return null;

        timerIsRunning = false;

        // UI state updates
        createStoryButton.enabled = true;
        startButton.interactable = true; // Enable start button
        stopButton.interactable = false; // Disable stop button

        Debug.Log("Scene recording stopped (timeout).");
    }

 /*   IEnumerator StopRecordingSafely()
    {
        // Let all render/audio for this frame finish before stopping
        yield return new WaitForEndOfFrame();
        // Tiny realtime delay helps ensure the last audio buffers are flushed
        yield return new WaitForSecondsRealtime(0.05f);

        if (recorderController != null && recorderController.IsRecording())
        {
            recorderController.StopRecording(); // synchronous finalize
        }

        // Optional: wait a few frames to be extra safe for file finalize
        yield return null;
        yield return null;

        // UI state updates
        createStoryButton.interactable = true;
        startButton.interactable = true;
        stopButton.interactable = false;

        Debug.Log("Scene recording stopped (timeout).");
        isStopping = false;
    }
*/
/*    void StopRecording()
    {
        // recorderController.StopRecording();
        if (recorderController != null && recorderController.IsRecording())
        {
            recorderController.StopRecording();
        }

        timerIsRunning = false;

        createStoryButton.enabled = true;

        startButton.interactable = true; // Enable start button
        stopButton.interactable = false; // Disable stop button

        Debug.Log("Scene recording stopped.");
    }
*/

    public void StartTimer()
    {
        timerIsRunning = true;
        messageText.text = "";  // Clear any previous message
    }
    void DisplayTime(float timeToDisplay)
    {
        timeToDisplay += 1; // Add one second to account for rounding issues

        // Convert to minutes and seconds
        float minutes = Mathf.FloorToInt(timeToDisplay / 60);
        float seconds = Mathf.FloorToInt(timeToDisplay % 60);

        // Update the UI Text
        timerText.text = string.Format("{0:00}:{1:00}", minutes, seconds);
    }
    void ShowTimeUpMessage()
    {
        messageText.text = "Time is up, stop recording...";
    }

    void LoadCreateStoryScene()
    {
        SceneManager.LoadScene(5);
    }
}